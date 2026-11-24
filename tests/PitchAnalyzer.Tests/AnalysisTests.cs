using PitchAnalyzer.Core.Analysis;
using PitchAnalyzer.Core.Comparison;
using PitchAnalyzer.Core.Models;
using PitchAnalyzer.Core.Utilities;
using PitchAnalyzer.Sample;
using Xunit;
using Engine = PitchAnalyzer.Core.Analysis.PitchAnalyzer;

namespace PitchAnalyzer.Tests;

public sealed class AnalysisTests
{
    private static Task<PoseVideo> Load(string sample = "a") => new JsonPoseProvider().LoadAsync(
        Path.Combine(AppContext.BaseDirectory, $"video_{sample}_landmarks.json"));

    [Theory]
    [InlineData("a", ThrowingHand.Right, 22)]
    [InlineData("b", ThrowingHand.Left, 23)]
    public async Task DetectsAllSixPhases(string sample, ThrowingHand hand, int end)
    {
        var video = await Load(sample);
        var analysis = new Engine().Analyze(video);
        Assert.Equal(PoseDataSource.Synthetic, analysis.Source);
        Assert.Equal(hand, video.Metadata.ThrowingHand);
        Assert.Equal(new int?[] { 3, 6, 12, 16, 17, end },
            Enum.GetValues<PitchingPhase>().Where(p => p <= PitchingPhase.End).Select(p => analysis.Raw.Events[p].FrameNumber).ToArray());
        Assert.All(analysis.Raw.Events.Values, e => Assert.True(e.Success, e.FailureReason));
        Assert.True(analysis.Raw.Events[PitchingPhase.EstimatedRelease].IsEstimate);
    }

    [Theory]
    [InlineData("a", 52.941176, 64.705882, .65, .15, 64.411765)]
    [InlineData("b", 60.294118, 69.852941, .433333, .10, 74.705882)]
    public async Task CalculatesHeightsTimingAndStride(string sample, double ankle, double knee,
        double time, double peakTime, double stride)
    {
        var metrics = new Engine().Analyze(await Load(sample)).Raw.Values;
        Assert.Equal(ankle, metrics[Metric.MaxAnkleHeight].Value!.Value, 4);
        Assert.Equal(knee, metrics[Metric.MaxKneeHeight].Value!.Value, 4);
        Assert.Equal(6, metrics[Metric.MaxAnkleHeight].FrameNumber);
        Assert.Equal(6, metrics[Metric.MaxKneeHeight].FrameNumber);
        Assert.Equal(time, metrics[Metric.TimeToEstimatedRelease].Value!.Value, 5);
        Assert.Equal(peakTime, metrics[Metric.TimeToPeakLegLift].Value!.Value, 5);
        Assert.Equal(peakTime, metrics[Metric.TimeToMaxAnkleHeight].Value!.Value, 5);
        Assert.Equal(peakTime, metrics[Metric.TimeToMaxKneeHeight].Value!.Value, 5);
        Assert.Equal(stride, metrics[Metric.RelativeStride].Value!.Value, 4);
        Assert.Equal(stride * .68 / 100, metrics[Metric.ProjectedStride].Value!.Value, 5);
        Assert.True(metrics[Metric.PeakLegLiftKneeAngle].Success);
    }

    [Fact]
    public void AngleHandlesOrthogonalOppositeAndInvalidVectors()
    {
        Assert.Equal(90, GeometryUtils.AngleDegrees(1, 0, 0, 1)!.Value, 8);
        Assert.Equal(180, GeometryUtils.AngleDegrees(-1, 0, 1, 0)!.Value, 8);
        Assert.Null(GeometryUtils.AngleDegrees(0, 0, 0, 1));
        Assert.Null(GeometryUtils.AngleDegrees(double.NaN, 0, 0, 1));
    }

    [Fact]
    public async Task CalculatesSignedDifferencesAndWarnsAboutCamera()
    {
        var analyzer = new Engine();
        var b = await Load("b");
        b.Metadata.CameraSetupId = "different-view";
        var result = new VideoComparisonAnalyzer().Compare(analyzer.Analyze(await Load()), analyzer.Analyze(b));
        Assert.Equal(9, result.Rows.Count);
        Assert.NotNull(result.CameraWarning);
        var ankle = result.Rows.Single(r => r.Metric == Metric.MaxAnkleHeight);
        Assert.Equal("%p", ankle.Difference.Unit);
        Assert.Equal(7.352941, ankle.Difference.Value!.Value, 5);
        Assert.Equal(-.216667, result.Rows.Single(r => r.Metric == Metric.TimeToEstimatedRelease)
            .Difference.Value!.Value, 5);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("low")]
    [InlineData("invalid")]
    public async Task RejectsUnusableWristsWithoutInventingRelease(string defect)
    {
        var video = await Load();
        var analyzer = new Engine();
        var intact = analyzer.Analyze(video);
        foreach (var frame in video.Frames)
        {
            var wrist = frame.ImageLandmarks.Single(p => p.Type == LandmarkType.RightWrist);
            if (defect == "missing") frame.ImageLandmarks.Remove(wrist);
            else if (defect == "low") wrist.Presence = .1;
            else wrist.X = double.PositiveInfinity;
            frame.WorldLandmarks.Add(new PoseLandmark { Type = LandmarkType.RightWrist, Visibility = 1 });
        }
        var damaged = analyzer.Analyze(video);
        Assert.True(damaged.Raw.Events[PitchingPhase.FootPlant].Success);
        Assert.False(damaged.Raw.Events[PitchingPhase.EstimatedRelease].Success);
        Assert.NotNull(damaged.Raw.Events[PitchingPhase.EstimatedRelease].FailureReason);
        var row = new VideoComparisonAnalyzer().Compare(intact, damaged).Rows.Single(r => r.Metric == Metric.EstimatedReleaseHeight);
        Assert.Null(row.B.Value);
        Assert.Null(row.Difference.Value);
    }

