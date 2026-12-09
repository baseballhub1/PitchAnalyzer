using PitchAnalyzer.Core.BallTracking;
using PitchAnalyzer.Core.Dashboard;
using PitchAnalyzer.Core.Models;
using Xunit;

namespace PitchAnalyzer.Tests;

public sealed class StageNineTests
{
    [Theory]
    [InlineData(ThrowingHand.Left)]
    [InlineData(ThrowingHand.Right)]
    public void WristMotionInfersHandOnAlternatingFrameTimes(ThrowingHand expected)
    {
        var video = new PoseVideo { Metadata = new VideoMetadata { Width = 640, Height = 360 }};
        for (int i=0;i<14;i++)
        {
            double t=i*.02+(i%2)*.003;
            video.Frames.Add(new PoseFrame { FrameNumber=i,TimestampSeconds=t,ImageLandmarks=new()
            {
                Joint(LandmarkType.LeftShoulder,.45,.45),Joint(LandmarkType.RightShoulder,.55,.45),
                Joint(LandmarkType.LeftWrist,.45-t*(expected==ThrowingHand.Left?.9:.1),.48),
                Joint(LandmarkType.RightWrist,.55+t*(expected==ThrowingHand.Right?.9:.1),.48)
            } });
        }
        CaptureAssessment.Resolve(video,null);
        Assert.Equal(expected,video.Metadata.ThrowingHand);
        Assert.Equal("Unknown",video.Metadata.CameraView);
        var other=expected==ThrowingHand.Left?ThrowingHand.Right:ThrowingHand.Left;
        video.Metadata.ThrowingHand=other;
        CaptureAssessment.Resolve(video,"Rear");
        Assert.Equal(other,video.Metadata.ThrowingHand);
        Assert.Equal("Rear",video.Metadata.CameraView);
    }

    [Fact]
    public void ShortOcclusionProvidesReleaseBracketWithoutPromotingInterpolatedCoordinates()
    {
        var track=new BallTrackDocument { width=200,height=100,ballIdentityVerified=true };
        var pose=new PoseVideo { Metadata=new VideoMetadata { Width=200,Height=100,ThrowingHand=ThrowingHand.Right }};
        double[] positions={30,35,41,50,60,70};
        for(int i=0;i<positions.Length;i++)
        {
            track.frames.Add(new BallFrame { frameNumber=i,timestampSeconds=i*.012,x=positions[i],y=50,
                observation=i==2?"Interpolated":"Detected",confidence=i==2?.4:.8 });
            pose.Frames.Add(new PoseFrame { FrameNumber=i,TimestampSeconds=i*.012,
                ImageLandmarks=new(){Joint(LandmarkType.RightWrist,(i==0?30:35)/200.0,.5)} });
        }
        var result=new BallAnalyzer().Analyze(track,pose,options:new BallReleaseOptions {
            alignmentConfirmed=true,allowOccludedBracket=true,nearWristPixels=5,separatedWristPixels=10 });
        Assert.Equal("BallTrackBasedEstimate",result.Release.status);
        Assert.Equal(3,result.Release.frame);
        Assert.Equal(.012,result.Release.bracketStartSeconds);
        Assert.InRange(result.Release.confidence!.Value,0,.55);
        Assert.Null(result.Values[BallMetric.AverageSpeedKmh].Value);
    }

    [Theory]
    [InlineData(.05,true,"Side")]
    [InlineData(.13,true,"Oblique")]
    [InlineData(.22,true,"Front")]
    [InlineData(.22,false,"Rear")]
    public void ClassifiesConsistentLatePoseWithExplicitFaceEvidence(double shoulderWidth,bool faceVisible,string expected)
    {
        var video=new PoseVideo { Metadata=new VideoMetadata { Width=320,Height=320 } };
        for(int i=0;i<12;i++)
        {
            var nose=Joint(LandmarkType.Nose,.5,.23);
            nose.Visibility=faceVisible?.96:.1;
            var landmarks=new List<PoseLandmark> { Joint(LandmarkType.LeftShoulder,.5-shoulderWidth/2,.3),
                Joint(LandmarkType.RightShoulder,.5+shoulderWidth/2,.3),Joint(LandmarkType.LeftHip,.45,.55),
                Joint(LandmarkType.RightHip,.55,.55),Joint(LandmarkType.LeftEar,.45,.23),Joint(LandmarkType.RightEar,.55,.23),nose };
            if(faceVisible) landmarks.AddRange(new[]{Joint(LandmarkType.LeftEye,.48,.22),Joint(LandmarkType.RightEye,.52,.22)});
            video.Frames.Add(new PoseFrame { FrameNumber=i,TimestampSeconds=i/30.0,ImageLandmarks=landmarks });
        }
        CaptureAssessment.Resolve(video,null);
        Assert.Equal(expected,video.Metadata.CameraView);
    }

    private static PoseLandmark Joint(LandmarkType id,double x,double y)=>new()
        { Type=id,X=x,Y=y,Visibility=.95,Presence=.95 };
}
