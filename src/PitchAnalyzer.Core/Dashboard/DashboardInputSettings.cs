using System.Collections.Generic;
using System.Linq;
using PitchAnalyzer.Core.BallTracking;
using PitchAnalyzer.Core.Models;

namespace PitchAnalyzer.Core.Dashboard
{
    // Local history metadata. Never included in the public DashboardDocument.
    public sealed class DashboardSessionSettings
    {
        public bool filtered;
        public string algorithmSettingsJson = "";
        public DashboardInputSettings a = new DashboardInputSettings(), b = new DashboardInputSettings();
    }
    public sealed class DashboardJointEdit
    {
        public int frame;
        public string joint = "";
        public double x, y;
    }
    public sealed class DashboardInputSettings
    {
        public int width, height, rotation;
        public double fps, captureScale = 1;
        public double? duration, referenceTopY, referenceGroundY;
        public int? standingReferenceFrame;
        public bool constantFrameRateConfirmed, captureSpeedKnown, mirror, cameraMotionOrTilt;
        public string hand = "", cameraId = "";
        public double[]? pitcherRegion;
        public List<DashboardJointEdit> jointCorrections = new List<DashboardJointEdit>();
        public bool ballTimingConfirmed, ballIdentityVerified;
        public double ballCaptureScale = 1, ballTimestampOrigin;
        public string ballSourceId = "", ballCalibrationJson = "";

        public static DashboardInputSettings Capture(PoseVideo? video, BallTrackDocument? ball)
        {
            var result = new DashboardInputSettings();
            if (video != null)
            {
                var m = video.Metadata;
                result.width=m.Width;result.height=m.Height;result.fps=m.Fps;result.duration=m.DurationSeconds;
                result.captureScale=m.CaptureSecondsPerPlaybackSecond;result.captureSpeedKnown=m.CaptureSpeedKnown;
                result.constantFrameRateConfirmed=m.ConstantFrameRateConfirmed;result.hand=m.ThrowingHand.ToString();
                result.rotation=m.ClockwiseRotationToUprightDegrees;result.mirror=m.HorizontallyMirroredAfterRotation;
                result.cameraId=m.CameraSetupId??"";result.cameraMotionOrTilt=m.CameraMotionOrTilt;
                result.standingReferenceFrame=m.StandingReferenceFrame;result.referenceTopY=m.ReferenceTopY;result.referenceGroundY=m.ReferenceGroundY;
                if(m.PitcherRegion.HasValue){var r=m.PitcherRegion.Value;result.pitcherRegion=new[]{r.left,r.top,r.right,r.bottom};}
                result.jointCorrections=m.JointCorrections.Select(p=>new DashboardJointEdit{frame=p.Key.frame,joint=p.Key.joint.ToString(),x=p.Value.x,y=p.Value.y}).ToList();
            }
            if(ball!=null)
            {
                result.ballTimingConfirmed=ball.captureTimingConfirmed;result.ballIdentityVerified=ball.ballIdentityVerified;
                result.ballCaptureScale=ball.captureSecondsPerPlaybackSecond;result.ballTimestampOrigin=ball.timestampOriginSeconds;
                result.ballSourceId=ball.sourceVideoId;result.ballCalibrationJson=DashboardJson.Write(ball.calibration);
            }
            return result;
        }
    }
}
