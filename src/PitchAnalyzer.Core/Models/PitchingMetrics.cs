using System.Collections.Generic;

namespace PitchAnalyzer.Core.Models
{
    public enum Metric
    {
        TimeToEstimatedRelease, TimeToPeakLegLift, PeakLegLiftToFootPlant,
        FootPlantToEstimatedRelease, TotalTime, MaxAnkleHeight, MaxKneeHeight,
        TimeToMaxAnkleHeight, TimeToMaxKneeHeight, EstimatedReleaseFrame, EstimatedReleaseTime,
        EstimatedReleaseHeight, EstimatedReleaseWristOffsetX, EstimatedReleaseWristOffsetY,
        EstimatedReleaseElbowAngle, EstimatedReleaseTorsoTilt, ProjectedStride,
        RelativeStride, PeakLegLiftKneeAngle,
        EstimatedReleaseArmAngle, FootPlantKneeAngle, ReleaseToEnd, ReleaseImageX, ReleaseImageY,
        ReleasePelvisOffsetX, ReleaseShoulderCenterOffsetX, ReleaseShoulderCenterOffsetY,
        ReleaseShoulderLineAngle, ReleasePelvisLineAngle, ReleaseShoulderPelvisSeparation
    }

    public sealed class PitchingMetrics
    {
        internal PitchingMetrics(Dictionary<PitchingPhase, PitchingEvent> events, Dictionary<Metric, MeasurementResult> values)
        {
            Events = new System.Collections.ObjectModel.ReadOnlyDictionary<PitchingPhase, PitchingEvent>(events);
            Values = new System.Collections.ObjectModel.ReadOnlyDictionary<Metric, MeasurementResult>(values);
        }
        public IReadOnlyDictionary<PitchingPhase, PitchingEvent> Events { get; }
        public IReadOnlyDictionary<Metric, MeasurementResult> Values { get; }
    }

    public sealed class PointCorrection
    {
        internal PointCorrection(int frame, LandmarkType joint, double x, double y, bool interpolated)
        { FrameNumber = frame; Joint = joint; X = x; Y = y; IsInterpolated = interpolated; }

        public int FrameNumber { get; }
        public LandmarkType Joint { get; }
        // Coordinates are normalized to the upright, mirrored comparison image.
        public double X { get; }
        public double Y { get; }
        public bool IsInterpolated { get; }
    }

    public sealed class PitchAnalysis
    {
        internal PitchAnalysis(PoseDataSource source, string? cameraSetupId, PitchingMetrics raw,
            PitchingMetrics filtered, IReadOnlyList<string> diagnostics, IReadOnlyList<(int frame, LandmarkType joint)>? interpolated = null,
            IReadOnlyList<PointCorrection>? corrections = null, string? timingBasis = null)
        {
            Source = source;
            CameraSetupId = cameraSetupId;
            Raw = raw;
            Filtered = filtered;
            Diagnostics = diagnostics;
            Interpolated = interpolated ?? System.Array.Empty<(int, LandmarkType)>();
            Corrections = corrections ?? System.Array.Empty<PointCorrection>();
            TimingBasis = timingBasis;
        }

        public PoseDataSource Source { get; }
        public string? CameraSetupId { get; }
        public PitchingMetrics Raw { get; }
        public PitchingMetrics Filtered { get; }
        public IReadOnlyList<string> Diagnostics { get; }
        public IReadOnlyList<(int frame, LandmarkType joint)> Interpolated { get; }
        public IReadOnlyList<PointCorrection> Corrections { get; }
        public string? TimingBasis { get; }
        public IReadOnlyList<JointQuality> JointQuality { get; internal set; } = System.Array.Empty<JointQuality>();
        public IReadOnlyList<AngleSample> RawAngles { get; internal set; } = System.Array.Empty<AngleSample>();
        public IReadOnlyList<AngleSample> FilteredAngles { get; internal set; } = System.Array.Empty<AngleSample>();
        public IReadOnlyList<MotionSample> RawMotion { get; internal set; } = System.Array.Empty<MotionSample>();
        public IReadOnlyList<MotionSample> FilteredMotion { get; internal set; } = System.Array.Empty<MotionSample>();
        internal IReadOnlyList<Utilities.Frame> RawCoachingFrames { get; set; } = System.Array.Empty<Utilities.Frame>();
        internal IReadOnlyList<Utilities.Frame> FilteredCoachingFrames { get; set; } = System.Array.Empty<Utilities.Frame>();
    }
}
