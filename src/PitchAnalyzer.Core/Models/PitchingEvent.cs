namespace PitchAnalyzer.Core.Models
{
    public enum PitchingPhase { Start, PeakLegLift, FootPlant, EstimatedRelease, FollowThrough, End, PeakAnkle, StandingReference, Ready }

    public sealed class PitchingEvent
    {
        internal PitchingEvent(PitchingPhase phase, int? frameNumber, double? time,
            double? confidence, bool manual, string? failureReason)
        {
            Phase = phase;
            FrameNumber = frameNumber;
            TimestampSeconds = time;
            Confidence = confidence;
            IsManual = manual;
            FailureReason = failureReason;
        }

        public PitchingPhase Phase { get; }
        public int? FrameNumber { get; }
        public double? TimestampSeconds { get; }
        public double? Confidence { get; }
        public bool IsManual { get; }
        public bool IsEstimate => Phase == PitchingPhase.EstimatedRelease;
        public bool Success => FrameNumber.HasValue;
        public string? FailureReason { get; }
    }
}
