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
        RelativeStride, PeakLegLiftKneeAngle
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

    public sealed class PitchAnalysis
    {
        internal PitchAnalysis(PoseDataSource source, string? cameraSetupId, PitchingMetrics raw,
            PitchingMetrics filtered, IReadOnlyList<string> diagnostics)
        {
            Source = source;
            CameraSetupId = cameraSetupId;
            Raw = raw;
            Filtered = filtered;
            Diagnostics = diagnostics;
        }

        public PoseDataSource Source { get; }
        public string? CameraSetupId { get; }
        public PitchingMetrics Raw { get; }
        public PitchingMetrics Filtered { get; }
        public IReadOnlyList<string> Diagnostics { get; }
    }
}
