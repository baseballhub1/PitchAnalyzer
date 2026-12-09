using System.Text.Json;
using PitchAnalyzer.Core.BallTracking;
using PitchAnalyzer.Core.Models;
using Xunit;
using Engine = PitchAnalyzer.Core.Analysis.PitchAnalyzer;

namespace PitchAnalyzer.Tests;

public sealed class StageSevenTests
{
    private static BallTrackDocument Track(double speedPixels = 600, double scale = 1, bool vfr = false)
    {
        var d = new BallTrackDocument { width = 1000, height = 300, provenance = "synthetic-coordinates", sourceVideoId = "synthetic",
            captureTimingConfirmed = true, ballIdentityVerified = true, captureSecondsPerPlaybackSecond = scale,
            calibration = new SpeedCalibration { method = "UniformPlaneScale", metersPerPixel = 1.0/15, pixelUncertainty = .1,
                calibrationId = "known-plane", measurementProtocolId = "test-flight-window", cameraStaticConfirmed = true,
                lensDistortionCorrected = true, motionInCalibrationPlaneConfirmed = true, uniformScaleValidConfirmed = true } };
        double time = 0;
        for (int i = 0; i <= 60; i++)
        {
            if (i > 0) time += vfr && i % 2 == 0 ? 1.0/60 : 1.0/120;
            d.frames.Add(new BallFrame { frameNumber = i, timestampSeconds = time/scale, x = 30+speedPixels*time,
                y = 100, observation = "Detected", confidence = .95 });
        }
        return d;
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(.25, false)]
    [InlineData(1, true)]
    public void KnownSpeedUsesPtsAndCaptureScale(double scale, bool vfr)
    {
        var a = new BallAnalyzer().Analyze(Track(scale: scale, vfr: vfr), options: new BallReleaseOptions { manualFrame = 0 });
        Assert.Equal(40, a.Values[BallMetric.AverageSpeedMps].Value!.Value, 9);
        Assert.Equal(144, a.Values[BallMetric.AverageSpeedKmh].Value!.Value, 9);
        Assert.Equal(40/.44704, a.Values[BallMetric.AverageSpeedMph].Value!.Value, 9);
        Assert.Equal(40, a.Values[BallMetric.InitialSpeedMps].Value!.Value, 9);
        Assert.Equal("Manual", a.Release.status);
    }

    [Theory]
    [InlineData("none")]
    [InlineData("identity")]
    [InlineData("timing")]
    [InlineData("plane")]
    [InlineData("lens")]
    [InlineData("camera")]
    [InlineData("protocol")]
    [InlineData("uniform")]
    public void PhysicalSpeedRequiresEveryApplicableCondition(string missing)
    {
        var d = Track();
        switch (missing)
        {
            case "none": d.calibration = null; break;
            case "identity": d.ballIdentityVerified = false; break;
            case "timing": d.captureTimingConfirmed = false; break;
            case "plane": d.calibration!.motionInCalibrationPlaneConfirmed = false; break;
            case "lens": d.calibration!.lensDistortionCorrected = false; break;
            case "camera": d.calibration!.cameraStaticConfirmed = false; break;
            case "protocol": d.calibration!.measurementProtocolId = ""; break;
            case "uniform": d.calibration!.uniformScaleValidConfirmed = false; break;
        }
        var r = new BallAnalyzer().Analyze(d);
        Assert.False(r.Values[BallMetric.AverageSpeedMps].Success);
        Assert.NotNull(r.Values[BallMetric.AverageSpeedMps].FailureReason);
        Assert.True(r.Values[BallMetric.ProjectedPixelSpeed].Success);
    }

    [Fact]
    public void HomographyMapsKnownPlaneAndRejectsSingularity()
    {
        var d = Track();
        d.calibration!.method = "PlanarHomography";
        d.calibration.homography = new[] { 1.0/15,0,2, 0,1.0/15,3, 0,0,1 };
        var r = new BallAnalyzer().Analyze(d, options: new BallReleaseOptions { manualFrame = 0 });
        Assert.Equal(40, r.Values[BallMetric.AverageSpeedMps].Value!.Value, 9);
        Assert.Equal(4, r.Values[BallMetric.CalibratedReleaseX].Value!.Value, 9);
        d.calibration.homography = new double[9];
        Assert.False(new BallAnalyzer().Analyze(d).Values[BallMetric.AverageSpeedMps].Success);
    }

