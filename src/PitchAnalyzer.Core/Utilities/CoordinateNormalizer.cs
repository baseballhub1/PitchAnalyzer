using System;
using System.Collections.Generic;
using PitchAnalyzer.Core.Analysis;
using PitchAnalyzer.Core.Models;

namespace PitchAnalyzer.Core.Utilities
{
    internal sealed class Frame
    {
        public Frame(int number, double? time) { Number = number; Time = time; }
        public int Number { get; }
        public double? Time { get; }
        public bool Rejected { get; set; }
        public HashSet<LandmarkType> Manual { get; } = new HashSet<LandmarkType>();
        public HashSet<LandmarkType> Interpolated { get; } = new HashSet<LandmarkType>();
        public Dictionary<LandmarkType, Point> Points { get; } = new Dictionary<LandmarkType, Point>();
    }

    internal static class CoordinateNormalizer
    {
        internal static bool Valid(VideoMetadata m) => m.Width > 0 && m.Height > 0 &&
            (m.ClockwiseRotationToUprightDegrees == 0 || m.ClockwiseRotationToUprightDegrees == 90 ||
             m.ClockwiseRotationToUprightDegrees == 180 || m.ClockwiseRotationToUprightDegrees == 270);

        internal static Frame Convert(PoseFrame input, double? time, VideoMetadata m, AnalysisSettings settings, bool stabilize = false)
        {
            var output = new Frame(input.FrameNumber, time);
            if (!Valid(m)) return output;

            foreach (var p in input.ImageLandmarks)
            {
                if (!ConfidenceValidator.Usable(p, settings.MinConfidence)) continue;
                double x = p.X * m.Width - (stabilize ? input.CameraOffsetX : 0);
                double y = p.Y * m.Height - (stabilize ? input.CameraOffsetY : 0);
                double width = m.Width;
                double height = m.Height;
                switch (m.ClockwiseRotationToUprightDegrees)
                {
                    case 90: (x, y, width, height) = (height - y, x, height, width); break;
                    case 180: (x, y) = (width - x, height - y); break;
                    case 270: (x, y, width, height) = (y, width - x, height, width); break;
                }
                if (m.HorizontallyMirroredAfterRotation) x = width - x;
                var point = new Point(x / height, y / height, ConfidenceValidator.Score(p));
                if (!output.Points.TryGetValue(p.Type, out var previous) || point.Confidence > previous.Confidence)
                    output.Points[p.Type] = point;
            }
            foreach (var correction in m.JointCorrections)
            {
                if (correction.Key.frame != input.FrameNumber) continue;
                var (x, y) = correction.Value;
                if (!(x >= 0 && x <= 1 && y >= 0 && y <= 1)) continue;
                output.Points[correction.Key.joint] = Normalize(x - (stabilize ? input.CameraOffsetX/m.Width : 0),
                    y - (stabilize ? input.CameraOffsetY/m.Height : 0), m, 1);
                output.Manual.Add(correction.Key.joint);
            }
            return output;
        }

        internal static Point Normalize(double x, double y, VideoMetadata m, double confidence)
        {
            (x, y) = m.ClockwiseRotationToUprightDegrees switch
            {
                90 => (1 - y, x), 180 => (1 - x, 1 - y), 270 => (y, 1 - x), _ => (x, y)
            };
            if (m.HorizontallyMirroredAfterRotation) x = 1 - x;
            double aspect = m.ClockwiseRotationToUprightDegrees % 180 == 0
                ? (double)m.Width / m.Height : (double)m.Height / m.Width;
            return new Point(x * aspect, y, confidence);
        }
    }
}
