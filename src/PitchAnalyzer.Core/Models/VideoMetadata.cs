namespace PitchAnalyzer.Core.Models
{
    public enum ThrowingHand { Unspecified, Right, Left }

    public sealed class VideoMetadata
    {
        public double Fps { get; set; }
        public bool ConstantFrameRateConfirmed { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public double? DurationSeconds { get; set; }
        public double CaptureSecondsPerPlaybackSecond { get; set; } = 1;
        public ThrowingHand ThrowingHand { get; set; }
        public int ClockwiseRotationToUprightDegrees { get; set; }
        public bool HorizontallyMirroredAfterRotation { get; set; }
        public string? CameraSetupId { get; set; }
        public int? StandingReferenceFrame { get; set; }
    }
}
