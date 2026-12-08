using System.Collections.Generic;

namespace PitchAnalyzer.Core.Models
{
    public enum MeasurementStatus { Measured, LowConfidence, Unavailable, NeedsManualCorrection }

    // Evidence score, never a calibrated probability of accuracy.
    public sealed class MeasurementQuality
    {
        internal MeasurementQuality(MeasurementStatus status, double score, double detectionRate,
            double jointConfidence, double continuity, double eventClarity, IReadOnlyList<string> reasons)
        {
            Status = status; Score = score; DetectionRate = detectionRate;
            JointConfidence = jointConfidence; Continuity = continuity; EventClarity = eventClarity; Reasons = reasons;
        }
        public MeasurementStatus Status { get; }
        public double Score { get; }
        public double DetectionRate { get; }
        public double JointConfidence { get; }
        public double Continuity { get; }
        public double EventClarity { get; }
        public IReadOnlyList<string> Reasons { get; }
    }

    public sealed class JointQuality
    {
        internal JointQuality(LandmarkType joint, double detectionRate, double meanConfidence)
        { Joint = joint; DetectionRate = detectionRate; MeanConfidence = meanConfidence; }
        public LandmarkType Joint { get; }
        public double DetectionRate { get; }
        public double MeanConfidence { get; }
    }

    public sealed class AngleSample
    {
        internal AngleSample(int frame, double? time, MeasurementResult elbow, MeasurementResult knee,
            MeasurementResult torso, MeasurementResult shoulder, MeasurementResult pelvis)
        { FrameNumber = frame; TimestampSeconds = time; Elbow = elbow; Knee = knee; Torso = torso; Shoulder = shoulder; Pelvis = pelvis; }
        public int FrameNumber { get; }
        public double? TimestampSeconds { get; }
        public MeasurementResult Elbow { get; }
        public MeasurementResult Knee { get; }
        public MeasurementResult Torso { get; }
        public MeasurementResult Shoulder { get; }
        public MeasurementResult Pelvis { get; }
    }
}