    [Fact]
    public void NoBallAndInterpolatedOnlyDataDoNotYieldSpeedOrRelease()
    {
        var d = Track();
        foreach (var f in d.frames) { f.observation = "Missing"; f.x = f.y = null; f.confidence = 0; }
        var r = new BallAnalyzer().Analyze(d);
        Assert.Equal(0, r.Values[BallMetric.DetectionRate].Value);
        Assert.False(r.Values[BallMetric.AverageSpeedMps].Success);
        Assert.Equal("Unavailable", r.Release.status);
        foreach (var f in d.frames) { f.observation = "Interpolated"; f.x = f.frameNumber+1; f.y = 50; f.confidence = .5; }
        r = new BallAnalyzer().Analyze(d);
        Assert.Equal(100, r.Values[BallMetric.TrackingSuccessRate].Value);
        Assert.Equal(d.frames.Count, r.Values[BallMetric.MissingDetectionFrames].Value);
        Assert.False(r.Values[BallMetric.AverageSpeedMps].Success);
    }

    [Fact]
    public void ExplicitSpeedWindowCannotBridgeAnInterpolatedGap()
    {
        var d = Track();
        d.calibration!.startFrame = 0; d.calibration.endFrame = 60;
        d.frames[20].observation = "Interpolated";
        var r = new BallAnalyzer().Analyze(d);
        Assert.False(r.Values[BallMetric.AverageSpeedMps].Success);
        Assert.Contains("window", r.Values[BallMetric.AverageSpeedMps].FailureReason);
        d.calibration.startFrame = d.calibration.endFrame = null;
        r = new BallAnalyzer().Analyze(d);
        Assert.True(r.Values[BallMetric.AverageSpeedMps].Success);
        Assert.Equal(21, r.SpeedStartFrame);
    }

    [Fact]
    public void DecelerationSeparatesEarlyWindowFromFlightAverage()
    {
        var d = Track();
        foreach (var f in d.frames) f.x = 30+600*f.timestampSeconds-180*f.timestampSeconds*f.timestampSeconds;
        var r = new BallAnalyzer().Analyze(d, options: new BallReleaseOptions { manualFrame = 0 });
        Assert.Equal(34, r.Values[BallMetric.AverageSpeedMps].Value!.Value, 9);
        Assert.True(r.Values[BallMetric.InitialSpeedMps].Value > r.Values[BallMetric.AverageSpeedMps].Value);
    }

    [Fact]
    public void LowSamplingCannotClaimInitialSpeedAndLargePixelErrorLowersQuality()
    {
        var d = Track();
        d.frames = d.frames.Where(f => f.frameNumber % 6 == 0).ToList();
        var r = new BallAnalyzer().Analyze(d, options: new BallReleaseOptions { manualFrame = 0 });
        Assert.False(r.Values[BallMetric.InitialSpeedMps].Success);
        d = Track(); d.calibration!.pixelUncertainty = .8;
        r = new BallAnalyzer().Analyze(d, options: new BallReleaseOptions { manualFrame = 0 });
        Assert.Equal(MeasurementStatus.LowConfidence, r.Values[BallMetric.AverageSpeedMps].Status);
        Assert.False(r.Values[BallMetric.InitialSpeedMps].Success);
        Assert.True(r.SpeedUncertaintyMps > 0);
        d.calibration.pixelUncertainty = 10;
        Assert.False(new BallAnalyzer().Analyze(d).Values[BallMetric.AverageSpeedMps].Success);
    }

    [Fact]
    public void MeasuredFlightDistanceRequiresActualVerifiedPathAndEndpoints()
    {
        var d = Track();
        d.calibration!.method = "MeasuredFlightDistance";
        d.calibration.startFrame = 0; d.calibration.endFrame = 60;
        d.calibration.knownFlightDistanceMeters = 18.44;
        Assert.False(new BallAnalyzer().Analyze(d).Values[BallMetric.AverageSpeedMps].Success);
        d.calibration.distanceIsReleaseToCatch = d.calibration.endpointsManuallyVerified = d.calibration.measuredFlightPathLengthConfirmed = true;
        d.calibration.knownFlightDistanceMeters = 20;
        var r = new BallAnalyzer().Analyze(d, options: new BallReleaseOptions { manualFrame = 0 });
        Assert.Equal(40, r.Values[BallMetric.AverageSpeedMps].Value!.Value, 9);
        Assert.False(r.Values[BallMetric.InitialSpeedMps].Success);
        Assert.Equal(MeasurementStatus.LowConfidence, r.Values[BallMetric.AverageSpeedMps].Status);
    }

