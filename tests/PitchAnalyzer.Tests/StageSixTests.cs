using System.Text.Json;
using PitchAnalyzer.Core.Analysis;
using PitchAnalyzer.Core.Models;
using PitchAnalyzer.Core.Presentation;
using PitchAnalyzer.Sample;
using Xunit;
using Engine = PitchAnalyzer.Core.Analysis.PitchAnalyzer;

namespace PitchAnalyzer.Tests;

public sealed class StageSixTests
{
    private static Engine Production() => new(new AnalysisSettings { UseProductionEventDetectionForSyntheticData = true });

    [Theory]
    [InlineData("right")]
    [InlineData("left")]
    public async Task NormalPitchPreservesProvenanceAndAllSixEvents(string name)
    {
        var result = Production().Analyze(await SyntheticScenarios.Create(name));
        Assert.Equal(PoseDataSource.Synthetic, result.Source);
        Assert.Equal(6, result.Raw.Events.Values.Count(e => e.Phase <= PitchingPhase.End && e.Success));
        Assert.Equal(16, result.Raw.Events[PitchingPhase.EstimatedRelease].FrameNumber);
        Assert.All(result.Raw.Values.Values, v => Assert.NotNull(v.Quality));
        Assert.Equal(27, result.RawAngles.Count);
        Assert.All(result.JointQuality, q => Assert.InRange(q.DetectionRate, 0, 1));
    }

    [Fact]
    public async Task MissingWristDoesNotInvalidateKneeAndStride()
    {
        var r = Production().Analyze(await SyntheticScenarios.Create("missing-joints"));
        Assert.False(r.Raw.Values[Metric.EstimatedReleaseElbowAngle].Success);
        Assert.Equal(MeasurementStatus.Unavailable, r.Raw.Values[Metric.EstimatedReleaseElbowAngle].Status);
        Assert.True(r.Raw.Values[Metric.MaxKneeHeight].Success);
        Assert.True(r.Raw.Values[Metric.RelativeStride].Success);
        Assert.Equal(0, r.JointQuality.Single(j => j.Joint == LandmarkType.RightWrist).DetectionRate);
    }

    [Theory]
    [InlineData("non-pitch")]
    [InlineData("low-fps")]
    public async Task InsufficientMotionOrContinuityDoesNotInventMeasurements(string scenario)
    {
        var r = Production().Analyze(await SyntheticScenarios.Create(scenario));
        Assert.All(r.Raw.Events.Values.Where(e => e.Phase <= PitchingPhase.End), e => Assert.False(e.Success));
        Assert.All(r.Raw.Values.Values, v => Assert.False(v.Success));
    }

    [Fact]
    public async Task IsolatedOutlierDoesNotReplacePeak()
    {
        var r = Production().Analyze(await SyntheticScenarios.Create("spike"));
        Assert.Contains(r.Diagnostics, d => d.Contains("spikes rejected"));
        Assert.Equal(6, r.Raw.Values[Metric.MaxKneeHeight].FrameNumber);
    }

    [Fact]
    public async Task SlideStepCanFindStartPlantAndReleaseWithoutHighKneePeak()
    {
        var r = Production().Analyze(await SyntheticScenarios.Create("slide-step"));
        Assert.True(r.Raw.Events[PitchingPhase.Start].Success);
        Assert.True(r.Raw.Events[PitchingPhase.FootPlant].Success);
        Assert.True(r.Raw.Events[PitchingPhase.EstimatedRelease].Success);
        Assert.True(r.Raw.Values[Metric.MaxAnkleHeight].Value < 15);
    }

    [Fact]
    public async Task ResamplingKeepsReleaseTimingWithinOneOriginalFrame()
    {
        var a = Production().Analyze(await SyntheticScenarios.Create("right"));
        var b = Production().Analyze(await SyntheticScenarios.Create("different-fps"));
        Assert.Equal(40, (await SyntheticScenarios.Create("different-fps")).Metadata.Fps);
        Assert.InRange(Math.Abs(a.Raw.Events[PitchingPhase.EstimatedRelease].TimestampSeconds!.Value -
            b.Raw.Events[PitchingPhase.EstimatedRelease].TimestampSeconds!.Value), 0, .05);
    }

    [Fact]
    public async Task CroppedBeginningPreservesReleaseButCannotMeasureWholeMotion()
    {
        var r = Production().Analyze(await SyntheticScenarios.Create("cropped-start"));
        Assert.False(r.Raw.Events[PitchingPhase.Start].Success);
        Assert.True(r.Raw.Events[PitchingPhase.EstimatedRelease].Success);
        Assert.False(r.Raw.Values[Metric.TotalTime].Success);
        Assert.Equal(MeasurementStatus.NeedsManualCorrection, r.Raw.Values[Metric.TotalTime].Status);
    }

