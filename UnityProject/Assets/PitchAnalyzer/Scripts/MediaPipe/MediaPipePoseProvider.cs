using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using PitchAnalyzer.Core.Interfaces;
using PitchAnalyzer.Core.Models;
using Unity.Collections;
using UnityEngine;

namespace PitchAnalyzer.Unity.Pose
{
    // Construct one provider per clip. Unity decoding and texture callbacks run on the caller's main thread.
    public sealed class MediaPipePoseProvider : IPoseProvider
    {
        private readonly MediaPipeConfiguration settings;
        private readonly IReadOnlyList<PoseImageFile> files;
        private readonly MediaPipeModelLoader models;
        private readonly Texture2D texture;
        private readonly IProgress<PoseReadProgress> progress;
        private readonly Action<PoseFrame, double, double> detected;
        private readonly Action preparing;

        public MediaPipePoseProvider(MediaPipeConfiguration settings, IReadOnlyList<PoseImageFile> files,
            MediaPipeModelLoader models, Texture2D texture, IProgress<PoseReadProgress> progress = null,
            Action<PoseFrame, double, double> detected = null, Action preparing = null)
        {
            this.settings = settings;
            this.files = files;
            this.models = models;
            this.texture = texture;
            this.progress = progress;
            this.detected = detected;
            this.preparing = preparing;
        }

        public async Task<PoseVideo> LoadAsync(string input, CancellationToken cancellationToken = default)
        {
            settings.Validate();
            PoseFrameConverter.ValidateSequence(files);
            if (settings.Mode == PoseMode.Image && files.Count != 1)
                throw new ArgumentException("IMAGE 모드는 이미지 한 장만 입력받습니다.");
            using var source = new ImageSource(settings, files, models, texture, detected, preparing);
            return await new PoseProviderAdapter(source, progress).LoadAsync(input, cancellationToken);
        }

        public static async Task ReadTextureAsync(Texture2D target, string path, CancellationToken token)
        {
            byte[] encoded = await File.ReadAllBytesAsync(path, token);
            token.ThrowIfCancellationRequested();
            if (!target.LoadImage(encoded, false))
                throw new InvalidDataException("PNG/JPEG 이미지 해석 실패: " + Path.GetFileName(path));
            target.IncrementUpdateCount();
        }

        private sealed class ImageSource : IPoseFrameSource, IDisposable
        {
            private readonly MediaPipeConfiguration config;
            private readonly IReadOnlyList<PoseImageFile> frames;
            private readonly MediaPipeModelLoader loader;
            private readonly Texture2D image;
            private readonly bool ownsTexture;
            private readonly Action<PoseFrame, double, double> detected;
            private readonly Action preparing;
            private int width, height;
            private byte[] rgba, oriented;

            public ImageSource(MediaPipeConfiguration config, IReadOnlyList<PoseImageFile> frames,
                MediaPipeModelLoader loader, Texture2D image, Action<PoseFrame, double, double> detected, Action preparing)
            {
                this.config = config;
                this.frames = frames;
                this.loader = loader;
                this.detected = detected;
                this.preparing = preparing;
                ownsTexture = !image;
                this.image = image ? image : new Texture2D(2, 2, TextureFormat.RGBA32, false);
            }

            public async Task<VideoMetadata> ReadMetadataAsync(string input, CancellationToken token)
            {
                preparing?.Invoke();
                await ReadTextureAsync(image, frames[0].Path, token);
                width = image.width;
                height = image.height;
                rgba = new byte[checked(width * height * 4)];
                if (config.Rotation != 0 || config.Mirror) oriented = new byte[rgba.Length];
                return new VideoMetadata
                {
                    Width = width, Height = height, DurationSeconds = frames[frames.Count - 1].Seconds,
                    ThrowingHand = config.ThrowingHand, ClockwiseRotationToUprightDegrees = config.Rotation,
                    HorizontallyMirroredAfterRotation = config.Mirror
                };
            }

            public async IAsyncEnumerable<PoseFrame> ReadFramesAsync(string input, [EnumeratorCancellation] CancellationToken token)
            {
                var model = await loader.LoadAsync(config.Model, token);
                await using var service = await MediaPipePoseService.OpenAsync(model, config, token);
                for (int i = 0; i < frames.Count; i++)
                {
                    token.ThrowIfCancellationRequested();
                    var file = frames[i];
                    if (i != 0)
                    {
                        preparing?.Invoke();
                        await ReadTextureAsync(image, file.Path, token);
                    }
                    if (image.width != width || image.height != height)
                        throw new InvalidDataException("프레임 해상도가 다릅니다: " + Path.GetFileName(file.Path));

                    CopyTopDownRgba(image, rgba);
                    int inferenceWidth = width, inferenceHeight = height;
                    if (oriented != null)
                        (inferenceWidth, inferenceHeight) = await Task.Run(() =>
                            PoseFrameConverter.OrientRgba(rgba, oriented, width, height, config.Rotation, config.Mirror), token);
                    var frame = await service.DetectAsync(oriented ?? rgba, inferenceWidth, inferenceHeight, file, token);
                    if (oriented != null) PoseFrameConverter.RestoreImageCoordinates(frame, config.Rotation, config.Mirror, (double)inferenceWidth / width);
                    detected?.Invoke(frame, service.InitializationMs, service.LastInferenceMs);
                    yield return frame;
                }
            }

            public void Dispose()
            {
                if (ownsTexture && image) UnityEngine.Object.Destroy(image);
            }
        }

        public static void CopyTopDownRgba(Texture2D texture, byte[] destination)
        {
            var data = texture.GetRawTextureData<byte>();
            int width = texture.width, height = texture.height;
            var format = texture.format;
            if (format != TextureFormat.RGBA32 && format != TextureFormat.RGB24 &&
                format != TextureFormat.ARGB32 && format != TextureFormat.BGRA32)
                throw new NotSupportedException("지원하지 않는 이미지 픽셀 형식: " + format);
            int channels = format == TextureFormat.RGB24 ? 3 : 4;

            for (int row = 0; row < height; row++)
            {
                int source = (height - 1 - row) * width * channels;
                int target = row * width * 4;
                if (format == TextureFormat.RGBA32)
                {
                    NativeArray<byte>.Copy(data, source, destination, target, width * 4);
                    continue;
                }

                for (int column = 0; column < width; column++, source += channels, target += 4)
                {
                    int red = format == TextureFormat.BGRA32 ? 2 : format == TextureFormat.ARGB32 ? 1 : 0;
                    int green = format == TextureFormat.ARGB32 ? 2 : 1;
                    int blue = format == TextureFormat.BGRA32 ? 0 : format == TextureFormat.ARGB32 ? 3 : 2;
                    destination[target] = data[source + red];
                    destination[target + 1] = data[source + green];
                    destination[target + 2] = data[source + blue];
                    destination[target + 3] = channels == 3 ? (byte)255 : data[source + (format == TextureFormat.ARGB32 ? 0 : 3)];
                }
            }
        }
    }
}
