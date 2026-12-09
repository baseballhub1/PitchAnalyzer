using System;
using PitchAnalyzer.Core.Models;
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
                output.Rejected = center.Rejected;
                output.Manual.UnionWith(center.Manual);
                foreach (var landmark in center.Points)
                {
                    if (center.Manual.Contains(landmark.Key)) { output.Points.Add(landmark.Key, landmark.Value); continue; }
                    if (i > 0 && i + 1 < raw.Length && TimingAnalyzer.Step(raw, i, settings) is double before &&
                        TimingAnalyzer.Step(raw, i+1, settings) is double after && before+after <= settings.InterpolationSeconds &&
                        raw[i-1].Points.TryGetValue(landmark.Key, out var left) && raw[i+1].Points.TryGetValue(landmark.Key, out var right) &&
                        !raw[i-1].Manual.Contains(landmark.Key) && !raw[i+1].Manual.Contains(landmark.Key) &&
                        landmark.Key != LandmarkType.LeftWrist && landmark.Key != LandmarkType.RightWrist &&
                        landmark.Key != LandmarkType.LeftElbow && landmark.Key != LandmarkType.RightElbow &&
                        (right-left).Length < .035 && (landmark.Value-left).Length > .09 && (landmark.Value-right).Length > .09)
                    {
                        double t = before/(before+after);
                        output.Points.Add(landmark.Key, new Point(left.X+(right.X-left.X)*t, left.Y+(right.Y-left.Y)*t,
                            Math.Min(left.Confidence, right.Confidence)*.8));
                        output.Interpolated.Add(landmark.Key);
                        continue;
                    }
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
                            // Reduce neighbor influence during fast motion to avoid flattening the release peak.
                            double speed = (point - landmark.Value).Length / Math.Max(distance, 1e-6);
                            weight /= 1 + speed * speed;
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

        internal static void FillShortGaps(Frame[] raw, Frame[] filtered, AnalysisSettings settings)
        {
            foreach (LandmarkType landmark in Enum.GetValues(typeof(LandmarkType)))
            {
                // Release is estimated only from observed wrist and elbow motion.
                if (landmark == LandmarkType.LeftWrist || landmark == LandmarkType.RightWrist ||
                    landmark == LandmarkType.LeftElbow || landmark == LandmarkType.RightElbow) continue;
                int left = -1;
                for (int i = 0; i < raw.Length; i++)
                {
                    var current = raw[i];
                    if (current.Rejected || !current.Time.HasValue ||
                        (i > 0 && !TimingAnalyzer.Step(raw, i, settings).HasValue)) left = -1;
                    if (!current.Points.TryGetValue(landmark, out var b) || current.Rejected) continue;
                    if (left >= 0 && i > left + 1 && i - left <= 3 &&
                        current.Time - raw[left].Time <= settings.InterpolationSeconds)
                    {
                        var a = raw[left].Points[landmark];
                        double span = (current.Time - raw[left].Time)!.Value;
                        if ((a - b).Length <= .14 && !raw[left].Manual.Contains(landmark) && !current.Manual.Contains(landmark))
                        {
                            for (int j = left + 1; j < i; j++)
                            {
                                double t = (raw[j].Time - raw[left].Time)!.Value / span;
                                filtered[j].Points[landmark] = new Point(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t,
                                    Math.Min(a.Confidence, b.Confidence) * .8);
                                filtered[j].Interpolated.Add(landmark);
                            }
                        }
                    }
                    left = i;
                }
            }
        }
    }
}
