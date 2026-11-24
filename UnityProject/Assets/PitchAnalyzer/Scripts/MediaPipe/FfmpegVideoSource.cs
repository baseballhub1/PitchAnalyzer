using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using PitchAnalyzer.Core.Models;
using UnityEngine;

namespace PitchAnalyzer.Unity.Pose
{
    public sealed class FfmpegVideoSource : IPoseFrameSource
    {
        private readonly MediaPipeConfiguration config;
        private readonly MediaPipeModelLoader models;
        private double[] timestamps;
        private int rotation;
        private int width, height;
        private long length;
        private DateTime lastWrite;

        public int ContainerRotation { get; private set; }
        public int SourceFrames => timestamps?.Length ?? 0;
        public int? DeclaredFrames { get; private set; }
        public int DecodedFrames { get; private set; }
        public int AnalyzedFrames { get; private set; }
        public int DetectedFrames { get; private set; }
        public int DuplicateTimestamps { get; private set; }

        public FfmpegVideoSource(MediaPipeConfiguration config, MediaPipeModelLoader models)
        {
            this.config = config;
            this.models = models;
        }

        public async Task<VideoMetadata> ReadMetadataAsync(string input, CancellationToken token)
        {
            config.Validate();
            if (config.Mode != PoseMode.Video) throw new ArgumentException("VIDEO 모드를 선택하세요.");
            token.ThrowIfCancellationRequested();
            var file = new FileInfo(input);
            if (!file.Exists || !string.Equals(file.Extension, ".mp4", StringComparison.OrdinalIgnoreCase))
                throw new FileNotFoundException("로컬 MP4 파일을 선택하세요.", input);
            length = file.Length;
            lastWrite = file.LastWriteTimeUtc;
            string path = Quote(file.FullName);
            const string entries = "stream=index,width,height,nb_frames,start_time,duration:stream_side_data=rotation:frame=pts_time,best_effort_timestamp_time,width,height";
            using var probe = Start("ffprobe", $"-v error -protocol_whitelist file -select_streams V:0 -show_frames -show_streams -show_entries {entries} -of json -i {path}");
            using var cancel = token.Register(() => Kill(probe));
            var errors = probe.StandardError.ReadToEndAsync();
            string json = await probe.StandardOutput.ReadToEndAsync();
            await CheckExit(probe, errors, token);
            var clip = await Task.Run(() => ParseProbe(json), token);
            timestamps = clip.Timestamps;
            width = clip.Width;
            height = clip.Height;
            DeclaredFrames = clip.DeclaredFrames;
            DuplicateTimestamps = clip.DuplicateTimestamps;
            ContainerRotation = clip.ClockwiseRotation;
            rotation = (ContainerRotation + config.Rotation) % 360;
            EnsureUnchanged(input);
            return new VideoMetadata
            {
                Width = width, Height = height, DurationSeconds = clip.Duration,
                ThrowingHand = config.ThrowingHand, ClockwiseRotationToUprightDegrees = rotation,
                HorizontallyMirroredAfterRotation = config.Mirror
            };
        }

