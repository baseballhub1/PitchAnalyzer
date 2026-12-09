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
        public string? CameraView { get; set; }
        public string? HandEvidence { get; set; }
        public int? StandingReferenceFrame { get; set; }
        public double? ReferenceTopY { get; set; }
        public double? ReferenceGroundY { get; set; }
        public bool CameraMotionOrTilt { get; set; }
        public bool CaptureSpeedKnown { get; set; }
        public (double left, double top, double right, double bottom)? PitcherRegion { get; set; }
        public System.Collections.Generic.Dictionary<(int frame, LandmarkType joint), (double x, double y)> JointCorrections { get; }
            = new System.Collections.Generic.Dictionary<(int, LandmarkType), (double, double)>();
    }
}
