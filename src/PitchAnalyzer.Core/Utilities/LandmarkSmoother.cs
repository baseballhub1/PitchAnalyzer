using System;
using System.Collections.Generic;
using PitchAnalyzer.Core.Analysis;

namespace PitchAnalyzer.Core.Utilities
{
    internal static class LandmarkSmoother
    {
        internal static Frame[] Smooth(Frame[] raw, AnalysisSettings settings)
        {
            var filtered = new Frame[raw.Length];
            for (int i = 0; i < raw.Length; i++)
            {
                Frame center = raw[i];
                var output = new Frame(center.Number, center.Time);
                filtered[i] = output;
                foreach (var landmark in center.Points)
                {
                    double x = landmark.Value.X, y = landmark.Value.Y, weightSum = 1;
                    double confidence = landmark.Value.Confidence;
                    for (int direction = -1; direction <= 1; direction += 2)
                    {
                        for (int j = i + direction; j >= 0 && j < raw.Length; j += direction)
                        {
                            var neighbor = raw[j];
                            if (!center.Time.HasValue || !neighbor.Time.HasValue ||
                                TimingAnalyzer.Step(raw, Math.Max(j, j - direction), settings) == null ||
                                !neighbor.Points.TryGetValue(landmark.Key, out var point)) break;
                            double distance = Math.Abs(neighbor.Time.Value - center.Time.Value);
                            if (distance >= settings.SmoothingRadiusSeconds) break;
                            double weight = 1 - distance / settings.SmoothingRadiusSeconds;
                            x += point.X * weight;
                            y += point.Y * weight;
                            weightSum += weight;
                            confidence = Math.Min(confidence, point.Confidence);
                        }
                    }
                    output.Points.Add(landmark.Key, new Point(x / weightSum, y / weightSum, confidence));
                }
            }
            return filtered;
        }
    }
}
