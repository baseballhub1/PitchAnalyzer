using System.Collections.Generic;

namespace PitchAnalyzer.Core.Dashboard
{
    public sealed class CoachingReport
    {
        public CoachingSlot a = new CoachingSlot(), b = new CoachingSlot();
        public bool targetB, samePitcher;
        public string summary = "", comparisonBasis = "", overlayReason = "";
        public bool overlayAllowed, videoOverlayAllowed;
        public List<CoachingFinding> comparisons = new List<CoachingFinding>(), candidates = new List<CoachingFinding>();
        public List<string> limitations = new List<string>();
        public CoachingFinding? largestFrameDifference;
    }

    public sealed class CoachingSlot
    {
        public string hand = "";
        public int rotation;
        public bool sourceMirrored;
        public double? anchorX, anchorY, bodyScale;
        public double aspect;
        public int? releaseFrame;
        public List<CoachingPhase> phases = new List<CoachingPhase>();
        public List<CoachingFinding> findings = new List<CoachingFinding>();
        public List<CoachingFrame> frames = new List<CoachingFrame>();
    }

    public sealed class CoachingPhase
    {
        public string id = "", label = "", basis = "", reason = "", observation = "";
        public int? startFrame, endFrame;
        public double? duration, evidence;
        public List<CoachingFeature> features = new List<CoachingFeature>();
    }

    public sealed class CoachingFeature
    {
        public string id = "", label = "", unit = "", basis = "", state = "Unavailable", reason = "";
        public int? firstFrame, lastFrame, peakFrame;
        public double? first, last, peak, change, evidence, coverage;
    }

    public sealed class CoachingFinding
    {
        public string id = "", label = "", observation = "", basis = "", rule = "", review = "", unit = "", state = "Unavailable";
        public string? joint;
        public int? frameA, frameB, referenceFrameA, referenceFrameB;
        public double? valueA, valueB, difference, evidence, referenceA, referenceB;
    }

    public sealed class CoachingFrame
    {
        public int frame;
        public double playbackTime;
        public List<CoachingPoint> points = new List<CoachingPoint>();
        public double? elbow, frontKnee, shoulder, torso;
    }

    public sealed class CoachingPoint
    {
        public int joint;
        public double x, y;
        public string state = "Observed";
    }
}
