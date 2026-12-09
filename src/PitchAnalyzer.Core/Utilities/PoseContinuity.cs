using System;
using System.Collections.Generic;
using PitchAnalyzer.Core.Analysis;
using PitchAnalyzer.Core.Models;

namespace PitchAnalyzer.Core.Utilities
{
    internal static class PoseContinuity
    {
        internal static void Check(Frame[] frames, VideoMetadata metadata, AnalysisSettings settings, List<string> diagnostics)
        {
            Frame? last = null;
            Point previousCenter = default;
            double previousSize = 0;
            int rejected = 0;
            double aspect = metadata.Width > 0 && metadata.Height > 0 ?
                metadata.ClockwiseRotationToUprightDegrees % 180 == 0 ? (double)metadata.Width / metadata.Height :
                (double)metadata.Height / metadata.Width : 1;
            foreach (var frame in frames)
            {
                if (!Torso(frame, out var hips, out var shoulders))
                {
                    if (metadata.PitcherRegion.HasValue) Reject(frame);
                    continue;
                }
                var center = Point.Midpoint(hips, shoulders);
                double size = (hips - shoulders).Length;
                if (size <= 1e-6) continue;
                if (metadata.PitcherRegion is { } region &&
                    (center.X / aspect < region.left || center.X / aspect > region.right ||
                    center.Y < region.top || center.Y > region.bottom))
                {
                    Reject(frame);
                    continue;
                }
                if (last != null)
                {
                    double ratio = Math.Max(previousSize / size, size / previousSize);
                    double elapsed = Math.Min(settings.MaxTrackingGapSeconds, Math.Max(.01, (frame.Time - last.Time) ?? .04));
                    if (ratio > settings.MaximumTorsoScaleRatio ||
                        (center - previousCenter).Length > Math.Max(previousSize * .65, elapsed * settings.MaximumTorsoShiftPerSecond))
                    {
                        Reject(frame);
                        continue;
                    }
                }
                last = frame;
                previousCenter = center;
                previousSize = size;
            }
            int spikes = 0;
            for (int i = 1; i + 1 < frames.Length; i++)
            {
                var before = frames[i - 1];
                var frame = frames[i];
                var after = frames[i + 1];
                if (!(after.Time - before.Time <= .12) || !TimingAnalyzer.Step(frames, i, settings).HasValue ||
                    !TimingAnalyzer.Step(frames, i + 1, settings).HasValue || before.Rejected || after.Rejected) continue;
                var remove = new List<LandmarkType>();
                foreach (var point in frame.Points)
                    if (!frame.Manual.Contains(point.Key) && before.Points.TryGetValue(point.Key, out var a) &&
                        after.Points.TryGetValue(point.Key, out var b) &&
                        (a - b).Length < Math.Max(.045, (after.Time - before.Time)!.Value * 1.2) &&
                        (point.Value - a).Length > .14 && (point.Value - b).Length > .14) remove.Add(point.Key);
                foreach (var id in remove) frame.Points.Remove(id);
                spikes += remove.Count;
            }
            if (spikes > 0) diagnostics.Add($"Isolated landmark spikes rejected: {spikes}.");
            if (rejected > 0) diagnostics.Add($"Tracking discontinuity or pitcher region mismatch at {rejected} frames.");
            if (metadata.CameraMotionOrTilt) diagnostics.Add("Camera motion, tilt or zoom was reported by the operator.");

            void Reject(Frame frame)
            {
                rejected++;
                frame.Rejected = true;
                var manual = new Dictionary<LandmarkType, Point>();
                foreach (var joint in frame.Manual) manual[joint] = frame.Points[joint];
                frame.Points.Clear();
                foreach (var pair in manual) frame.Points.Add(pair.Key, pair.Value);
            }
        }

        internal static bool Torso(Frame f, out Point hips, out Point shoulders)
        {
            bool h = Pair(f, LandmarkType.LeftHip, LandmarkType.RightHip, out hips);
            bool s = Pair(f, LandmarkType.LeftShoulder, LandmarkType.RightShoulder, out shoulders);
            return h && s;
        }

        internal static bool Pair(Frame f, LandmarkType a, LandmarkType b, out Point point)
        {
            point = default;
            if (!f.Points.TryGetValue(a, out var first) || !f.Points.TryGetValue(b, out var second)) return false;
            point = Point.Midpoint(first, second);
            return true;
        }
    }
}
