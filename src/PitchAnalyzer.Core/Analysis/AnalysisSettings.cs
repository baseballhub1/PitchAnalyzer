namespace PitchAnalyzer.Core.Analysis
{
    public sealed class AnalysisSettings
    {
        // Explicitly exercise the real-video heuristics without mislabelling fixture provenance.
        public bool UseProductionEventDetectionForSyntheticData { get; set; }
        public bool RetainCoachingFrames { get; set; }
        public double MinConfidence { get; set; } = .5;
        public double InterpolationSeconds { get; set; } = .09;
        public double MaximumTorsoShiftPerSecond { get; set; } = 3;
        public double MaximumTorsoScaleRatio { get; set; } = 1.55;
        public double MinimumStartMotionSeconds { get; set; } = .045;
        public double MaxTrackingGapSeconds { get; set; } = .15;
        public double SmoothingRadiusSeconds { get; set; } = .035;
        public double StartLift { get; set; } = .025;
        public double MinimumPeakLift { get; set; } = .09;
        public double PlantGroundTolerance { get; set; } = .035;
        public double PlantMinimumSeparation { get; set; } = .09;
        public double PlantMaximumVerticalSpeed { get; set; } = .35;
        public double ReleaseWindowSeconds { get; set; } = .35;
        public double ReleaseMinimumSpeed { get; set; } = .55;
        public double ReleaseMinimumForwardFraction { get; set; } = .45;
        public double ReleaseMinimumElbowAngle { get; set; } = 115;
        public double FollowThroughDrop { get; set; } = .06;
        public double EndMaximumSpeed { get; set; } = .18;
        public double EndStillSeconds { get; set; } = .08;
        public double StandingMinimumHeight { get; set; } = .18;
        public double StandingMinimumKneeAngle { get; set; } = 155;
        public double StandingMaximumTilt { get; set; } = 18;
    }
}
