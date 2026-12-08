using System;
using System.Collections.Generic;
using System.Linq;
using PitchAnalyzer.Core.Models;
using PitchAnalyzer.Core.Utilities;

namespace PitchAnalyzer.Core.Analysis
{
    internal static class QualityAnalyzer
    {
        internal static MotionSample[] Motion(Frame[] frames, PitchJoints j, StandingReference? standing, double aspect) => frames.Select(f =>
        {
            string State(LandmarkType id) => !f.Points.ContainsKey(id) ? "Missing" : f.Manual.Contains(id) ? "Manual" : f.Interpolated.Contains(id) ? "Interpolated" : "Detected";
            MeasurementResult Wrist(bool horizontal) => f.Points.TryGetValue(j.Wrist, out var p)
                ? new MeasurementResult(horizontal ? p.X/aspect : p.Y, "norm", f.Number, p.Confidence, f.Time, "upright-image", f.Manual.Contains(j.Wrist))
                : new MeasurementResult("norm", "Wrist observation unavailable.");
            return new MotionSample(f.Number, f.Time, Wrist(true), Wrist(false), LegLiftAnalyzer.Height(f, j.FrontKnee, standing),
                LegLiftAnalyzer.Height(f, j.FrontAnkle, standing), State(j.Wrist), State(j.FrontKnee), State(j.FrontAnkle));
        }).ToArray();

        internal static JointQuality[] Joints(Frame[] frames) => Enum.GetValues(typeof(LandmarkType)).Cast<LandmarkType>()
            .Select(j =>
            {
                var points = frames.Where(f => f.Points.ContainsKey(j) && !f.Interpolated.Contains(j) && !f.Manual.Contains(j))
                    .Select(f => f.Points[j]).ToArray();
                return new JointQuality(j, frames.Length == 0 ? 0 : (double)points.Length / frames.Length,
                    points.Length == 0 ? 0 : points.Average(p => p.Confidence));
            }).ToArray();

        internal static AngleSample[] Angles(Frame[] frames, PitchJoints j) => frames.Select(f => new AngleSample(f.Number, f.Time,
            AngleAnalyzer.Joint(f, j.Shoulder, j.Elbow, j.Wrist), AngleAnalyzer.Joint(f, j.FrontHip, j.FrontKnee, j.FrontAnkle),
            AngleAnalyzer.Torso(f).At(f.Time, f.Manual.Count > 0),
            AngleAnalyzer.BodyLine(f, LandmarkType.LeftShoulder, LandmarkType.RightShoulder),
            AngleAnalyzer.BodyLine(f, LandmarkType.LeftHip, LandmarkType.RightHip))).ToArray();

        internal static void Apply(PitchingMetrics metrics, Frame[] frames, PitchJoints j, VideoMetadata metadata, AnalysisSettings settings)
        {
            foreach (var entry in metrics.Values)
            {
                var value = entry.Value;
                var phases = Phases(entry.Key);
                var events = phases.Where(metrics.Events.ContainsKey).Select(p => metrics.Events[p]).ToArray();
                var required = Required(entry.Key, j);
                var ends = events.Where(e => e.Success).Select(e => e.FrameNumber!.Value).ToList();
                if (value.FrameNumber.HasValue) ends.Add(value.FrameNumber.Value);
                int lower = ends.Count == 0 ? int.MinValue : ends.Min() - 2;
                int upper = ends.Count == 0 ? int.MaxValue : ends.Max() + 2;
                var window = frames.Where(f => f.Number >= lower && f.Number <= upper).ToArray();
                double coverage = window.Length == 0 ? 0 : window.Average(f => required.Length == 0 ? 1 :
                    required.Count(id => f.Points.ContainsKey(id) && !f.Interpolated.Contains(id)) / (double)required.Length);
                var observed = window.SelectMany(f => required.Where(f.Points.ContainsKey).Select(id => f.Points[id].Confidence)).ToArray();
                double confidence = observed.Length == 0 ? 0 : observed.Average();
                if (value.Confidence.HasValue) confidence = Math.Min(confidence, value.Confidence.Value);
                double continuity = window.Length < 2 ? 0 :
                    Enumerable.Range(1, window.Length - 1).Count(i => TimingAnalyzer.Step(window, i, settings).HasValue) /
                    (double)Math.Max(1, window[window.Length - 1].Number - window[0].Number);
                var steps = Enumerable.Range(1, Math.Max(0, window.Length - 1))
                    .Select(i => (window[i].Time - window[i - 1].Time) / metadata.CaptureSecondsPerPlaybackSecond)
                    .Where(t => t > 0).Select(t => t!.Value).OrderBy(t => t).ToArray();
                bool lowFps = steps.Length > 0 && steps[steps.Length / 2] > .050001;
                double clarity = events.Length == 0 ? 1 : events.Min(e => e.Success ? e.IsManual ? .7 : e.Confidence ?? .5 : 0);
                var reasons = new List<string>();
                if (coverage < .8) reasons.Add("Required joints are missing, rejected or interpolated in the local interval.");
                if (confidence < .7) reasons.Add("Joint or reference confidence is low.");
                if (continuity < .9) reasons.Add("Frame numbers or timestamps are discontinuous.");
                if (lowFps) reasons.Add("Sampling below 20 FPS limits event timing precision.");
                if (clarity < .7) reasons.Add("Event evidence is weak or incomplete; inspect candidate frames.");
                if (value.IsManual) reasons.Add("Uses operator supplied event or joint correction; not independently validated.");
                if (!value.Success) reasons.Add(value.FailureReason ?? "Measurement unavailable.");
                if (metadata.CameraMotionOrTilt) reasons.Add("Camera motion, tilt or zoom requires operator review.");
                double score = .30 * coverage + .25 * confidence + .25 * continuity + .20 * clarity;
                var status = !value.Success
                    ? (events.Any(e => !e.Success) && coverage >= .8 && frames.Length > 0
                        ? MeasurementStatus.NeedsManualCorrection : MeasurementStatus.Unavailable)
                    : metadata.CameraMotionOrTilt || continuity < .5 ? MeasurementStatus.NeedsManualCorrection
                    : score < .75 || coverage < .8 || confidence < .7 || clarity < .5 || lowFps
                        ? MeasurementStatus.LowConfidence : MeasurementStatus.Measured;
                value.Quality = new MeasurementQuality(status, value.Success ? score : 0, coverage, confidence,
                    continuity, clarity, reasons.AsReadOnly());
                value.Limitation = value.Unit == "s" || value.Unit == "frame" ?
                    "Pose-based event estimate; temporal precision is limited by frame sampling."
                    : entry.Key >= Metric.ReleaseShoulderLineAngle
                        ? "Projected 2D line orientation only; cannot measure anatomical axial rotation or 3D hip-shoulder separation."
                        : "Projected 2D measurement; camera perspective affects values. Relative height uses a stature proxy, not absolute height.";
            }
        }

