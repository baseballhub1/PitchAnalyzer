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

            var metadata = video.Metadata;
            bool mediaPipe = UsesProductionDetection(video);
            if (mediaPipe) PoseContinuity.Check(raw, metadata, settings, diagnostics);
            manualFrames ??= new Dictionary<PitchingPhase, int>();
            int? requestedReference = manualFrames.TryGetValue(PitchingPhase.StandingReference, out int referenceFrame)
                ? referenceFrame : metadata.StandingReferenceFrame;
            var standing = LegLiftAnalyzer.FindReference(raw, metadata, settings, requestedReference, mediaPipe);
            if (standing == null) diagnostics.Add("Standing height and ground reference unavailable.");
            bool handSpecified = video.Metadata.ThrowingHand == ThrowingHand.Left || video.Metadata.ThrowingHand == ThrowingHand.Right;
            if (!handSpecified) diagnostics.Add("Select right or left throwing hand.");
            var joints = new PitchJoints(video.Metadata.ThrowingHand);
            var filterInput = raw;
            if (sourceFrames.Any(f => f.CameraOffsetX != 0 || f.CameraOffsetY != 0) &&
                sourceFrames.All(f => Math.Abs(f.CameraOffsetX) < metadata.Width && Math.Abs(f.CameraOffsetY) < metadata.Height))
            {
                filterInput = sourceFrames.Select((f, i) => CoordinateNormalizer.Convert(f, times[i], metadata, settings, stabilize: true)).ToArray();
                if (mediaPipe) PoseContinuity.Check(filterInput, metadata, settings, new List<string>());
                diagnostics.Add("Filtered coordinates compensate estimated camera translation. Camera rotation and parallax remain unresolved.");
            }
            var filtered = LandmarkSmoother.Smooth(filterInput, settings);
            if (mediaPipe) LandmarkSmoother.FillShortGaps(filterInput, filtered, settings);
            var filteredStanding = filterInput == raw ? standing : LegLiftAnalyzer.FindReference(filterInput, metadata, settings, requestedReference, mediaPipe);
            Frame? detectorReference = standing?.Frame ??
                (requestedReference.HasValue
                    ? Array.Find(raw, f => f.Number == requestedReference) : raw.FirstOrDefault(f => !f.Rejected && f.Points.Count > 0));
            double aspect = CoordinateNormalizer.Valid(metadata) ? metadata.ClockwiseRotationToUprightDegrees % 180 == 0
                ? (double)metadata.Width / metadata.Height : (double)metadata.Height / metadata.Width : 1;
            var corrections = filtered.Where(f => f.Interpolated.Count > 0 || f.Manual.Count > 0)
                .SelectMany(f => f.Interpolated.Concat(f.Manual)
                    .Select(joint => new PointCorrection(f.Number, joint,
                        f.Points[joint].X / aspect, f.Points[joint].Y, f.Interpolated.Contains(joint))))
                .ToArray();
            var analysis = new PitchAnalysis(video.Source, video.Metadata.CameraSetupId, Measure(raw), Measure(filtered),
                diagnostics.AsReadOnly(), filtered.SelectMany(f => f.Interpolated.Select(joint => (f.Number, joint))).ToArray(),
                corrections, TimingBasis(video));
            analysis.JointQuality = Array.AsReadOnly(QualityAnalyzer.Joints(raw));
            if (settings.RetainCoachingFrames)
            {
                analysis.RawCoachingFrames = raw;
                analysis.FilteredCoachingFrames = filtered;
            }
            if (handSpecified)
            {
                analysis.RawAngles = Array.AsReadOnly(QualityAnalyzer.Angles(raw, joints));
                analysis.FilteredAngles = Array.AsReadOnly(QualityAnalyzer.Angles(filtered, joints));
                analysis.RawMotion = Array.AsReadOnly(QualityAnalyzer.Motion(raw, joints, standing, aspect));
                analysis.FilteredMotion = Array.AsReadOnly(QualityAnalyzer.Motion(filtered, joints, standing, aspect));
            }
            QualityAnalyzer.Apply(analysis.Raw, raw, joints, metadata, settings);
            QualityAnalyzer.Apply(analysis.Filtered, filtered, joints, metadata, settings);
            return analysis;

            PitchingMetrics Measure(Frame[] frames)
            {
                if (handSpecified)
                    return AnalyzeFrames(frames, joints, frames == filtered ? filteredStanding : standing,
                        frames == filtered && filterInput != raw ? filteredStanding?.Frame ?? Array.Find(filterInput, f => f.Number == detectorReference?.Number) : detectorReference,
                        manualFrames, video);
                var events = Enum.GetValues(typeof(PitchingPhase)).Cast<PitchingPhase>().ToDictionary(
                    p => p, p => new PitchingEvent(p, null, null, null, false, "Throwing hand unavailable."));
                var missing = AnalyzeFrames(Array.Empty<Frame>(), joints, null, null, manualFrames, video);
                return new PitchingMetrics(events, missing.Values.ToDictionary(row => row.Key,
                    row => new MeasurementResult(row.Value.Unit, "Throwing hand unavailable.")));
            }
        }

        private bool UsesProductionDetection(PoseVideo video) => video.Source == PoseDataSource.MediaPipe ||
            video.Source == PoseDataSource.Synthetic && settings.UseProductionEventDetectionForSyntheticData;

        private static string? TimingBasis(PoseVideo video) => video.Source != PoseDataSource.MediaPipe ? null :
            video.Metadata.CaptureSpeedKnown || video.Metadata.CaptureSecondsPerPlaybackSecond != 1
                ? "capture time" : "playback time";

        private PitchingMetrics AnalyzeFrames(Frame[] frames, PitchJoints joints, StandingReference? standing,
            Frame? detectorReference, IReadOnlyDictionary<PitchingPhase, int> manualFrames, PoseVideo video)
        {
            bool mediaPipe = UsesProductionDetection(video);
            var metadata = video.Metadata;
            var events = new PitchingEventDetector(frames, joints, settings).Detect(detectorReference, manualFrames, mediaPipe);
            var start = events[PitchingPhase.Start];
            var peak = events[PitchingPhase.PeakLegLift];
            var plant = events[PitchingPhase.FootPlant];
            var release = events[PitchingPhase.EstimatedRelease];
            var end = events[PitchingPhase.End];

            Frame? At(PitchingEvent e) => Array.Find(frames, f => f.Number == e.FrameNumber);
            Frame? releaseFrame = At(release);
            int? Manual(PitchingPhase phase) => manualFrames.TryGetValue(phase, out int id) ? id : (int?)null;
            var ankle = LegLiftAnalyzer.Maximum(frames, joints.FrontAnkle, standing, start, peak, plant,
                Manual(PitchingPhase.PeakAnkle), release, mediaPipe);
            var knee = LegLiftAnalyzer.Maximum(frames, joints.FrontKnee, standing, start, peak, plant,
                Manual(PitchingPhase.PeakLegLift), release, mediaPipe);
            if (mediaPipe)
            {
                Record(PitchingPhase.PeakAnkle, ankle.height.FrameNumber, Manual(PitchingPhase.PeakAnkle).HasValue);
                Record(PitchingPhase.StandingReference, standing?.Frame.Number, Manual(PitchingPhase.StandingReference).HasValue);
                Record(PitchingPhase.Ready, start.Success && detectorReference?.Number < start.FrameNumber ? detectorReference.Number : (int?)null, false);
            }

            void Record(PitchingPhase phase, int? number, bool manual)
            {
                var frame = Array.Find(frames, f => f.Number == number);
                events[phase] = new PitchingEvent(phase, frame?.Number, frame?.Time, null, manual,
                    frame == null ? "A qualifying reference frame was unavailable." : null);
            }

            string? timingBasis = TimingBasis(video);
            MeasurementResult Time(PitchingEvent from, PitchingEvent to) =>
                TimingAnalyzer.Duration(from.TimestampSeconds, to.TimestampSeconds, to.FrameNumber,
                    from.Confidence.HasValue && to.Confidence.HasValue ? Math.Min(from.Confidence.Value, to.Confidence.Value) : (double?)null)
                    .At(to.TimestampSeconds, from.IsManual || to.IsManual, timingBasis);
            MeasurementResult Release(MeasurementResult value) => value.At(release.TimestampSeconds, release.IsManual);
            MeasurementResult ImageCoordinate(bool horizontal)
            {
                if (releaseFrame == null || !releaseFrame.Points.TryGetValue(joints.Wrist, out var normalized))
                    return new MeasurementResult("norm", "Observed release wrist unavailable.");
                var id = (releaseFrame.Number, joints.Wrist);
                if (metadata.JointCorrections.TryGetValue(id, out var position))
                    return new MeasurementResult(horizontal ? position.x : position.y, "norm", id.Item1, null, releaseFrame.Time, manual: true);
                var original = video.Frames.FirstOrDefault(f => f.FrameNumber == id.Item1)?.ImageLandmarks
                    .Where(p => p.Type == joints.Wrist && ConfidenceValidator.Usable(p, settings.MinConfidence))
                    .OrderByDescending(ConfidenceValidator.Score).FirstOrDefault();
                return original == null ? new MeasurementResult("norm", "Observed release wrist unavailable.") :
                    new MeasurementResult(horizontal ? original.X : original.Y, "norm", id.Item1, normalized.Confidence, releaseFrame.Time, manual: release.IsManual);
            }
            MeasurementResult CenterOffset(bool pelvis, bool horizontal)
            {
                if (releaseFrame == null || standing == null || !releaseFrame.Points.TryGetValue(joints.Wrist, out var wrist) ||
                    !PoseContinuity.Pair(releaseFrame, pelvis ? LandmarkType.LeftHip : LandmarkType.LeftShoulder,
                        pelvis ? LandmarkType.RightHip : LandmarkType.RightShoulder, out var center))
                    return new MeasurementResult("%", "Body center or reference unavailable.");
                var offset = wrist - center;
                double value = horizontal ? offset.X : -offset.Y;
                if (horizontal)
                {
                    var stance = At(plant) ?? releaseFrame;
                    if (!stance.Points.TryGetValue(joints.FrontAnkle, out var front) ||
                        !stance.Points.TryGetValue(joints.RearAnkle, out var rear) ||
                        Math.Abs(front.X - rear.X) < settings.PlantMinimumSeparation)
                        return new MeasurementResult("%", "Pitch direction unavailable.");
                    value *= Math.Sign(front.X - rear.X);
                }
                return new MeasurementResult(value / standing.Height * 100, "%", releaseFrame.Number,
                    Math.Min(offset.Confidence, standing.Confidence), releaseFrame.Time, standing.Basis,
                    release.IsManual || releaseFrame.Manual.Count > 0);
            }
            var stride = StrideAnalyzer.Measure(At(plant), joints, standing);
            var wristOffset = ReleasePointAnalyzer.WristOffset(releaseFrame, joints, standing);
            return new PitchingMetrics(events, new Dictionary<Metric, MeasurementResult>
            {
                [Metric.TimeToEstimatedRelease] = Time(start, release),
                [Metric.TimeToPeakLegLift] = Time(start, peak),
                [Metric.PeakLegLiftToFootPlant] = Time(peak, plant),
                [Metric.FootPlantToEstimatedRelease] = Time(plant, release),
                [Metric.TotalTime] = Time(start, end),
                [Metric.MaxAnkleHeight] = ankle.height,
                [Metric.MaxKneeHeight] = knee.height,
                [Metric.TimeToMaxAnkleHeight] = ankle.time.At(ankle.time.TimestampSeconds, start.IsManual, timingBasis),
                [Metric.TimeToMaxKneeHeight] = knee.time.At(knee.time.TimestampSeconds, start.IsManual, timingBasis),
                [Metric.EstimatedReleaseFrame] = release.FrameNumber.HasValue
                    ? new MeasurementResult(release.FrameNumber.Value, "frame", release.FrameNumber, release.Confidence, release.TimestampSeconds, manual: release.IsManual)
                    : new MeasurementResult("frame", release.FailureReason ?? "Estimated release unavailable."),
                [Metric.EstimatedReleaseTime] = release.TimestampSeconds.HasValue
                    ? new MeasurementResult(release.TimestampSeconds.Value, "s", release.FrameNumber, release.Confidence, release.TimestampSeconds, manual: release.IsManual)
                    : new MeasurementResult("s", release.FailureReason ?? "Estimated release timestamp unavailable."),
                [Metric.EstimatedReleaseHeight] = Release(LegLiftAnalyzer.Height(releaseFrame, joints.Wrist, standing)),
                [Metric.EstimatedReleaseWristOffsetX] = Release(wristOffset.x),
                [Metric.EstimatedReleaseWristOffsetY] = Release(wristOffset.y),
                [Metric.EstimatedReleaseElbowAngle] = Release(AngleAnalyzer.Joint(releaseFrame, joints.Shoulder, joints.Elbow, joints.Wrist)),
                [Metric.EstimatedReleaseTorsoTilt] = Release(AngleAnalyzer.Torso(releaseFrame)),
                [Metric.ProjectedStride] = stride.projected.At(plant.TimestampSeconds, plant.IsManual),
                [Metric.RelativeStride] = stride.relative.At(plant.TimestampSeconds, plant.IsManual),
                [Metric.PeakLegLiftKneeAngle] = AngleAnalyzer.Joint(At(peak), joints.FrontHip, joints.FrontKnee, joints.FrontAnkle)
                    .At(peak.TimestampSeconds, peak.IsManual),
                [Metric.FootPlantKneeAngle] = AngleAnalyzer.Joint(At(plant), joints.FrontHip, joints.FrontKnee, joints.FrontAnkle)
                    .At(plant.TimestampSeconds, plant.IsManual),
                [Metric.EstimatedReleaseArmAngle] = Release(AngleAnalyzer.Arm(releaseFrame, joints)),
                [Metric.ReleaseToEnd] = Time(release, end),
                [Metric.ReleaseImageX] = ImageCoordinate(true),
                [Metric.ReleaseImageY] = ImageCoordinate(false),
                [Metric.ReleasePelvisOffsetX] = CenterOffset(true, true),
                [Metric.ReleaseShoulderCenterOffsetX] = CenterOffset(false, true),
                [Metric.ReleaseShoulderCenterOffsetY] = CenterOffset(false, false),
                [Metric.ReleaseShoulderLineAngle] = Release(AngleAnalyzer.BodyLine(releaseFrame, LandmarkType.LeftShoulder, LandmarkType.RightShoulder)),
                [Metric.ReleasePelvisLineAngle] = Release(AngleAnalyzer.BodyLine(releaseFrame, LandmarkType.LeftHip, LandmarkType.RightHip)),
                [Metric.ReleaseShoulderPelvisSeparation] = Release(AngleAnalyzer.Separation(releaseFrame))
            });
        }
    }
}