    [Fact]
    public async Task CroppedEndingDoesNotInventFollowThroughOrEnd()
    {
        var r = Production().Analyze(await SyntheticScenarios.Create("cropped-end"));
        Assert.True(r.Raw.Events[PitchingPhase.EstimatedRelease].Success);
        Assert.False(r.Raw.Events[PitchingPhase.FollowThrough].Success);
        Assert.False(r.Raw.Events[PitchingPhase.End].Success);
    }

    [Fact]
    public async Task CroppedBodyCannotSupplyRelativeHeight()
    {
        var r = Production().Analyze(await SyntheticScenarios.Create("cropped-body"));
        Assert.False(r.Raw.Values[Metric.MaxKneeHeight].Success);
        Assert.NotNull(r.Raw.Values[Metric.MaxKneeHeight].FailureReason);
    }

    [Fact]
    public async Task TrackingSwitchIsRejectedBeforeRelease()
    {
        var r = Production().Analyze(await SyntheticScenarios.Create("tracking-switch"));
        Assert.Contains(r.Diagnostics, d => d.Contains("Tracking discontinuity"));
        Assert.False(r.Raw.Events[PitchingPhase.EstimatedRelease].Success);
    }

    [Fact]
    public async Task FollowThroughCannotBridgeMissingFrames()
    {
        var clip = await SyntheticScenarios.Create("right");
        clip.Frames.RemoveAll(f => f.FrameNumber is >= 17 and <= 19);
        var r = Production().Analyze(clip);
        Assert.True(r.Raw.Events[PitchingPhase.EstimatedRelease].Success);
        Assert.False(r.Raw.Events[PitchingPhase.FollowThrough].Success);
    }

    [Fact]
    public async Task CameraMotionRequiresReviewAndComparisonInheritsStatus()
    {
        var clip = await SyntheticScenarios.Create("right");
        clip.Metadata.CameraMotionOrTilt = true;
        var r = Production().Analyze(clip);
        var v = new ComparisonViewModel(r, r);
        Assert.Equal(MeasurementStatus.NeedsManualCorrection, r.Raw.Values[Metric.MaxKneeHeight].Status);
        Assert.Equal(MeasurementStatus.NeedsManualCorrection, v.Comparison.Rows.Single(r => r.Metric == Metric.MaxKneeHeight).Difference.Status);
    }

    [Fact]
    public async Task LowJointConfidenceReducesEvidenceScore()
    {
        var clip = await SyntheticScenarios.Create("right");
        var good = Production().Analyze(clip).Raw.Values[Metric.EstimatedReleaseElbowAngle];
        foreach (var f in clip.Frames)
            foreach (var p in f.ImageLandmarks.Where(p => p.Type is LandmarkType.RightShoulder or LandmarkType.RightElbow or LandmarkType.RightWrist))
            { p.Visibility = .51; p.Presence = .51; }
        var low = Production().Analyze(clip).Raw.Values[Metric.EstimatedReleaseElbowAngle];
        Assert.True(low.Success);
        Assert.Equal(MeasurementStatus.LowConfidence, low.Status);
        Assert.True(low.Quality!.Score < good.Quality!.Score);
    }

    [Fact]
    public async Task ProjectedBodyLinesHaveKnownGeometryAndForeshorteningLimit()
    {
        var clip = await SyntheticScenarios.Create("right");
        var result = Production().Analyze(clip).Raw.Values;
        Assert.InRange(result[Metric.ReleaseShoulderLineAngle].Value!.Value, -90, 90);
        var frame = clip.Frames[16];
        var ls = frame.ImageLandmarks.Single(p => p.Type == LandmarkType.LeftShoulder);
        var rs = frame.ImageLandmarks.Single(p => p.Type == LandmarkType.RightShoulder);
        rs.Y = ls.Y;
        var horizontal = Production().Analyze(clip, new Dictionary<PitchingPhase, int> { [PitchingPhase.EstimatedRelease] = 16 }).Raw.Values;
        Assert.Equal(0, horizontal[Metric.ReleaseShoulderLineAngle].Value!.Value, 6);
        rs.Y = ls.Y - (rs.X - ls.X) * clip.Metadata.Width / clip.Metadata.Height;
        result = Production().Analyze(clip, new Dictionary<PitchingPhase, int> { [PitchingPhase.EstimatedRelease] = 16 }).Raw.Values;
        Assert.Equal(45, result[Metric.ReleaseShoulderLineAngle].Value!.Value, 6);
        Assert.Contains("cannot measure", result[Metric.ReleaseShoulderLineAngle].Limitation);
        rs.X = ls.X; rs.Y = ls.Y;
        result = Production().Analyze(clip, new Dictionary<PitchingPhase, int> { [PitchingPhase.EstimatedRelease] = 16 }).Raw.Values;
        Assert.False(result[Metric.ReleaseShoulderLineAngle].Success);
        Assert.True(result[Metric.EstimatedReleaseElbowAngle].Success);
    }

