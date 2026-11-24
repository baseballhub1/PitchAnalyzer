using System;
using System.Collections.Generic;
using System.Linq;
using PitchAnalyzer.Core.Interfaces;
using PitchAnalyzer.Core.Models;
using PitchAnalyzer.Core.Utilities;

namespace PitchAnalyzer.Core.Analysis
{
    public sealed class PitchAnalyzer : IPitchAnalyzer
    {
        private readonly AnalysisSettings settings;

        public PitchAnalyzer(AnalysisSettings? settings = null) { this.settings = settings ?? new AnalysisSettings(); }

        public PitchAnalysis Analyze(PoseVideo video, IReadOnlyDictionary<PitchingPhase, int>? manualFrames = null)
        {
            if (video == null) throw new ArgumentNullException(nameof(video));
            var diagnostics = new List<string>();
            var sourceFrames = video.Frames.Where(f => f.FrameNumber >= 0).GroupBy(f => f.FrameNumber)
                .Where(g => g.Count() == 1).Select(g => g.Single()).OrderBy(f => f.FrameNumber).ToArray();
            if (sourceFrames.Length != video.Frames.Count) diagnostics.Add("Duplicate or negative frame numbers omitted.");
            if (sourceFrames.Length == 0) diagnostics.Add("No usable frames.");
            if (!CoordinateNormalizer.Valid(video.Metadata)) diagnostics.Add("Invalid image dimensions or rotation.");

            var times = TimingAnalyzer.Times(sourceFrames, video.Metadata, diagnostics);
            var raw = sourceFrames.Select((f, i) => CoordinateNormalizer.Convert(f, times[i], video.Metadata, settings)).ToArray();
            for (int i = 1; i < raw.Length; i++)
                if (!TimingAnalyzer.Step(raw, i, settings).HasValue)
                    diagnostics.Add($"Motion continuity unavailable at frame {raw[i].Number}.");

            var standing = LegLiftAnalyzer.FindReference(raw, video.Metadata, settings);
            if (standing == null) diagnostics.Add("Standing height and ground reference unavailable.");
            bool handSpecified = video.Metadata.ThrowingHand == ThrowingHand.Left || video.Metadata.ThrowingHand == ThrowingHand.Right;
            if (!handSpecified) diagnostics.Add("Select right or left throwing hand.");
            var joints = new PitchJoints(video.Metadata.ThrowingHand);
            var filtered = LandmarkSmoother.Smooth(raw, settings);
            Frame? detectorReference = standing?.Frame ??
                (video.Metadata.StandingReferenceFrame.HasValue
                    ? Array.Find(raw, f => f.Number == video.Metadata.StandingReferenceFrame.Value) : raw.FirstOrDefault());
            return new PitchAnalysis(video.Source, video.Metadata.CameraSetupId, Measure(raw), Measure(filtered),
                diagnostics.AsReadOnly());

            PitchingMetrics Measure(Frame[] frames)
            {
                if (handSpecified)
                    return AnalyzeFrames(frames, joints, standing, detectorReference, manualFrames);
                var events = Enum.GetValues(typeof(PitchingPhase)).Cast<PitchingPhase>().ToDictionary(
                    p => p, p => new PitchingEvent(p, null, null, null, false, "Throwing hand unavailable."));
                var missing = AnalyzeFrames(Array.Empty<Frame>(), joints, null, null, null);
                return new PitchingMetrics(events, missing.Values.ToDictionary(row => row.Key,
                    row => new MeasurementResult(row.Value.Unit, "Throwing hand unavailable.")));
            }
        }

        private PitchingMetrics AnalyzeFrames(Frame[] frames, PitchJoints joints, StandingReference? standing,
            Frame? detectorReference, IReadOnlyDictionary<PitchingPhase, int>? manualFrames)
        {
            var events = new PitchingEventDetector(frames, joints, settings).Detect(detectorReference, manualFrames);
            var start = events[PitchingPhase.Start];
            var peak = events[PitchingPhase.PeakLegLift];
            var plant = events[PitchingPhase.FootPlant];
            var release = events[PitchingPhase.EstimatedRelease];
            var end = events[PitchingPhase.End];

            Frame? At(PitchingEvent e) => Array.Find(frames, f => f.Number == e.FrameNumber);
            Frame? releaseFrame = At(release);
            var ankle = LegLiftAnalyzer.Maximum(frames, joints.FrontAnkle, standing, start, peak, plant);
            var knee = LegLiftAnalyzer.Maximum(frames, joints.FrontKnee, standing, start, peak, plant);
            var stride = StrideAnalyzer.Measure(At(plant), joints, standing);
            var wristOffset = ReleasePointAnalyzer.WristOffset(releaseFrame, joints, standing);
            return new PitchingMetrics(events, new Dictionary<Metric, MeasurementResult>
            {
                [Metric.TimeToEstimatedRelease] = TimingAnalyzer.Duration(start.TimestampSeconds, release.TimestampSeconds),
                [Metric.TimeToPeakLegLift] = TimingAnalyzer.Duration(start.TimestampSeconds, peak.TimestampSeconds),
                [Metric.PeakLegLiftToFootPlant] = TimingAnalyzer.Duration(peak.TimestampSeconds, plant.TimestampSeconds),
                [Metric.FootPlantToEstimatedRelease] = TimingAnalyzer.Duration(plant.TimestampSeconds, release.TimestampSeconds),
                [Metric.TotalTime] = TimingAnalyzer.Duration(start.TimestampSeconds, end.TimestampSeconds),
                [Metric.MaxAnkleHeight] = ankle.height,
                [Metric.MaxKneeHeight] = knee.height,
                [Metric.TimeToMaxAnkleHeight] = ankle.time,
                [Metric.TimeToMaxKneeHeight] = knee.time,
                [Metric.EstimatedReleaseFrame] = release.FrameNumber.HasValue
                    ? new MeasurementResult(release.FrameNumber.Value, "frame", release.FrameNumber, release.Confidence)
                    : new MeasurementResult("frame", release.FailureReason ?? "Estimated release unavailable."),
                [Metric.EstimatedReleaseTime] = release.TimestampSeconds.HasValue
                    ? new MeasurementResult(release.TimestampSeconds.Value, "s", release.FrameNumber, release.Confidence)
                    : new MeasurementResult("s", release.FailureReason ?? "Estimated release timestamp unavailable."),
                [Metric.EstimatedReleaseHeight] = LegLiftAnalyzer.Height(releaseFrame, joints.Wrist, standing),
                [Metric.EstimatedReleaseWristOffsetX] = wristOffset.x,
                [Metric.EstimatedReleaseWristOffsetY] = wristOffset.y,
                [Metric.EstimatedReleaseElbowAngle] = AngleAnalyzer.Joint(releaseFrame, joints.Shoulder, joints.Elbow, joints.Wrist),
                [Metric.EstimatedReleaseTorsoTilt] = AngleAnalyzer.Torso(releaseFrame),
                [Metric.ProjectedStride] = stride.projected,
                [Metric.RelativeStride] = stride.relative,
                [Metric.PeakLegLiftKneeAngle] = AngleAnalyzer.Joint(At(peak), joints.FrontHip, joints.FrontKnee, joints.FrontAnkle)
            });
        }
    }
}
