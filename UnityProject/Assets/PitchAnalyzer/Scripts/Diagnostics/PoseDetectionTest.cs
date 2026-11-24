using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using PitchAnalyzer.Core.Models;
using UnityEngine;

namespace PitchAnalyzer.Unity.Pose
{
    public static class PoseDetectionTest
    {
        public static bool HasImageExtension(string path) =>
            new[] { ".png", ".jpg", ".jpeg" }.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

        public static PoseImageFile[] ReadSequence(string path, double fps)
        {
            if (File.Exists(path) && string.Equals(Path.GetExtension(path), ".json", StringComparison.OrdinalIgnoreCase))
            {
                var manifest = JsonUtility.FromJson<Sequence>(File.ReadAllText(path));
                if (manifest?.frames == null) throw new InvalidDataException("JSON에 frames 배열이 필요합니다.");
                var root = Path.GetDirectoryName(Path.GetFullPath(path));
                var frames = manifest.frames.Select(frame =>
                {
                    if (frame == null || string.IsNullOrWhiteSpace(frame.file) || !HasImageExtension(frame.file))
                        throw new InvalidDataException("프레임의 PNG/JPEG 경로가 누락되었습니다.");
                    return new PoseImageFile(Path.Combine(root, frame.file), frame.number, frame.seconds);
                }).ToArray();
                PoseFrameConverter.ValidateSequence(frames);
                return frames;
            }

            if (!(fps > 0) || fps > 1000) throw new ArgumentException("테스트 FPS는 0 초과 1000 이하여야 합니다.");
            var generated = Directory.EnumerateFiles(path).Where(HasImageExtension).OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                .Select((file, index) => new PoseImageFile(file, index, index / fps)).ToArray();
            PoseFrameConverter.ValidateSequence(generated);
            return generated;
        }

        public static void Save(string path, PoseVideo video, bool syntheticTimestamps)
        {
            var text = new StringBuilder(8192);
            using var output = new StreamWriter(path, false, new UTF8Encoding(false));
            var m = video.Metadata;
            text.Append("{\"source\":2,\"syntheticTimestamps\":").Append(syntheticTimestamps ? "true" : "false")
                .Append(",\"metadata\":{\"width\":").Append(m.Width).Append(",\"height\":").Append(m.Height)
                .Append(",\"throwingHand\":").Append((int)m.ThrowingHand)
                .Append(",\"clockwiseRotationToUprightDegrees\":").Append(m.ClockwiseRotationToUprightDegrees)
                .Append(",\"horizontallyMirroredAfterRotation\":").Append(m.HorizontallyMirroredAfterRotation ? "true" : "false")
                .Append(",\"durationSeconds\":").Append(Number(m.DurationSeconds)).Append("},\"frames\":[");
            for (int i = 0; i < video.Frames.Count; i++)
            {
                if (i > 0) text.Append(',');
                output.Write(text.ToString());
                text.Clear();
                var frame = video.Frames[i];
                text.Append("{\"frameNumber\":").Append(frame.FrameNumber)
                    .Append(",\"timestampSeconds\":").Append(Number(frame.TimestampSeconds))
                    .Append(",\"imageLandmarks\":");
                AppendPoints(text, frame.ImageLandmarks);
                text.Append(",\"worldLandmarks\":");
                AppendPoints(text, frame.WorldLandmarks);
                text.Append('}');
            }
            output.Write(text.Append("]}").ToString());
        }

        private static void AppendPoints(StringBuilder text, IReadOnlyList<PoseLandmark> points)
        {
            text.Append('[');
            for (int i = 0; i < points.Count; i++)
            {
                if (i > 0) text.Append(',');
                var p = points[i];
                text.Append("{\"type\":").Append(p.Number).Append(",\"x\":").Append(Number(p.X))
                    .Append(",\"y\":").Append(Number(p.Y)).Append(",\"z\":").Append(Number(p.Z))
                    .Append(",\"visibility\":").Append(Number(p.Visibility)).Append(",\"presence\":")
                    .Append(Number(p.Presence)).Append('}');
            }
            text.Append(']');
        }

        private static string Number(double? value) => !value.HasValue || double.IsNaN(value.Value) || double.IsInfinity(value.Value)
            ? "null" : value.Value.ToString("R", CultureInfo.InvariantCulture);

#pragma warning disable CS0649 // Unity supplies these fields from the sequence manifest.
        [Serializable] private sealed class Sequence { public SequenceFrame[] frames; }
#pragma warning disable CS0649 // Unity supplies these fields from the sequence manifest.
        [Serializable] private sealed class SequenceFrame
        {
            public string file;
            public int number = -1;
            public double seconds = double.NaN;
        }
#pragma warning restore CS0649
    }
}