        public async IAsyncEnumerable<PoseFrame> ReadFramesAsync(string input, [EnumeratorCancellation] CancellationToken token)
        {
            if (timestamps == null) throw new InvalidOperationException("먼저 영상 정보를 읽어야 합니다.");
            token.ThrowIfCancellationRequested();
            EnsureUnchanged(input);
            var model = await models.LoadAsync(config.Model, token);
            await using var session = await MediaPipePoseService.OpenAsync(model, config, token);
            byte[] rgba = new byte[checked(width * height * 4)];
            byte[] oriented = rotation != 0 || config.Mirror ? new byte[rgba.Length] : null;
            bool swapped = rotation == 90 || rotation == 270;
            int uprightWidth = swapped ? height : width;
            int uprightHeight = swapped ? width : height;
            var crop = config.AnalysisRegion is { } roi ? PoseFrameConverter.PixelCrop(roi, uprightWidth, uprightHeight)
                : (x: 0, y: 0, w: uprightWidth, h: uprightHeight);
            byte[] cropped = config.AnalysisRegion.HasValue ? new byte[checked(crop.w * crop.h * 4)] : null;
            var path = Quote(Path.GetFullPath(input));
            using var decoder = Start("ffmpeg", $"-hide_banner -nostdin -v error -xerror -protocol_whitelist file -threads 2 -noautorotate -i {path} -map 0:V:0 -an -sn -dn -filter_threads 1 -threads:v 1 -fps_mode passthrough -pix_fmt rgba -f rawvideo pipe:1");
            using var cancel = token.Register(() => Kill(decoder));
            var errors = decoder.StandardError.ReadToEndAsync();
            var stream = decoder.StandardOutput.BaseStream;
            long lastNativeTime = -1;
            try
            {
                while (await RawVideoFrameReader.ReadAsync(stream, rgba, token))
                {
                    int i = DecodedFrames++;
                    if (i >= timestamps.Length)
                        throw new InvalidDataException("FFmpeg가 FFprobe보다 많은 프레임을 디코딩했습니다.");
                    int w = width, h = height;
                    if (oriented != null)
                        (w, h) = await Task.Run(() => PoseFrameConverter.OrientRgba(rgba, oriented, width, height, rotation, config.Mirror), token);

                    double pts = timestamps[i];
                    // MediaPipe needs strictly increasing milliseconds. Keep the original PTS in PoseFrame.
                    long nativeTime = Math.Max(lastNativeTime + 1, PoseFrameConverter.VideoMilliseconds(pts - timestamps[0]));
                    var pixels = oriented ?? rgba;
                    if (cropped != null)
                        await Task.Run(() => PoseFrameConverter.CopyCrop(pixels, cropped, w, crop), token);
                    var frame = await session.DetectAsync(cropped ?? pixels, crop.w, crop.h,
                        new PoseImageFile(input, i, pts), token, nativeTime);
                    if (cropped != null) PoseFrameConverter.RestoreCropCoordinates(frame, crop, w, h);
                    lastNativeTime = nativeTime;
                    if (oriented != null) PoseFrameConverter.RestoreImageCoordinates(frame, rotation, config.Mirror, (double)w / width);
                    AnalyzedFrames++;
                    if (frame.ImageLandmarks.Count > 0) DetectedFrames++;
                    yield return frame;
                }

                await CheckExit(decoder, errors, token);
                if (DecodedFrames != timestamps.Length)
                    throw new InvalidDataException($"FFprobe {timestamps.Length}프레임 중 {DecodedFrames}개를 디코딩했습니다.");
                EnsureUnchanged(input);
            }
            finally
            {
                Kill(decoder);
            }
        }

        public static async Task<byte[]> ReadPreviewAsync(string path, int frameNumber, int width, int height,
            CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            // Decode the exact frame ordinal, including streams with repeated presentation timestamps.
            string input = Quote(Path.GetFullPath(path));
            using var decoder = Start("ffmpeg", $"-hide_banner -nostdin -v error -xerror -protocol_whitelist file -threads 2 -noautorotate -i {input} -map 0:V:0 -an -sn -dn -vf \"select=eq(n\\,{frameNumber})\" -filter_threads 1 -threads:v 1 -frames:v 1 -fps_mode passthrough -pix_fmt rgba -f rawvideo pipe:1");
            using var cancel = token.Register(() => Kill(decoder));
            var errors = decoder.StandardError.ReadToEndAsync();
            byte[] rgba = new byte[checked(width * height * 4)];
            try
            {
                bool read = await RawVideoFrameReader.ReadAsync(decoder.StandardOutput.BaseStream, rgba, token);
                if (!read)
                {
                    await CheckExit(decoder, errors, token);
                    throw new InvalidDataException($"프레임 {frameNumber}을 찾을 수 없습니다.");
                }
                // Drain to EOF before waiting for the process, and reject changed frame dimensions.
                byte[] extra = new byte[1];
                if (await decoder.StandardOutput.BaseStream.ReadAsync(extra, 0, 1, token) != 0)
                    throw new InvalidDataException("프레임 해상도가 분석 결과와 다릅니다.");
                await CheckExit(decoder, errors, token);
                return await Task.Run(() =>
                {
                    int stride = checked(width * 4);
                    var row = new byte[stride];
                    for (int y = 0; y < height / 2; y++)
                    {
                        int top = y * stride;
                        int bottom = (height - 1 - y) * stride;
                        Buffer.BlockCopy(rgba, top, row, 0, stride);
                        Buffer.BlockCopy(rgba, bottom, rgba, top, stride);
                        Buffer.BlockCopy(row, 0, rgba, bottom, stride);
                    }
                    return rgba;
                }, token);
            }
            finally { Kill(decoder); }
        }
        private void EnsureUnchanged(string input)
        {
            var file = new FileInfo(input);
            if (!file.Exists || file.Length != length || file.LastWriteTimeUtc != lastWrite)
                throw new IOException("분석 중 원본 파일이 변경되었습니다.");
        }

