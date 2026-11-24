#nullable enable
using System;
using System.Collections.Generic;
using PitchAnalyzer.Core.Models;

namespace PitchAnalyzer.Unity.Pose
{
    public static class PoseFrameConverter
    {
        public static PoseFrame Create(int number, double seconds, List<PoseLandmark>? image = null,
            List<PoseLandmark>? world = null) => new PoseFrame
        {
            FrameNumber = number, TimestampSeconds = seconds,
            ImageLandmarks = image ?? new List<PoseLandmark>(),
            WorldLandmarks = world ?? new List<PoseLandmark>()
        };

        public static (int width, int height) OrientRgba(byte[] raw, byte[] oriented,
            int width, int height, int rotation, bool mirror)
        {
            bool swap = rotation == 90 || rotation == 270;
            int outWidth = swap ? height : width;
            int outHeight = swap ? width : height;
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                (int dx, int dy) = rotation switch
                {
                    90 => (height - 1 - y, x), 180 => (width - 1 - x, height - 1 - y),
                    270 => (y, width - 1 - x), _ => (x, y)
                };
                if (mirror) dx = outWidth - 1 - dx;
                int from = (y * width + x) * 4, to = (dy * outWidth + dx) * 4;
                for (int i = 0; i < 4; i++) oriented[to + i] = raw[from + i];
            }
            return (outWidth, outHeight);
        }

        public static void RestoreImageCoordinates(PoseFrame frame, int rotation, bool mirror, double widthScale)
        {
            foreach (var point in frame.ImageLandmarks)
            {
                double x = mirror ? 1 - point.X : point.X;
                double y = point.Y;
                (point.X, point.Y) = rotation switch
                {
                    90 => (y, 1 - x), 180 => (1 - x, 1 - y), 270 => (1 - y, x), _ => (x, y)
                };
                point.Z *= widthScale;
            }
        }

        public static long VideoMilliseconds(double seconds)
        {
            // The plugin further multiplies this value by 1,000 to get microseconds.
            if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0 || seconds >= 9e12)
                throw new ArgumentOutOfRangeException(nameof(seconds), "잘못된 프레임 타임스탬프입니다.");
            return (long)Math.Round(seconds * 1000, MidpointRounding.AwayFromZero);
        }

        public static void ValidateSequence(IReadOnlyList<PoseImageFile> frames)
        {
            if (frames == null || frames.Count == 0) throw new ArgumentException("이미지 프레임이 없습니다.");
            int number = -1;
            long milliseconds = -1;
            foreach (var frame in frames)
            {
                long next = VideoMilliseconds(frame.Seconds);
                if (frame.Number <= number || next <= milliseconds)
                    throw new ArgumentException("프레임 번호와 밀리초 타임스탬프는 중복 없이 증가해야 합니다.");
                number = frame.Number;
                milliseconds = next;
            }
        }
    }
}