    [Fact]
    public void ComparisonDoesNotMixCalibrationMethodsProtocolsOrPositionOrigins()
    {
        var a = Track(); var b = Track();
        var analyzer = new BallAnalyzer();
        b.calibration!.measurementProtocolId = "another-flight-window";
        var rows = BallComparisonAnalyzer.Compare(analyzer.Analyze(a), analyzer.Analyze(b));
        Assert.False(rows.Single(r => r.Metric == BallMetric.AverageSpeedMps).Difference.Success);
        Assert.True(rows.Single(r => r.Metric == BallMetric.DetectionRate).Difference.Success);
        b.calibration.measurementProtocolId = a.calibration!.measurementProtocolId;
        b.calibration.calibrationId = "another-origin";
        var options = new BallReleaseOptions { manualFrame = 0 };
        rows = BallComparisonAnalyzer.Compare(analyzer.Analyze(a, options: options), analyzer.Analyze(b, options: options));
        Assert.True(rows.Single(r => r.Metric == BallMetric.AverageSpeedMps).Difference.Success);
        Assert.False(rows.Single(r => r.Metric == BallMetric.CalibratedReleaseX).Difference.Success);
        Assert.False(rows.Single(r => r.Metric == BallMetric.BallReleaseFrame).Difference.Success);
    }

    private static PoseVideo WristPose(BallTrackDocument d)
    {
        return new PoseVideo { Source = PoseDataSource.Synthetic,
            Metadata = new VideoMetadata { Width = d.width, Height = d.height, ThrowingHand = ThrowingHand.Right },
            Frames = d.frames.Select(f => new PoseFrame { FrameNumber = f.frameNumber, TimestampSeconds = f.timestampSeconds,
                ImageLandmarks = new List<PoseLandmark> { new() { Type = LandmarkType.RightWrist,
                    X = (f.frameNumber < 4 ? f.x!.Value : 45)/d.width, Y = f.y!.Value/d.height, Visibility = .95, Presence = .95 } } }).ToList() };
    }

    [Theory]
    [InlineData(ThrowingHand.Right)]
    [InlineData(ThrowingHand.Left)]
    public void WristSeparationProducesAnIntervalNotExactInstant(ThrowingHand hand)
    {
        var d = Track(); var pose = WristPose(d);
        pose.Metadata.ThrowingHand = hand;
        foreach (var f in pose.Frames) f.ImageLandmarks[0].Type = hand == ThrowingHand.Right ? LandmarkType.RightWrist : LandmarkType.LeftWrist;
        var r = new BallAnalyzer().Analyze(d, pose, options: new BallReleaseOptions { alignmentConfirmed = true, nearWristPixels = 5, separatedWristPixels = 8 });
        Assert.Equal("BallTrackBasedEstimate", r.Release.status);
        Assert.Equal(5, r.Release.frame);
        Assert.True(r.Release.bracketStartSeconds < r.Release.bracketEndSeconds);
        Assert.Contains("between frames", r.Release.reason);
    }

    [Fact]
    public void MisalignedOrInterpolatedWristBallDataCannotClaimBallRelease()
    {
        var d = Track(); var pose = WristPose(d);
        var analyzer = new BallAnalyzer();
        Assert.Equal("Unavailable", analyzer.Analyze(d, pose).Release.status);
        foreach (var f in pose.Frames) f.TimestampSeconds += .1;
        Assert.Equal("Unavailable", analyzer.Analyze(d, pose, options: new BallReleaseOptions { alignmentConfirmed = true }).Release.status);
        pose = WristPose(d);
        foreach (var f in d.frames) f.observation = "Interpolated";
        Assert.Equal("Unavailable", analyzer.Analyze(d, pose, options: new BallReleaseOptions { alignmentConfirmed = true }).Release.status);
    }

