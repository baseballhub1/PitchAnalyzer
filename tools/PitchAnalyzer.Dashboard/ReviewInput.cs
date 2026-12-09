using PitchAnalyzer.Core.BallTracking;
using PitchAnalyzer.Core.Dashboard;
using PitchAnalyzer.Core.Models;

public sealed class SlotEdits
{
    public string? view, cameraId;
    public bool aligned, verifyBallIdentity;
    public List<DashboardJointEdit> joints = new();
    public List<BallEdit> ball = new();
    public GroundReference? ground;
    internal bool HasCorrections => joints.Count > 0 || ball.Count > 0 || ground != null ||
        view != null || cameraId != null || verifyBallIdentity;
}

public sealed class BallEdit
{
    public int frame;
    public double x, y;
}

public sealed class GroundReference
{
    public double x1, y1, x2, y2, meters;
    public bool sameLocalGroundScale;
}

internal sealed class ReviewInput
{
    internal PoseVideo Pose { get; }
    internal BallTrackDocument? Track { get; }
    internal SlotEdits Edits { get; }
    internal double? GroundScale { get; private set; }
    private readonly ThrowingHand handOverride;

    internal ReviewInput(PoseVideo pose, BallTrackDocument? track, string? hand, SlotEdits edits)
    {
        Pose = pose;
        Track = track;
        Edits = edits;
        if (edits.joints == null || edits.ball == null ||
            edits.view is not (null or "Unknown" or "Front" or "Side" or "Rear" or "Oblique"))
            throw new InvalidDataException("Invalid correction list or camera view.");
        if (!string.IsNullOrEmpty(hand) && (!Enum.TryParse(hand, out handOverride) || !Enum.IsDefined(handOverride)))
            throw new InvalidDataException("Invalid throwing hand.");
        CaptureAssessment.Resolve(Pose, null);
    }

    internal bool HasCorrections => Edits.HasCorrections || handOverride != ThrowingHand.Unspecified;

    internal void Apply()
    {
        if (handOverride != ThrowingHand.Unspecified)
        {
            Pose.Metadata.ThrowingHand = handOverride;
            Pose.Metadata.HandEvidence = "Operator selected.";
        }
        CaptureAssessment.Resolve(Pose, Edits.view);
        if (Edits.cameraId != null) Pose.Metadata.CameraSetupId = Edits.cameraId.Trim();
        var frames = Pose.Frames.GroupBy(f => f.FrameNumber).Where(g => g.Count() == 1).Select(g => g.Key).ToHashSet();
        foreach (var edit in Edits.joints)
        {
            if (edit == null || !frames.Contains(edit.frame) || !Enum.TryParse<LandmarkType>(edit.joint, true, out var joint) ||
                !Enum.IsDefined(joint) || !Inside(edit.x, edit.y, 1, 1, inclusive:true))
                throw new InvalidDataException("Joint edits require an existing frame, joint name and normalized X/Y in [0,1].");
            Pose.Metadata.JointCorrections[(edit.frame, joint)] = (edit.x, edit.y);
        }
        if (Edits.ball.Count > 0 && Track == null) throw new InvalidDataException("A ball track is required for ball corrections.");
        if (Track != null)
        {
            var tracked = Track.frames.ToDictionary(f => f.frameNumber);
            foreach (var edit in Edits.ball)
            {
                if (edit == null || !tracked.TryGetValue(edit.frame, out var point) || !Inside(edit.x, edit.y, Track.width, Track.height))
                    throw new InvalidDataException("Ball edits require an existing frame and coordinates inside the original image.");
                point.x = edit.x;
                point.y = edit.y;
                point.observation = "Manual";
                point.confidence = 0;
                point.reason = "Operator corrected coordinate. Excluded from direct detection and speed evidence.";
            }
            if (Edits.verifyBallIdentity) Track.ballIdentityVerified = true;
        }
        if (Edits.ground is { } g)
        {
            if (!Inside(g.x1, g.y1, Pose.Metadata.Width, Pose.Metadata.Height) ||
                !Inside(g.x2, g.y2, Pose.Metadata.Width, Pose.Metadata.Height) || !double.IsFinite(g.meters) || g.meters <= 0)
                throw new InvalidDataException("Distance reference needs positive meters and two points inside the original image.");
            double pixels = Math.Sqrt(Math.Pow(g.x2-g.x1,2)+Math.Pow(g.y2-g.y1,2));
            if (pixels < 5 || !double.IsFinite(g.meters/pixels)) throw new InvalidDataException("Reference points are too close or the scale is invalid.");
            GroundScale = g.meters/pixels;
        }
    }

    private static bool Inside(double x,double y,double w,double h,bool inclusive=false) =>
        x >= 0 && y >= 0 && (inclusive ? x <= w && y <= h : x < w && y < h);

    internal double? ProjectedStrideMeters(PitchAnalysis analysis, bool filtered)
    {
        if (!GroundScale.HasValue || Edits.ground?.sameLocalGroundScale != true ||
            Pose.Metadata.CameraView != "Side" || Pose.Metadata.CameraMotionOrTilt || Track?.cameraMotionDetected == true)
            return null;
        var value=(filtered?analysis.Filtered:analysis.Raw).Values[Metric.ProjectedStride].Value;
        int height=Pose.Metadata.ClockwiseRotationToUprightDegrees%180==0?Pose.Metadata.Height:Pose.Metadata.Width;
        double? meters=value*height*GroundScale;
        return meters.HasValue && double.IsFinite(meters.Value)?meters:null;
    }
}