        private static PitchingPhase[] Phases(Metric metric)
        {
            switch (metric)
            {
                case Metric.TimeToEstimatedRelease: return new[] { PitchingPhase.Start, PitchingPhase.EstimatedRelease };
                case Metric.TotalTime: return new[] { PitchingPhase.Start, PitchingPhase.End };
                case Metric.TimeToPeakLegLift: return new[] { PitchingPhase.Start, PitchingPhase.PeakLegLift };
                case Metric.PeakLegLiftToFootPlant: return new[] { PitchingPhase.PeakLegLift, PitchingPhase.FootPlant };
                case Metric.FootPlantToEstimatedRelease: return new[] { PitchingPhase.FootPlant, PitchingPhase.EstimatedRelease };
                case Metric.ReleaseToEnd: return new[] { PitchingPhase.EstimatedRelease, PitchingPhase.End };
                case Metric.ProjectedStride: case Metric.RelativeStride: case Metric.FootPlantKneeAngle:
                    return new[] { PitchingPhase.FootPlant };
                case Metric.MaxAnkleHeight: case Metric.MaxKneeHeight: case Metric.PeakLegLiftKneeAngle:
                    return Array.Empty<PitchingPhase>(); // Independent maxima may survive a missing peak event.
                case Metric.TimeToMaxAnkleHeight: case Metric.TimeToMaxKneeHeight: return new[] { PitchingPhase.Start };
                default: return new[] { PitchingPhase.EstimatedRelease };
            }
        }

        private static LandmarkType[] Required(Metric metric, PitchJoints j)
        {
            switch (metric)
            {
                case Metric.MaxAnkleHeight: case Metric.TimeToMaxAnkleHeight: return new[] { j.FrontAnkle };
                case Metric.MaxKneeHeight: case Metric.TimeToMaxKneeHeight: return new[] { j.FrontKnee };
                case Metric.ProjectedStride: case Metric.RelativeStride: return new[] { j.FrontAnkle, j.RearAnkle };
                case Metric.PeakLegLiftKneeAngle: case Metric.FootPlantKneeAngle: return new[] { j.FrontHip, j.FrontKnee, j.FrontAnkle };
                case Metric.ReleaseShoulderLineAngle: return new[] { LandmarkType.LeftShoulder, LandmarkType.RightShoulder };
                case Metric.ReleasePelvisLineAngle: return new[] { LandmarkType.LeftHip, LandmarkType.RightHip };
                case Metric.ReleasePelvisOffsetX:
                    return new[] { LandmarkType.LeftHip, LandmarkType.RightHip, j.Wrist };
                case Metric.EstimatedReleaseTorsoTilt: case Metric.ReleaseShoulderPelvisSeparation:
                    return new[] { LandmarkType.LeftShoulder, LandmarkType.RightShoulder, LandmarkType.LeftHip, LandmarkType.RightHip };
                case Metric.EstimatedReleaseArmAngle: return new[] { j.Shoulder, j.Wrist };
                case Metric.EstimatedReleaseElbowAngle:
                    return new[] { j.Shoulder, j.Elbow, j.Wrist };
                case Metric.EstimatedReleaseHeight: case Metric.EstimatedReleaseWristOffsetX: case Metric.EstimatedReleaseWristOffsetY:
                case Metric.ReleaseImageX: case Metric.ReleaseImageY: return new[] { j.Wrist };
                default: return new[] { j.FrontAnkle, j.FrontKnee, j.Wrist };
            }
        }
    }
}
