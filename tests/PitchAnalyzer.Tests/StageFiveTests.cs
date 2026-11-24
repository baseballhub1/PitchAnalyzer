using System.Text.Json;
using PitchAnalyzer.Core.Analysis;
using PitchAnalyzer.Core.Comparison;
using PitchAnalyzer.Core.Models;
using PitchAnalyzer.Sample;
using Xunit;
using Engine = PitchAnalyzer.Core.Analysis.PitchAnalyzer;

namespace PitchAnalyzer.Tests;

public sealed class StageFiveTests
{
    private static async Task<PoseVideo> Clip(string id = "a")
    {
        var video = await new JsonPoseProvider().LoadAsync(Path.Combine(AppContext.BaseDirectory, $"video_{id}_landmarks.json"));
        video.Source = PoseDataSource.MediaPipe; // Exercise the production route with deterministic synthetic geometry.
        return video;
    }

    private static Dictionary<PitchingPhase, int> Manual(params (PitchingPhase phase, int frame)[] labels) =>
        labels.ToDictionary(row => row.phase, row => row.frame);

    [Theory]
    [InlineData("a")]
    [InlineData("b")]
    public async Task AutomaticCandidatesAreOrderedAndDetectLift(string id)
    {
        var result = new Engine().Analyze(await Clip(id)).Raw;
        var order = result.Events.Values.Where(p => p.Phase <= PitchingPhase.End && p.Success)
            .Select(p => p.FrameNumber!.Value).ToArray();
        Assert.True(order.Length >= 3);
        Assert.Equal(order.OrderBy(i => i).Distinct(), order);
        Assert.True(result.Values[Metric.MaxKneeHeight].Success);
    }

    [Fact]
    public async Task APlantCandidateIsNotRequiredForRelease()
    {
        var video = await Clip();
        foreach (var frame in video.Frames)
        {
            frame.ImageLandmarks.RemoveAll(p => p.Type == LandmarkType.LeftHeel || p.Type == LandmarkType.LeftFootIndex);
            if (frame.FrameNumber is >= 12 and <= 16)
                foreach (var point in frame.ImageLandmarks.Where(p => p.Type is LandmarkType.LeftHip or LandmarkType.RightHip))
                    point.X += (frame.FrameNumber - 12) * .013;
        }
        var events = new Engine().Analyze(video).Raw.Events;
        Assert.False(events[PitchingPhase.FootPlant].Success);
        Assert.True(events[PitchingPhase.EstimatedRelease].Success);
        Assert.Equal(.45, events[PitchingPhase.EstimatedRelease].Confidence);
    }

    [Fact]
    public async Task AnkleAndKneeFindIndependentPeaksWithNoWrist()
    {
        var clip = await Clip();
        foreach (var frame in clip.Frames) frame.ImageLandmarks.RemoveAll(p => p.Type == LandmarkType.RightWrist);
        clip.Frames[7].ImageLandmarks.Single(p => p.Type == LandmarkType.LeftKnee).Y =
            clip.Frames[6].ImageLandmarks.Single(p => p.Type == LandmarkType.LeftKnee).Y - .035;
        var metrics = new Engine().Analyze(clip, Manual((PitchingPhase.Start, 3), (PitchingPhase.FootPlant, 12))).Raw;
        Assert.Equal(6, metrics.Values[Metric.MaxAnkleHeight].FrameNumber);
        Assert.Equal(7, metrics.Values[Metric.MaxKneeHeight].FrameNumber);
        Assert.False(metrics.Events[PitchingPhase.EstimatedRelease].Success);
    }

    [Theory]
    [InlineData("a")]
    [InlineData("b")]
    public async Task PhysicalArmAngleSurvivesHorizontalReflection(string id)
    {
        var clip = await Clip(id);
        var labels = Manual((PitchingPhase.EstimatedRelease, 16));
        var before = new Engine().Analyze(clip, labels).Raw.Values;
        foreach (var frame in clip.Frames)
            foreach (var point in frame.ImageLandmarks) point.X = 1 - point.X;
        clip.Metadata.HorizontallyMirroredAfterRotation = !clip.Metadata.HorizontallyMirroredAfterRotation;
        var after = new Engine().Analyze(clip, labels).Raw.Values;
        foreach (var metric in new[] { Metric.EstimatedReleaseArmAngle, Metric.EstimatedReleaseElbowAngle })
            Assert.Equal(before[metric].Value!.Value, after[metric].Value!.Value, 9);
    }

