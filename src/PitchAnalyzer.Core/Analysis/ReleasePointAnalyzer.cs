using System;
using PitchAnalyzer.Core.Models;
using PitchAnalyzer.Core.Utilities;

namespace PitchAnalyzer.Core.Analysis
{
    internal static class ReleasePointAnalyzer
    {
        internal static (Frame? frame, double? confidence) Find(Frame[] frames, Frame plant,
            PitchJoints joints, AnalysisSettings settings)
        {
            if (!plant.Time.HasValue || !plant.Points.TryGetValue(joints.FrontAnkle, out var front) ||
                !plant.Points.TryGetValue(joints.RearAnkle, out var rear)) return (null, null);
            double direction = Math.Sign(front.X - rear.X);
            if (direction == 0) return (null, null);

            Frame? best = null;
            double? confidence = null;
            double bestScore = double.NegativeInfinity;
            for (int i = 1; i < frames.Length; i++)
            {
                Frame frame = frames[i];
                if (frame.Number <= plant.Number || !frame.Time.HasValue ||
                    frame.Time.Value - plant.Time.Value > settings.ReleaseWindowSeconds) continue;
                double? dt = TimingAnalyzer.Step(frames, i, settings);
                if (!dt.HasValue || !frame.Points.TryGetValue(joints.Wrist, out var wrist) ||
                    !frames[i - 1].Points.TryGetValue(joints.Wrist, out var previous)) continue;
                Point motion = wrist - previous;
                double speed = motion.Length / dt.Value;
                if (!GeometryUtils.Finite(speed) || speed < settings.ReleaseMinimumSpeed || motion.Length <= 0) continue;
                double forward = motion.X * direction / motion.Length;
                var elbow = AngleAnalyzer.Joint(frame, joints.Shoulder, joints.Elbow, joints.Wrist);
                if (forward < settings.ReleaseMinimumForwardFraction || !elbow.Value.HasValue ||
                    elbow.Value.Value < settings.ReleaseMinimumElbowAngle) continue;
                double score = speed * forward * elbow.Value.Value / 180;
                if (score <= bestScore) continue;
                best = frame;
                bestScore = score;
                confidence = Math.Min(.8, Math.Min(motion.Confidence, elbow.Confidence!.Value));
            }
            return (best, confidence);
        }

        internal static (MeasurementResult x, MeasurementResult y) WristOffset(Frame? frame, PitchJoints joints,
            StandingReference? reference)
        {
            if (frame == null || reference == null || !frame.Points.TryGetValue(joints.Wrist, out var wrist) ||
                !frame.Points.TryGetValue(joints.Shoulder, out var shoulder))
                return (new MeasurementResult("%", "Standing reference or arm landmarks unavailable."),
                    new MeasurementResult("%", "Standing reference or arm landmarks unavailable."));
            Point offset = wrist - shoulder;
            double confidence = Math.Min(reference.Confidence, offset.Confidence);
            bool manual = frame.Manual.Contains(joints.Wrist) || frame.Manual.Contains(joints.Shoulder);
            return (new MeasurementResult(offset.X / reference.Height * 100, "%", frame.Number, confidence, frame.Time, reference.Basis, manual),
                new MeasurementResult(-offset.Y / reference.Height * 100, "%", frame.Number, confidence, frame.Time, reference.Basis, manual));
        }
    }
}
