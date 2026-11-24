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
        public Dictionary<LandmarkType, Point> Points { get; } = new Dictionary<LandmarkType, Point>();
    }

    internal static class CoordinateNormalizer
    {
        internal static bool Valid(VideoMetadata m) => m.Width > 0 && m.Height > 0 &&
            (m.ClockwiseRotationToUprightDegrees == 0 || m.ClockwiseRotationToUprightDegrees == 90 ||
             m.ClockwiseRotationToUprightDegrees == 180 || m.ClockwiseRotationToUprightDegrees == 270);

        internal static Frame Convert(PoseFrame input, double? time, VideoMetadata m, AnalysisSettings settings)
        {
            var output = new Frame(input.FrameNumber, time);
            if (!Valid(m)) return output;

            foreach (var p in input.ImageLandmarks)
            {
                if (!ConfidenceValidator.Usable(p, settings.MinConfidence)) continue;
                double x = p.X * m.Width;
                double y = p.Y * m.Height;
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
            return output;
        }
    }
}