    [Fact]
    public async Task VfrCaptureCorrectionWorksWithoutStature()
    {
        var clip = await Clip();
        clip.Metadata.StandingReferenceFrame = 999;
        clip.Metadata.CaptureSecondsPerPlaybackSecond = .25;
        clip.Frames[16].TimestampSeconds = .817;
        var metrics = new Engine().Analyze(clip, Manual((PitchingPhase.Start, 3), (PitchingPhase.EstimatedRelease, 16))).Raw.Values;
        Assert.Equal((.817 - .15) / 4, metrics[Metric.TimeToEstimatedRelease].Value!.Value, 9);
        Assert.True(metrics[Metric.EstimatedReleaseArmAngle].Success);
        Assert.False(metrics[Metric.EstimatedReleaseHeight].Success);
    }

    [Fact]
    public async Task InterpolatesShortKneeGapAndPreservesLongGapAndWristGap()
    {
        var clip = await Clip("b");
        foreach (int i in new[] { 4, 9, 10, 11 })
            clip.Frames[i].ImageLandmarks.RemoveAll(p => p.Type == LandmarkType.RightKnee);
        clip.Frames[4].ImageLandmarks.RemoveAll(p => p.Type == LandmarkType.LeftWrist);
        var result = new Engine().Analyze(clip);
        Assert.Contains((4, LandmarkType.RightKnee), result.Interpolated);
        Assert.Contains(result.Corrections, c => c.FrameNumber == 4 && c.Joint == LandmarkType.RightKnee && c.IsInterpolated);
        Assert.DoesNotContain(result.Interpolated, p => p.joint == LandmarkType.LeftWrist || p.frame is >= 9 and <= 11 && p.joint == LandmarkType.RightKnee);
    }

    [Fact]
    public async Task StationaryPersonIsNotAPitch()
    {
        var clip = await Clip();
        var pose = clip.Frames[0].ImageLandmarks;
        foreach (var frame in clip.Frames) frame.ImageLandmarks = pose;
        var result = new Engine().Analyze(clip);
        Assert.All(result.Raw.Events.Values.Where(item => item.Phase != PitchingPhase.StandingReference),
            item => Assert.False(item.Success));
        Assert.All(result.Raw.Values.Values, item => Assert.False(item.Success));
    }

    [Fact]
    public async Task ManualCorrectionRestoresOnlyRequestedJointAndLeavesOriginalJson()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "video_a_landmarks.json");
        byte[] file = await File.ReadAllBytesAsync(path);
        var clip = await Clip();
        clip.Frames[16].ImageLandmarks.RemoveAll(p => p.Type == LandmarkType.RightWrist);
        var original = JsonSerializer.Serialize(clip.Frames);
        var labels = Manual((PitchingPhase.EstimatedRelease, 16), (PitchingPhase.PeakAnkle, 7));
        Assert.False(new Engine().Analyze(clip, labels).Raw.Values[Metric.EstimatedReleaseArmAngle].Success);
        clip.Metadata.JointCorrections[(16, LandmarkType.RightWrist)] = (.58, .36);
        var corrected = new Engine().Analyze(clip, labels).Raw.Values;
        Assert.True(corrected[Metric.EstimatedReleaseArmAngle].IsManual);
        Assert.Equal(7, corrected[Metric.MaxAnkleHeight].FrameNumber);
        Assert.Equal(original, JsonSerializer.Serialize(clip.Frames));
        Assert.Equal(file, await File.ReadAllBytesAsync(path));
    }

    [Fact]
    public async Task ComparisonDisallowsDifferentHeightAndClockBases()
    {
        var a = await Clip();
        var b = await Clip();
        b.Metadata.ReferenceTopY = .10;
        b.Metadata.ReferenceGroundY = .90;
        b.Metadata.StandingReferenceFrame = 0;
        b.Metadata.CaptureSpeedKnown = true;
        var labels = Manual((PitchingPhase.Start, 3), (PitchingPhase.EstimatedRelease, 16));
        var engine = new Engine();
        var result = new VideoComparisonAnalyzer().Compare(engine.Analyze(a, labels), engine.Analyze(b, labels));
        foreach (var metric in new[] { Metric.EstimatedReleaseHeight, Metric.TimeToEstimatedRelease })
        {
            var row = result.Rows.Single(r => r.Metric == metric);
            Assert.True(row.A.Success);
            Assert.True(row.B.Success);
            Assert.False(row.Difference.Success);
        }
    }

    [Fact]
    public async Task PitcherRegionRejectsOutOfRegionTorso()
    {
        var clip = await Clip();
        clip.Metadata.PitcherRegion = (.82, .05, .99, .97);
        var results = new Engine().Analyze(clip, Manual((PitchingPhase.EstimatedRelease, 16)));
        Assert.Contains(results.Diagnostics, n => n.Contains("region mismatch"));
        Assert.False(results.Raw.Values[Metric.EstimatedReleaseArmAngle].Success);
    }
}
