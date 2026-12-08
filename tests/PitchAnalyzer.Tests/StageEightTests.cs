using System.Text.Json.Nodes;
using PitchAnalyzer.Core.Dashboard;
using PitchAnalyzer.Core.Models;
using PitchAnalyzer.Core.BallTracking;
using PitchAnalyzer.Core.Analysis;
using PitchAnalyzer.Sample;
using Xunit;
using Engine = PitchAnalyzer.Core.Analysis.PitchAnalyzer;

namespace PitchAnalyzer.Tests;

public sealed class StageEightTests
{
    private static async Task<DashboardDocument> Demo(string scenario = "right")
    {
        var a = await SyntheticScenarios.Create(scenario);
        var b = await SyntheticScenarios.Create("left");
        var engine = new Engine(new AnalysisSettings { UseProductionEventDetectionForSyntheticData = true });
        return DashboardBuilder.Build(a, engine.Analyze(a), b, engine.Analyze(b), fileA: @"C:\private\pitcher-a.mp4");
    }

    [Fact] public async Task RetainsThirtyPlusSixteenAndEightSummaryMetrics()
    {
        var d = await Demo(); DashboardJson.Validate(d);
        Assert.Equal(30, d.metrics.Count(m => m.group == "pose"));
        Assert.Equal(16, d.metrics.Count(m => m.group == "ball"));
        Assert.Equal(8, d.metrics.Count(m => m.summary));
        Assert.Equal("pitcher-a.mp4", d.a.videoFileName);
        Assert.True(d.synthetic);
    }
    [Fact] public async Task MissingBallDoesNotBecomeZeroSpeed()
    {
        var d = await Demo();
        Assert.All(d.metrics.Where(m => m.group == "ball"), m => { Assert.Null(m.a.value); Assert.NotEmpty(m.a.reason); Assert.Null(m.difference.value); });
    }
    [Fact] public async Task GeneratesAllChartFamiliesWithExplicitAxes()
    {
        var d = await Demo(); Assert.Equal(22, d.charts.Count);
        Assert.All(d.charts, c => { Assert.NotEmpty(c.xLabel); Assert.NotEmpty(c.yLabel); Assert.Equal(2, c.series.Count); });
        Assert.Equal("°", d.charts.Single(c => c.id == "elbow").unit);
        Assert.Equal("px/playback-s", d.charts.Single(c => c.id == "pixel-speed").unit);
        Assert.Equal("km/h", d.charts.Single(c => c.id == "ball-speed").unit);
    }
    [Fact] public async Task MissingWristLeavesRealGapsAndOtherGraphsWorking()
    {
        var d = await Demo("missing-joints");
        Assert.All(d.charts.Single(c => c.id == "wrist-x").series[0].points, p => { Assert.Null(p.y); Assert.Equal("Missing", p.state); });
        Assert.Contains(d.charts.Single(c => c.id == "knee").series[0].points, p => p.y.HasValue);
    }
    [Fact] public async Task MissingEventsDisableOnlyDependentSynchronization()
    {
        var d = await Demo("non-pitch");
        Assert.True(d.syncModes.Single(p => p.id == "Original").enabled);
        Assert.All(d.syncModes.Where(p => p.id != "Original"), p => { Assert.False(p.enabled); Assert.Empty(p.samples); Assert.NotEmpty(p.reason); });
    }
    private static DashboardSlot Slot(double[] pts, double end)
    {
        var s = new DashboardSlot(); s.frames = pts.Select((t,i) => new FrameStamp { frame=i, playbackTime=t, analysisTime=t }).ToList();
        s.events.Add(new TimelineEvent { phase="Start", playbackTime=0 });
        s.events.Add(new TimelineEvent { phase="End", playbackTime=end }); return s;
    }
    [Fact] public void DifferentFpsUsesSourcePtsInsteadOfFrameIndex()
    {
        var a=Slot(new[]{0,.1,.2,.3,.4},.4); var b=Slot(new[]{0,.05,.1,.15,.2,.25,.3,.35,.4},.4);
        var sample=VideoSynchronization.Build(a,b).Single(p=>p.id=="Original").samples[100];
        Assert.Equal(2,sample.frameA); Assert.Equal(4,sample.frameB); Assert.Equal(.2,sample.timeA);
    }
    [Fact] public void ProgressHasSeparateRatesAndIsNotActualTime()
    {
        var p=VideoSynchronization.Build(Slot(new[]{0,.5,1.0},1),Slot(new[]{0,1.0,2.0},2)).Single(p=>p.id=="Progress");
        Assert.True(p.enabled); Assert.Equal("progress",p.unit); Assert.Equal(2,p.rateMultiplierB); Assert.Equal(.5,p.samples[100].timeA); Assert.Equal(1,p.samples[100].timeB);
    }
    [Fact] public void VfrSelectsNearestObservedTimestampAndRejectsOutsideRange()
    {
        var s=Slot(new[]{0,.017,.058,.080,.15},.15);
        Assert.Equal(2,VideoSynchronization.Nearest(s.frames,.06)!.frame);
        Assert.Null(VideoSynchronization.Nearest(s.frames,.2)); Assert.Null(VideoSynchronization.Nearest(s.frames,double.NaN));
    }
    [Fact] public async Task ConfidenceIsEvidenceAndUnavailableRetainsReason()
    {
        var d=await Demo("missing-joints"); var m=d.metrics.Single(m=>m.id=="EstimatedReleaseElbowAngle");
        Assert.Null(m.a.value); Assert.Equal("Unavailable",m.a.status); Assert.NotEmpty(m.a.reason);
        Assert.All(d.metrics.SelectMany(m=>new[]{m.a,m.b}),v=>Assert.True(v.confidence==null||v.confidence is >=0 and <=1));
    }
    [Fact] public async Task HistoryRoundTripKeepsSettingsCalibrationAndManualNotes()
    {
        string folder=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
        try { var d=await Demo(); var store=new AnalysisHistoryStore(folder);var r=new AnalysisRecord{analysisId=d.analysisId,dashboard=d,pitcherName="local name",notes="note",settingsJson="{\"filtered\":false}",calibrationAJson="{\"method\":\"none\"}",manualCorrectionsJson="{\"release\":16}"};store.Save(r);store.Save(r);var loaded=store.Load(d.analysisId);Assert.Equal(r.notes,loaded.notes);Assert.Equal(r.manualCorrectionsJson,loaded.manualCorrectionsJson);Assert.Equal(r.calibrationAJson,loaded.calibrationAJson);Assert.Equal(r.settingsJson,loaded.settingsJson);Assert.Single(store.ListIds());}
        finally { if(Directory.Exists(folder))Directory.Delete(folder,true); }
    }
    [Fact] public async Task SchemaAllowsAdditiveFieldsButRejectsFutureVersions()
    {
        var node=JsonNode.Parse(DashboardJson.Write(await Demo()))!;node["unknownFutureOptionalField"]="ignored";
        Assert.Equal(46,DashboardJson.Read(node.ToJsonString()).metrics.Count);node["schemaVersion"]=2;Assert.Throws<InvalidDataException>(()=>DashboardJson.Read(node.ToJsonString()));
    }
    [Theory] [InlineData("a")] [InlineData("charts")] [InlineData("metrics")] [InlineData("syncModes")]
    public async Task MalformedSnapshotsFailWithUsefulDataError(string key)
    { var n=JsonNode.Parse(DashboardJson.Write(await Demo()))!;n[key]=null;Assert.Throws<InvalidDataException>(()=>DashboardJson.Read(n.ToJsonString())); }
    [Fact] public async Task RejectsUnknownMetricsAndDuplicatePts()
    {
        var d=await Demo();d.metrics[0].id="invented";Assert.Throws<InvalidDataException>(()=>DashboardJson.Validate(d));
        d=await Demo();d.a.frames[1].playbackTime=0;Assert.Throws<InvalidDataException>(()=>DashboardJson.Validate(d));
    }
    [Fact] public async Task ReportEscapesMarkupAndRemovesLocalIdentifiers()
    {
        var d=await Demo();d.a.cameraId="private-camera-owner";d.title="private title";d.notice="</script><script>alert('x')</script>";
        var html=DashboardReport.Html(d);Assert.Contains("\\u003c",html);Assert.DoesNotContain(d.notice,html);Assert.DoesNotContain("private-camera-owner",html);Assert.DoesNotContain("pitcher-a.mp4",html);Assert.DoesNotContain("private title",html);Assert.DoesNotContain("https://cdn",html);Assert.Contains("createElementNS",html);
        Assert.Contains("EstimatedReleaseElbowAngle",DashboardJson.Write(DashboardJson.PublicReport(d)));
    }
    [Fact] public async Task PublicSnapshotsCannotSilentlyRecompareWithoutTheirBases()
    {var d=await Demo();Assert.Throws<InvalidDataException>(()=>DashboardBuilder.Recompare(DashboardJson.PublicReport(d),d));}
    [Fact] public async Task RecompareRejectsUnitAndBasisMismatchThroughExistingEngine()
    {
        var a=await Demo();var b=await Demo();int index=(int)Metric.EstimatedReleaseHeight;
        a.a.poseValues[index].value=30;a.a.poseValues[index].unit="%";a.a.poseValues[index].basis="body-height";
        b.b.poseValues[index].value=40;b.b.poseValues[index].unit="m";b.b.poseValues[index].basis="meters";
        var d=DashboardBuilder.Recompare(a,b);Assert.Null(d.metrics.Single(m=>m.id=="EstimatedReleaseHeight").difference.value);Assert.NotEqual(a.analysisId,d.analysisId);
    }
    [Fact] public async Task BallMissingAndInterpolationAreDistinctAndNotUsedForSpeed()
    {
        var pose=await SyntheticScenarios.Create("right");var engine=new Engine();var p=engine.Analyze(pose);
        var ball=new BallTrackDocument{width=100,height=100};
        ball.frames.Add(new BallFrame{frameNumber=0,timestampSeconds=0,x=10,y=20,observation="Detected",confidence=.9});
        ball.frames.Add(new BallFrame{frameNumber=1,timestampSeconds=.03,observation="Missing"});
        ball.frames.Add(new BallFrame{frameNumber=2,timestampSeconds=.06,x=20,y=20,observation="Interpolated",confidence=.5});
        var d=DashboardBuilder.Build(pose,p,pose,p,ball,new BallAnalyzer().Analyze(ball));
        var points=d.charts.Single(c=>c.id=="ball-path").series[0].points;
        Assert.Equal("Detected",points[0].state);Assert.Null(points[1].y);Assert.Equal("Interpolated",points[2].state);
        Assert.All(d.charts.Single(c=>c.id=="ball-speed").series[0].points,x=>Assert.Null(x.y));
        Assert.All(d.charts.Single(c=>c.id=="wrist-ball-distance").series[0].points,x=>Assert.Null(x.y));
    }
    [Fact] public void HistoryRejectsPathTraversal()
    {var store=new AnalysisHistoryStore(Path.Combine(Path.GetTempPath(),"pitch-history-empty"));Assert.Throws<InvalidDataException>(()=>store.Load("../../private"));}
    [Fact] public async Task ManualEventIsLabeledAndRetainsOriginalFrameTime()
    {
        var video=await SyntheticScenarios.Create("right");var engine=new Engine(new AnalysisSettings{UseProductionEventDetectionForSyntheticData=true});
        var p=engine.Analyze(video,new Dictionary<PitchingPhase,int>{{PitchingPhase.EstimatedRelease,16}});
        var d=DashboardBuilder.Build(video,p,video,p);var e=d.a.events.Single(e=>e.phase=="EstimatedRelease");
        Assert.Equal("Manual",e.status);Assert.True(e.manual);Assert.Equal(16,e.frame);Assert.Equal(video.Frames[16].TimestampSeconds,e.playbackTime);
    }
    [Fact] public async Task RejectsBallTeleportInPixelVelocityGraph()
    {
        var pose=await SyntheticScenarios.Create("right");var p=new Engine().Analyze(pose);var ball=new BallTrackDocument{width=1000,height=1000};
        ball.frames.Add(new BallFrame{frameNumber=0,timestampSeconds=0,x=10,y=20,observation="Detected",confidence=.9});
        ball.frames.Add(new BallFrame{frameNumber=1,timestampSeconds=.00001,x=900,y=20,observation="Detected",confidence=.9});
        var d=DashboardBuilder.Build(pose,p,pose,p,ball,new BallAnalyzer().Analyze(ball));
        Assert.All(d.charts.Single(c=>c.id=="pixel-speed").series[0].points,x=>Assert.Null(x.y));
    }
    [Fact] public async Task HistorySettingsCaptureReferenceTimingAndManualJointEdits()
    {
        var video=await SyntheticScenarios.Create("left");video.Metadata.ReferenceTopY=.1;video.Metadata.JointCorrections[(16,LandmarkType.LeftWrist)]=(.7,.2);
        var s=DashboardJson.Clone(DashboardInputSettings.Capture(video,new BallTrackDocument{captureSecondsPerPlaybackSecond=.25,captureTimingConfirmed=true}));
        Assert.Equal("Left",s.hand);Assert.Equal(.1,s.referenceTopY);Assert.Equal(.25,s.ballCaptureScale);Assert.True(s.ballTimingConfirmed);
        Assert.Equal(16,Assert.Single(s.jointCorrections).frame);Assert.Equal(.7,s.jointCorrections[0].x);
    }
    [Fact] public async Task RecompareDoesNotSubtractRawAndFilteredPoseValues()
    {
        var a=await Demo();var b=await Demo();b.b.coordinateMode="filtered";
        var d=DashboardBuilder.Recompare(a,b);Assert.Equal("filtered",d.b.coordinateMode);
        Assert.All(d.metrics.Where(m=>m.group=="pose"),m=>{Assert.Null(m.difference.value);Assert.Contains("processing differs",m.difference.reason);});
    }
}
