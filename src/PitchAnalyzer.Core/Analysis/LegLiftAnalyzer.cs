using System;
using System.Linq;
using PitchAnalyzer.Core.Models;
using PitchAnalyzer.Core.Utilities;

namespace PitchAnalyzer.Core.Analysis
{
    internal sealed class StandingReference
    {
        internal StandingReference(double height, double ground, double confidence, Frame frame, string basis = "nose-to-ground proxy")
        { Height = height; Ground = ground; Confidence = confidence; Frame = frame; Basis = basis; }
        internal double Height { get; }
        internal double Ground { get; }
        internal double Confidence { get; }
        internal Frame Frame { get; }
        internal string Basis { get; }
    }

    internal static class LegLiftAnalyzer
    {
        internal static StandingReference? FindReference(Frame[] raw, VideoMetadata m, AnalysisSettings settings, int? requestedReference, bool mediaPipe)
        {
            if (m.ReferenceTopY.HasValue || m.ReferenceGroundY.HasValue)
            {
                var frame = raw.FirstOrDefault(f => f.Number == requestedReference);
                if (frame == null || !(m.ReferenceTopY >= 0 && m.ReferenceGroundY <= 1 &&
                    m.ReferenceGroundY - m.ReferenceTopY >= settings.StandingMinimumHeight)) return null;
                return new StandingReference(m.ReferenceGroundY!.Value - m.ReferenceTopY!.Value,
                    m.ReferenceGroundY.Value, 1, frame, "manual projected stature");
            }
            var candidates = requestedReference.HasValue ? raw.Where(f => f.Number == requestedReference)
                : mediaPipe ? raw.Where(f => !f.Rejected).Take(12) : raw.Take(1);
            foreach (var f in candidates)
            {
                if (!f.Points.TryGetValue(LandmarkType.Nose, out var nose) ||
                    !f.Points.TryGetValue(LandmarkType.LeftHeel, out var lh) ||
                    !f.Points.TryGetValue(LandmarkType.RightHeel, out var rh) ||
                    !f.Points.TryGetValue(LandmarkType.LeftFootIndex, out var lt) ||
                    !f.Points.TryGetValue(LandmarkType.RightFootIndex, out var rt)) continue;
                double? leftAngle = AngleAnalyzer.Joint(f, LandmarkType.LeftHip, LandmarkType.LeftKnee, LandmarkType.LeftAnkle).Value;
                double? rightAngle = AngleAnalyzer.Joint(f, LandmarkType.RightHip, LandmarkType.RightKnee, LandmarkType.RightAnkle).Value;
                var torso = AngleAnalyzer.Torso(f);
                if (!(leftAngle >= settings.StandingMinimumKneeAngle && rightAngle >= settings.StandingMinimumKneeAngle &&
                      torso.Value <= settings.StandingMaximumTilt)) continue;
                Point leftGround = Point.Midpoint(lh, lt);
                Point rightGround = Point.Midpoint(rh, rt);
                double ground = (leftGround.Y + rightGround.Y) / 2;
                double height = ground - nose.Y;
                if (height >= settings.StandingMinimumHeight &&
                    Math.Abs(leftGround.Y - rightGround.Y) <= settings.PlantGroundTolerance)
                    return new StandingReference(height, ground,
                        Math.Min(.7, Math.Min(nose.Confidence, Math.Min(leftGround.Confidence, rightGround.Confidence))), f);
            }
            return null;
        }

        internal static MeasurementResult Height(Frame? frame, LandmarkType joint, StandingReference? reference)
        {
            if (reference != null && frame != null && frame.Points.TryGetValue(joint, out var p))
                return new MeasurementResult((reference.Ground - p.Y) / reference.Height * 100, "%", frame.Number,
                    Math.Min(reference.Confidence, p.Confidence), frame.Time, reference.Basis, frame.Manual.Contains(joint));
            return new MeasurementResult("%", "Standing reference or joint landmark unavailable.");
        }

        internal static (MeasurementResult height, MeasurementResult time) Maximum(Frame[] frames, LandmarkType joint,
            StandingReference? reference, PitchingEvent start, PitchingEvent peak, PitchingEvent plant,
            int? manualFrame, PitchingEvent release, bool mediaPipe)
        {
            if (!manualFrame.HasValue && !(mediaPipe ? start.Success || peak.Success || plant.Success || release.Success : start.Success && peak.Success))
                return (new MeasurementResult("%", "Leg lift interval unavailable."), new MeasurementResult("s", "Leg lift interval unavailable."));
            Frame? maximum = null;
            MeasurementResult best = new MeasurementResult("%", "Standing reference or joint landmark unavailable.");
            int lower = start.FrameNumber ?? int.MinValue;
            int upper = plant.FrameNumber ?? release.FrameNumber ?? peak.FrameNumber ?? int.MaxValue;
            if (!mediaPipe) upper = plant.FrameNumber ?? peak.FrameNumber ?? int.MaxValue;
            foreach (Frame frame in frames.Where(f => manualFrame.HasValue ? f.Number == manualFrame :
                         f.Number >= lower && f.Number <= upper && (start.Success || !release.TimestampSeconds.HasValue ||
                         !f.Time.HasValue || f.Time >= release.TimestampSeconds - 1.25)))
            {
                var height = Height(frame, joint, reference);
                if (height.Success && (!best.Success || height.Value > best.Value))
                {
                    best = height;
                    maximum = frame;
                }
            }
            return (best.At(maximum?.Time, manualFrame.HasValue), TimingAnalyzer.Duration(start.TimestampSeconds, maximum?.Time, maximum?.Number)
                .At(maximum?.Time, manualFrame.HasValue));
        }
    }
}
