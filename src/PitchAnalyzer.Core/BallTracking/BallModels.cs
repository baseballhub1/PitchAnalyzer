using System.Collections.Generic;

namespace PitchAnalyzer.Core.BallTracking
{
    // Public camelCase fields are the versioned Python/C#/Unity JSON contract.
    public sealed class BallTrackDocument
    {
        public int schemaVersion = 1;
        public string sourceVideoId = "";
        public string coordinateSpace = "original-decoded-pixels";
        public string provenance = "unknown";
        public string detectorMode = "unknown";
        public bool realBaseballValidated;
        public int width, height;
        public double fps;
        public double timestampOriginSeconds;
        public double captureSecondsPerPlaybackSecond = 1;
        public bool captureTimingConfirmed, ballIdentityVerified;
        public bool cameraMotionDetected, irregularTiming;
        public double? cameraMotionCoverage, medianFrameIntervalSeconds;
        public SpeedCalibration? calibration;
        public List<BallFrame> frames = new List<BallFrame>();
    }

    public sealed class BallFrame
    {
        public int frameNumber;
        public double timestampSeconds;
        public string observation = "Missing";
        public double? x, y;
        public double confidence;
        public string? reason;
    }

    public sealed class SpeedCalibration
    {
        // UniformPlaneScale, PlanarHomography, MeasuredFlightDistance.
        public string method = "";
        public string calibrationId = "";
        // Same protocol required for differences; calibration IDs may differ between cameras.
        public string measurementProtocolId = "";
        public string captureClockBasis = "confirmed-capture-time";
        public bool cameraStaticConfirmed, lensDistortionCorrected, motionInCalibrationPlaneConfirmed;
        public bool uniformScaleValidConfirmed;
        public double metersPerPixel, pixelUncertainty = 1;
        public double[] homography = new double[0];
        public int? startFrame, endFrame;
        public double knownFlightDistanceMeters;
        public bool distanceIsReleaseToCatch, endpointsManuallyVerified, measuredFlightPathLengthConfirmed;
    }

    public sealed class BallReleaseOptions
    {
        public bool alignmentConfirmed;
        public bool allowOccludedBracket;
        public double poseTimeOffsetSeconds;
        public int? manualFrame;
        public double nearWristPixels = 20;
        public double separatedWristPixels = 30;
    }

    public sealed class BallReleaseResult
    {
        public string status = "Unavailable"; // BallTrackBasedEstimate, PoseBasedEstimate, Manual, Unavailable
        public int? frame;
        public double? timestampSeconds, bracketStartSeconds, bracketEndSeconds, confidence;
        public string? reason;
    }

    public enum BallMetric
    {
        BallReleaseFrame, BallReleaseTime, CalibratedReleaseX, CalibratedReleaseY,
        AverageSpeedMps, AverageSpeedKmh, AverageSpeedMph, InitialSpeedMps, InitialSpeedKmh, InitialSpeedMph,
        DetectionRate, TrackingSuccessRate, MissingDetectionFrames, SpeedEvidenceScore,
        BallMinusPoseReleaseSeconds, ProjectedPixelSpeed
    }

    public sealed class BallAnalysis
    {
        public BallReleaseResult Release { get; internal set; } = new BallReleaseResult();
        public IReadOnlyDictionary<BallMetric, Models.MeasurementResult> Values { get; internal set; }
            = new Dictionary<BallMetric, Models.MeasurementResult>();
        public IReadOnlyList<string> Diagnostics { get; internal set; } = new string[0];
        public string? ComparisonBasis { get; internal set; }
        public int? SpeedStartFrame { get; internal set; }
        public int? SpeedEndFrame { get; internal set; }
        public double? SpeedUncertaintyMps { get; internal set; }
    }

    public sealed class BallComparisonRow
    {
        internal BallComparisonRow(BallMetric metric, Models.MeasurementResult a, Models.MeasurementResult b,
            bool compatible, string? reason)
        {
            Metric = metric; A = a; B = b;
            Difference = compatible ? new Models.ComparisonRow(Models.Metric.TotalTime, a, b).Difference :
                new Models.MeasurementResult(a.Unit, reason ?? "Calibration or measurement protocol differs.");
        }
        public BallMetric Metric { get; }
        public Models.MeasurementResult A { get; }
        public Models.MeasurementResult B { get; }
        public Models.MeasurementResult Difference { get; }
    }
}