    [Fact]
    public async Task PostureFallbackAndManualOverrideHaveDistinctStatuses()
    {
        var pose = await new PitchAnalyzer.Sample.JsonPoseProvider().LoadAsync(Path.Combine(AppContext.BaseDirectory, "video_a_landmarks.json"));
        var posture = new Engine().Analyze(pose);
        var d = Track(); d.ballIdentityVerified = false;
        var analyzer = new BallAnalyzer();
        var fallback = analyzer.Analyze(d, pose, posture);
        Assert.Equal("PoseBasedEstimate", fallback.Release.status);
        Assert.False(fallback.Values[BallMetric.BallReleaseTime].Success);
        Assert.Equal("Manual", analyzer.Analyze(d, options: new BallReleaseOptions { manualFrame = 7 }).Release.status);
        Assert.Equal("Unavailable", analyzer.Analyze(d, options: new BallReleaseOptions { manualFrame = 999 }).Release.status);
    }

    [Fact]
    public void PythonVideoOutputContractLoadsAndExportsNullsAndEvidence()
    {
        var d = BallTrackJson.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ball_tracking_contract.json")));
        Assert.Equal("synthetic-video", d.provenance);
        Assert.False(d.realBaseballValidated);
        var r = new BallAnalyzer().Analyze(d);
        Assert.Equal(40, r.Values[BallMetric.AverageSpeedMps].Value!.Value, 8);
        using var json = JsonDocument.Parse(BallReportExporter.Json(r, r));
        Assert.Equal(16, json.RootElement.GetProperty("rows").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("releaseA").GetProperty("frame").ValueKind);
        Assert.Contains("AverageSpeedKmh", BallReportExporter.Csv(r, r));
    }

    [Fact]
    public void BadJsonSchemaDuplicatesNullCoordinatesAndReversePtsAreRejected()
    {
        Assert.Throws<InvalidDataException>(() => BallTrackJson.Read("{}"));
        var d = Track(); d.frames[1].timestampSeconds = 0;
        Assert.Throws<InvalidDataException>(() => BallTrackJson.Validate(d));
        d = Track(); d.frames[1].frameNumber = 0;
        Assert.Throws<InvalidDataException>(() => BallTrackJson.Validate(d));
        d = Track(); d.frames[1].x = null;
        Assert.Throws<InvalidDataException>(() => BallTrackJson.Validate(d));
        d = Track(); d.frames[1].observation = "Missing";
        Assert.Throws<InvalidDataException>(() => BallTrackJson.Validate(d));
        d = Track(); d.frames[1].x = double.NaN;
        Assert.Throws<InvalidDataException>(() => BallTrackJson.Validate(d));
    }

    [Fact]
    public void DifferentAutomaticObservationWindowsDoNotProduceSpeedDifference()
    {
        var a = Track(); var b = Track();
        b.frames.RemoveRange(40, 21);
        var analyzer = new BallAnalyzer();
        var rows = BallComparisonAnalyzer.Compare(analyzer.Analyze(a), analyzer.Analyze(b));
        Assert.True(rows.Single(r => r.Metric == BallMetric.AverageSpeedMps).A.Success);
        Assert.True(rows.Single(r => r.Metric == BallMetric.AverageSpeedMps).B.Success);
        Assert.False(rows.Single(r => r.Metric == BallMetric.AverageSpeedMps).Difference.Success);
    }

    [Fact]
    public void FailedAverageWindowDoesNotBlockCalibratedPositionAndEarlySpeed()
    {
        var d = Track();
        d.calibration!.startFrame = 20; d.calibration.endFrame = 30;
        d.frames[25].observation = "Interpolated";
        var r = new BallAnalyzer().Analyze(d, options: new BallReleaseOptions { manualFrame = 0 });
        Assert.False(r.Values[BallMetric.AverageSpeedMps].Success);
        Assert.True(r.Values[BallMetric.CalibratedReleaseX].Success);
        Assert.True(r.Values[BallMetric.InitialSpeedMps].Success);
    }

    [Fact]
    public void GradualWristSeparationUsesLastNearObservationAsBracket()
    {
        var d = Track(); var pose = WristPose(d);
        var r = new BallAnalyzer().Analyze(d, pose, options: new BallReleaseOptions { alignmentConfirmed = true });
        Assert.Equal("BallTrackBasedEstimate", r.Release.status);
        Assert.Equal(9, r.Release.frame);
        Assert.True(r.Release.bracketEndSeconds-r.Release.bracketStartSeconds > 1.0/120);
    }
}
