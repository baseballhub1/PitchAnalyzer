using PitchAnalyzer.Core.Analysis;
using PitchAnalyzer.Core.Dashboard;
using PitchAnalyzer.Core.Models;
using PitchAnalyzer.Sample;
using Xunit;
using Engine=PitchAnalyzer.Core.Analysis.PitchAnalyzer;

namespace PitchAnalyzer.Tests;

public sealed class CoachingTests
{
    [Fact]
    public async Task BuildsSixOrderedPhasesAndExplainsCompatibleMeasurements()
    {
        var (a,b)=await Load();
        var report=Analyze(a,b,target:true).coaching!;
        Assert.Equal(new[]{"ready","lift","stride","plant","release","finish"},report.a.phases.Select(p=>p.id));
        Assert.Equal(ThrowingHand.Right.ToString(),report.a.hand);
        Assert.Equal(ThrowingHand.Left.ToString(),report.b.hand);
        Assert.True(report.targetB);
        Assert.True(report.overlayAllowed,report.overlayReason);
        Assert.True(report.videoOverlayAllowed);
        Assert.True(report.b.sourceMirrored);
        Assert.NotNull(report.largestFrameDifference);
        Assert.Contains(report.comparisons,x=>x.id=="TimeToEstimatedRelease"&&x.difference.HasValue&&x.frameA.HasValue&&x.frameB.HasValue);
        Assert.All(report.candidates,f=>Assert.True(f.evidence>=.7));
        Assert.InRange(report.candidates.Count,0,3);
        Assert.Contains(report.a.phases.Single(p=>p.id=="lift").features,f=>f.id=="kneeHeight"&&f.peakFrame.HasValue);
        Assert.Contains(report.a.phases.Single(p=>p.id=="release").features,f=>f.id=="wristY"&&f.state=="Estimated");
    }

    [Fact]
    public async Task DifferentProjectionBlocksGeometryButKeepsTiming()
    {
        var (a,b)=await Load();
        b.Metadata.CameraView="Rear";
        var report=Analyze(a,b).coaching!;
        Assert.False(report.overlayAllowed);
        Assert.Null(report.largestFrameDifference);
        Assert.Contains(report.comparisons,x=>x.id=="TotalTime"&&x.difference.HasValue);
        var stride=report.comparisons.Single(x=>x.id=="RelativeStride");
        Assert.Null(stride.difference);
        Assert.NotEmpty(stride.review);
    }

    [Fact]
    public async Task WeakOrMissingJointsNeverSupplyAutomaticEvidence()
    {
        var (a,b)=await Load();
        foreach(var frame in b.Frames)
        {
            frame.ImageLandmarks.RemoveAll(p=>p.Type==LandmarkType.LeftWrist);
            foreach(var p in frame.ImageLandmarks)p.Visibility=.4;
        }
        var report=Analyze(a,b,target:true).coaching!;
        Assert.False(report.overlayAllowed);
        Assert.All(report.comparisons,f=>Assert.Null(f.difference));
        Assert.All(report.b.frames,f=>Assert.Null(f.elbow));
        Assert.DoesNotContain(report.candidates,f=>f.frameB.HasValue);
        Assert.Contains(report.b.phases,f=>f.duration==null);
    }

    [Fact]
    public async Task AnonymizedExportsRetainEvidenceWithoutPoseSequences()
    {
        var (a,b)=await Load();
        var document=Analyze(a,b,target:true);
        var restored=DashboardJson.Read(DashboardJson.Write(document));
        Assert.NotEmpty(restored.coaching!.a.frames);
        var shared=DashboardJson.PublicReport(restored);
        Assert.Empty(shared.coaching!.a.frames);
        Assert.False(shared.coaching.overlayAllowed);
        Assert.Contains(shared.coaching.comparisons,f=>f.frameA.HasValue);
        var html=DashboardReport.Html(document);
        Assert.Contains("coachingFinding",html);
        Assert.DoesNotContain("__COACHING_SCRIPT__",html);
        var csv=DashboardReport.CoachingCsv(document.coaching!);
        Assert.Contains("aligned-pair",csv);
        Assert.Contains("ReferenceFrameA",csv);
        Assert.Equal(139,DashboardReport.Csv(document).Split('\n',StringSplitOptions.RemoveEmptyEntries).Length);
    }

    [Fact]
    public async Task ManualEventDoesNotProduceAnAutomaticReleaseFinding()
    {
        var (a,b)=await Load();
        var d=Analyze(a,b,target:true,releaseOverride:16);
        var result=d.coaching!.comparisons.Single(f=>f.id=="TimeToEstimatedRelease");
        Assert.Null(result.difference);
        Assert.NotEmpty(result.review);
    }

    private static DashboardDocument Analyze(PoseVideo a,PoseVideo b,bool target=false,int? releaseOverride=null)
    {
        var engine=new Engine(new AnalysisSettings{RetainCoachingFrames=true});
        var x=engine.Analyze(a,releaseOverride.HasValue?new Dictionary<PitchingPhase,int> {
            [PitchingPhase.EstimatedRelease]=releaseOverride.Value }:null);
        var y=engine.Analyze(b);
        var d=DashboardBuilder.Build(a,x,b,y,normalizeProgress:true);
        d.coaching=CoachingAnalyzer.Build(d,a,x,b,y,targetB:target);
        return d;
    }

    private static async Task<(PoseVideo,PoseVideo)> Load()
    {
        var root=new DirectoryInfo(AppContext.BaseDirectory);
        while(!File.Exists(Path.Combine(root.FullName,"PitchAnalyzer.sln")))root=root.Parent!;
        var a=await new JsonPoseProvider().LoadAsync(Path.Combine(root.FullName,"samples","video_a_landmarks.json"));
        var b=await new JsonPoseProvider().LoadAsync(Path.Combine(root.FullName,"samples","video_b_landmarks.json"));
        a.Metadata.CameraSetupId=b.Metadata.CameraSetupId="fixture";
        a.Metadata.CameraView=b.Metadata.CameraView="Side";
        return (a,b);
    }
}