    [Fact]
    public async Task ExportContainsAllMetricsBothPipelinesTimelineAndMissingValues()
    {
        var a = Production().Analyze(await SyntheticScenarios.Create("right"));
        var b = Production().Analyze(await SyntheticScenarios.Create("missing-joints"));
        var model = new ComparisonViewModel(a, b, filtered: true);
        Assert.Equal(Enum.GetValues<Metric>().Length, model.Comparison.Rows.Count);
        using var json = JsonDocument.Parse(AnalysisExporter.Json(model));
        Assert.True(json.RootElement.GetProperty("usesFilteredData").GetBoolean());
        Assert.Equal(27, json.RootElement.GetProperty("a").GetProperty("rawAngles").GetArrayLength());
        Assert.Equal("Synthetic", json.RootElement.GetProperty("b").GetProperty("source").GetString());
        var csv = AnalysisExporter.Csv(model);
        Assert.Contains("DetectionRate", csv);
        Assert.Contains("Unavailable", csv);
        Assert.Contains("ReleaseShoulderLineAngle", csv);
        Assert.Contains("not accuracy probability", json.RootElement.GetProperty("evidenceNotice").GetString());
    }

    [Fact]
    public async Task ConsecutiveLowFpsSamplesStillWarnEvenWithManualEvents()
    {
        var clip = await SyntheticScenarios.Create("right");
        clip.Metadata.Fps = 10;
        foreach (var f in clip.Frames) f.TimestampSeconds = f.FrameNumber / 10.0;
        var result = Production().Analyze(clip, new Dictionary<PitchingPhase, int> { [PitchingPhase.EstimatedRelease] = 16 });
        var value = result.Raw.Values[Metric.EstimatedReleaseElbowAngle];
        Assert.True(value.Success);
        Assert.True(value.IsManual);
        Assert.Equal(MeasurementStatus.LowConfidence, value.Status);
        Assert.Contains(value.Quality!.Reasons, r => r.Contains("20 FPS"));
    }

    [Fact]
    public async Task UnknownHandAndEmptyFramesHaveNoFalseSuccessfulExtendedMetrics()
    {
        var clip = await SyntheticScenarios.Create("right");
        clip.Metadata.ThrowingHand = ThrowingHand.Unspecified;
        var unknown = Production().Analyze(clip);
        Assert.Empty(unknown.RawAngles);
        Assert.All(unknown.Raw.Values.Values, v => Assert.False(v.Success));
        clip.Frames.Clear();
        var empty = Production().Analyze(clip);
        Assert.All(empty.Raw.Values.Values, v => Assert.False(v.Success));
        using var json = JsonDocument.Parse(AnalysisExporter.Json(new ComparisonViewModel(empty, unknown)));
        Assert.Equal(Enum.GetValues<Metric>().Length, json.RootElement.GetProperty("comparison").GetArrayLength());
    }

    [Fact]
    public async Task AdaptiveFilterKeepsFastWristNearObservationAndDoesNotMutateInput()
    {
        var clip = await SyntheticScenarios.Create("different-fps");
        var engine = new Engine(new AnalysisSettings { UseProductionEventDetectionForSyntheticData = true, SmoothingRadiusSeconds = .08 });
        var before = JsonSerializer.Serialize(clip.Frames);
        var result = engine.Analyze(clip, new Dictionary<PitchingPhase, int> { [PitchingPhase.EstimatedRelease] = 32 });
        var raw = result.Raw.Values[Metric.EstimatedReleaseHeight];
        var filtered = result.Filtered.Values[Metric.EstimatedReleaseHeight];
        Assert.True(raw.Success && filtered.Success);
        Assert.InRange(Math.Abs(raw.Value!.Value - filtered.Value!.Value), 0, 3);
        Assert.Equal(before, JsonSerializer.Serialize(clip.Frames));
        Assert.Equal(result.RawAngles.Count, result.FilteredAngles.Count);
    }
}