        private static string Quote(string path)
        {
            if (path.Contains("\"")) throw new ArgumentException("잘못된 파일 경로입니다.");
            return "\"" + path + "\"";
        }

        private static Process Start(string tool, string args)
        {
            var candidates = new[] { Environment.GetEnvironmentVariable("PITCHANALYZER_FFMPEG_DIR"),
                Path.Combine(Directory.GetParent(Application.dataPath).FullName, "FFmpeg") }
                .Concat((Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator));
            string executable = candidates.Where(path => !string.IsNullOrWhiteSpace(path))
                .Select(folder => Path.Combine(folder.Trim().Trim('"'), tool + ".exe")).FirstOrDefault(File.Exists);
            if (executable == null)
                throw new FileNotFoundException($"{tool}.exe를 찾을 수 없습니다. 실행 폴더의 FFmpeg 폴더 또는 PITCHANALYZER_FFMPEG_DIR를 확인하세요.");

            return Process.Start(new ProcessStartInfo
            {
                FileName = executable, Arguments = args, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true
            }) ?? throw new IOException(tool + " 실행에 실패했습니다.");
        }

        private static async Task CheckExit(Process process, Task<string> errors, CancellationToken token)
        {
            await Task.Run(process.WaitForExit);
            token.ThrowIfCancellationRequested();
            string detail = (await errors).Trim();
            if (process.ExitCode != 0 || detail.Length > 0)
                throw new InvalidDataException(detail.Length > 0 ? detail : $"FFmpeg 종료 코드 {process.ExitCode}");
        }

        private static void Kill(Process process)
        {
            try { if (!process.HasExited) process.Kill(); }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        }

        public static (int Width, int Height, double Duration, int ClockwiseRotation, int? DeclaredFrames,
            int DuplicateTimestamps, double[] Timestamps) ParseProbe(string json)
        {
            var result = JsonUtility.FromJson<ProbeResult>(json);
            if (result?.streams?.Length != 1 || result.frames == null || result.frames.Length == 0)
                throw new InvalidDataException("MP4에 디코딩할 영상 프레임이 없습니다.");
            var stream = result.streams[0];
            if (stream.width <= 0 || stream.height <= 0) throw new InvalidDataException("잘못된 영상 해상도입니다.");
            _ = checked(stream.width * stream.height * 4);
            var stamps = new double[result.frames.Length];
            int duplicates = 0;
            for (int i = 0; i < stamps.Length; i++)
            {
                var frame = result.frames[i];
                if (frame.width != stream.width || frame.height != stream.height)
                    throw new InvalidDataException("해상도가 중간에 바뀌는 영상은 처리할 수 없습니다.");
                if (!Number(frame.pts_time, out stamps[i]) && !Number(frame.best_effort_timestamp_time, out stamps[i]))
                    throw new InvalidDataException($"프레임 {i}에 표시 타임스탬프가 없습니다.");
                if (i > 0 && stamps[i] < stamps[i - 1])
                    throw new InvalidDataException($"프레임 {i}의 표시 타임스탬프가 역전됐습니다.");
                if (i > 0 && stamps[i] == stamps[i - 1]) duplicates++;
            }

            int degrees = (360 - (stream.side_data_list?.FirstOrDefault()?.rotation ?? 0) % 360) % 360;
            if (degrees % 90 != 0) throw new InvalidDataException("영상 회전은 90도 단위만 지원합니다.");
            double duration = stamps[stamps.Length - 1] - stamps[0];
            if (Number(stream.duration, out double declaredDuration)) duration = Math.Max(duration, declaredDuration);
            int? declared = int.TryParse(stream.nb_frames, out int count) ? count : (int?)null;
            return (stream.width, stream.height, duration, degrees, declared, duplicates, stamps);
        }

        private static bool Number(string value, out double number) =>
            double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out number) &&
            !double.IsInfinity(number) && !double.IsNaN(number);

#pragma warning disable CS0649 // FFprobe JSON fields.
        [Serializable] private sealed class ProbeResult { public ProbeStream[] streams; public ProbeFrame[] frames; }
        [Serializable] private sealed class ProbeStream
        {
            public int width, height;
            public string nb_frames, duration;
            public ProbeRotation[] side_data_list;
        }
        [Serializable] private sealed class ProbeRotation { public int rotation; }
        [Serializable] private sealed class ProbeFrame { public string pts_time, best_effort_timestamp_time; public int width, height; }
#pragma warning restore CS0649
    }
}