    [Fact]
    public async Task MissingStandingReferenceLeavesOnlyIndependentMeasurements()
    {
        var video = await Load();
        video.Frames[0].ImageLandmarks.RemoveAll(p => p.Type == LandmarkType.Nose);
        var metrics = new Engine().Analyze(video).Raw.Values;
        Assert.Null(metrics[Metric.MaxAnkleHeight].Value);
        Assert.Null(metrics[Metric.EstimatedReleaseHeight].Value);
        Assert.Null(metrics[Metric.RelativeStride].Value);
        Assert.True(metrics[Metric.ProjectedStride].Success);
        Assert.True(metrics[Metric.EstimatedReleaseElbowAngle].Success);
    }

    [Fact]
    public async Task UsesTimestampsAndCaptureCorrectionEvenIfFpsDiffers()
    {
        var video = await Load();
        video.Metadata.Fps = 120;
        video.Metadata.ConstantFrameRateConfirmed = false;
        video.Metadata.CaptureSecondsPerPlaybackSecond = .5;
        video.Frames[16].TimestampSeconds = .81;
        var metrics = new Engine().Analyze(video, new Dictionary<PitchingPhase, int>
        {
            [PitchingPhase.Start] = 3, [PitchingPhase.EstimatedRelease] = 16
        }).Raw.Values;
        Assert.Equal(.33, metrics[Metric.TimeToEstimatedRelease].Value!.Value, 6);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FpsFallbackRequiresConfirmedConstantRate(bool confirmed)
    {
        var video = await Load();
        video.Metadata.ConstantFrameRateConfirmed = confirmed;
        foreach (var frame in video.Frames) frame.TimestampSeconds = null;
        var metrics = new Engine().Analyze(video, new Dictionary<PitchingPhase, int>
        {
            [PitchingPhase.Start] = 3, [PitchingPhase.EstimatedRelease] = 16
        }).Raw.Values;
        if (confirmed) Assert.Equal(.65, metrics[Metric.TimeToEstimatedRelease].Value!.Value, 8);
        else Assert.Null(metrics[Metric.TimeToEstimatedRelease].Value);
    }

    [Fact]
    public async Task SkipsMissingFramesAndRejectsBackwardsTimestamps()
    {
        var video = await Load();
        video.Frames.RemoveAt(4);
        video.Frames.Single(f => f.FrameNumber == 16).TimestampSeconds = .1;
        var result = new Engine().Analyze(video, new Dictionary<PitchingPhase, int> { [PitchingPhase.EstimatedRelease] = 16 });
        Assert.Contains("Motion continuity unavailable at frame 5.", result.Diagnostics);
        Assert.Contains("Timing unavailable for frame 16.", result.Diagnostics);
        Assert.Equal(16, result.Raw.Events[PitchingPhase.EstimatedRelease].FrameNumber);
        Assert.Null(result.Raw.Values[Metric.TimeToEstimatedRelease].Value);
    }

    [Fact]
    public async Task RejectsManualFramesOutOfPhaseOrder()
    {
        var result = new Engine().Analyze(await Load(), new Dictionary<PitchingPhase, int>
        {
            [PitchingPhase.Start] = 8, [PitchingPhase.PeakLegLift] = 6
        });
        Assert.True(result.Raw.Events[PitchingPhase.Start].IsManual);
        Assert.False(result.Raw.Events[PitchingPhase.PeakLegLift].Success);
        Assert.Contains("order", result.Raw.Events[PitchingPhase.PeakLegLift].FailureReason!);
    }

    [Fact]
    public async Task RotationAndMirroringGiveEquivalentMeasurements()
    {
        var video = await Load();
        var analyzer = new Engine();
        var original = analyzer.Analyze(video);
        (video.Metadata.Width, video.Metadata.Height) = (video.Metadata.Height, video.Metadata.Width);
        video.Metadata.ClockwiseRotationToUprightDegrees = 90;
        video.Metadata.HorizontallyMirroredAfterRotation = true;
        foreach (var p in video.Frames.SelectMany(f => f.ImageLandmarks))
            (p.X, p.Y) = (p.Y, p.X);
        var transformed = analyzer.Analyze(video);
        Assert.Equal(original.Raw.Values[Metric.RelativeStride].Value!.Value,
            transformed.Raw.Values[Metric.RelativeStride].Value!.Value, 8);
        Assert.Equal(original.Raw.Events[PitchingPhase.EstimatedRelease].FrameNumber,
            transformed.Raw.Events[PitchingPhase.EstimatedRelease].FrameNumber);
    }

    [Fact]
    public async Task FilteredResultsExposePeakAttenuationWithoutOverwritingRaw()
    {
        var video = await Load("b");
        var analysis = new Engine(new AnalysisSettings { SmoothingRadiusSeconds = .09 }).Analyze(video);
        Assert.True(analysis.Filtered.Events[PitchingPhase.EstimatedRelease].Success);
        Assert.True(analysis.Filtered.Values[Metric.MaxAnkleHeight].Value <
            analysis.Raw.Values[Metric.MaxAnkleHeight].Value);
        Assert.Equal(60.294118, analysis.Raw.Values[Metric.MaxAnkleHeight].Value!.Value, 4);
    }
}
