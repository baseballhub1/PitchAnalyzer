using System;
using System.Collections.Generic;
using System.Linq;
using PitchAnalyzer.Core.BallTracking;
using PitchAnalyzer.Core.Models;
using PitchAnalyzer.Core.Utilities;

namespace PitchAnalyzer.Core.Dashboard
{
    public sealed class CaptureQuality
    {
        public string cameraView = "Unknown", handEvidence = "", calibration = "", overall = "";
        public double? jointDetection, ballDetection, ballTracking, validFrames, poseInterpolated, ballInterpolated, releaseEvidence;
        public double? nominalFps, timestampFps, cameraMotionCoverage, groundReferenceMetersPerPixel, projectedStrideMeters;
        public bool irregularTiming, cameraMotionDetected;
        public List<string> warnings = new List<string>();
    }

    public static class CaptureAssessment
    {
        public static void Resolve(PoseVideo video, string? viewOverride)
        {
            var m = video.Metadata;
            var frames = video.Frames.Where(f => f.TimestampSeconds.HasValue && BallTrackJson.Finite(f.TimestampSeconds.Value))
                .OrderBy(f => f.TimestampSeconds).ToArray();
            if (m.ThrowingHand == ThrowingHand.Unspecified && m.Width > 0 && m.Height > 0)
            {
                double left = Motion(LandmarkType.LeftWrist, LandmarkType.LeftShoulder);
                double right = Motion(LandmarkType.RightWrist, LandmarkType.RightShoulder);
                if (Math.Max(left, right) > .18 && Math.Max(left, right) > 1.55*Math.Min(left, right) && Math.Min(left, right) > 0)
                {
                    m.ThrowingHand = left > right ? ThrowingHand.Left : ThrowingHand.Right;
                    m.HandEvidence = "Estimated from asymmetric wrist motion relative to the shoulder.";
                }
            }
            m.HandEvidence ??= m.ThrowingHand == ThrowingHand.Unspecified ? "Unresolved. Select the throwing hand." : "Supplied by input or operator.";
            string? view = m.CameraView;
            bool knownView = view == "Front" || view == "Rear" || view == "Side" || view == "Oblique" || view == "Unknown";
            m.CameraView = viewOverride ?? (knownView ? view : Classify());

            double Motion(LandmarkType wrist, LandmarkType shoulder)
            {
                var speeds = new List<double>();
                Point? previous = null;
                double time = 0;
                foreach (var f in frames)
                {
                    var w = At(f, wrist); var s = At(f, shoulder);
                    var current = w == null || s == null ? (Point?)null :
                        new Point((w.X-s.X)*m.Width/m.Height, w.Y-s.Y, 1);
                    double elapsed = f.TimestampSeconds!.Value-time;
                    if (current.HasValue && previous.HasValue && elapsed >= .002 && elapsed <= .09)
                        speeds.Add((current.Value-previous.Value).Length/elapsed);
                    previous = current;
                    time = f.TimestampSeconds.Value;
                }
                return speeds.Count < 5 ? 0 : speeds.OrderBy(x => x).ElementAt((int)((speeds.Count-1)*.85));
            }

            string Classify()
            {
                if (!CoordinateNormalizer.Valid(m) || frames.Length < 8) return "Unknown";
                // The opening stance varies. Use a late window and abstain on weak or mixed evidence.
                var votes = new List<string>();
                foreach (var f in frames.Skip(frames.Length*2/3))
                {
                    var l = At(f, LandmarkType.LeftShoulder); var r = At(f, LandmarkType.RightShoulder);
                    var lh = At(f, LandmarkType.LeftHip); var rh = At(f, LandmarkType.RightHip);
                    if (l == null || r == null || lh == null || rh == null) continue;
                    Point P(PoseLandmark p) => CoordinateNormalizer.Normalize(p.X, p.Y, m, 1);
                    double torso = (Point.Midpoint(P(l), P(r))-Point.Midpoint(P(lh), P(rh))).Length;
                    if (torso < .035) continue;
                    double shoulderRatio = Math.Abs(P(l).X-P(r).X)/torso;
                    if (shoulderRatio < .40) votes.Add("Side");
                    else if (shoulderRatio < .72) votes.Add("Oblique");
                    else if (At(f, LandmarkType.Nose) != null && At(f, LandmarkType.LeftEye) != null &&
                        At(f, LandmarkType.RightEye) != null) votes.Add("Front");
                    else if (At(f, LandmarkType.LeftEar) != null && At(f, LandmarkType.RightEar) != null &&
                        f.ImageLandmarks.Any(p => p.Type == LandmarkType.Nose && p.Visibility < .25)) votes.Add("Rear");
                }
                var best = votes.GroupBy(v => v).OrderByDescending(g => g.Count()).FirstOrDefault();
                return best != null && best.Count() >= Math.Max(3, (frames.Length-frames.Length*2/3)*.65) ? best.Key : "Unknown";
            }
        }

        private static PoseLandmark? At(PoseFrame frame, LandmarkType type) => frame.ImageLandmarks
            .Where(p => p.Type == type && ConfidenceValidator.Usable(p, .55))
            .OrderByDescending(ConfidenceValidator.Score).FirstOrDefault();

        internal static CaptureQuality Quality(PoseVideo video, PitchAnalysis pose, DashboardSlot slot,
            BallTrackDocument? track, BallAnalysis ball, bool filtered)
        {
            var q = new CaptureQuality { cameraView = video.Metadata.CameraView ?? "Unknown", handEvidence = video.Metadata.HandEvidence ?? "",
                releaseEvidence = ball.Release.confidence ?? slot.events.FirstOrDefault(e => e.phase == "EstimatedRelease")?.confidence,
                nominalFps = video.Metadata.Fps > 0 && BallTrackJson.Finite(video.Metadata.Fps) ? video.Metadata.Fps : (double?)null,
                cameraMotionDetected = track?.cameraMotionDetected == true || video.Metadata.CameraMotionOrTilt,
                cameraMotionCoverage = track?.cameraMotionCoverage,
                calibration = track == null ? "No ball track." : SpeedEstimator.CalibrationFailure(track) ?? "Conditional calibration accepted." };
            var timed = slot.frames.Select(f => f.frame).ToHashSet();
            var usable = video.Frames.Count(f => timed.Contains(f.FrameNumber) &&
                f.ImageLandmarks.Where(p => ConfidenceValidator.Usable(p, .55)).Select(p => p.Type).Distinct().Count() >= 8);
            if (pose.JointQuality.Count > 0) q.jointDetection = pose.JointQuality.Average(j => j.DetectionRate);
            if (video.Frames.Count > 0)
            {
                q.validFrames = Math.Min(usable, slot.frames.Count)/(double)video.Frames.Count;
                q.poseInterpolated = filtered ? pose.Interpolated.Select(p => p.frame).Distinct().Count()/(double)video.Frames.Count : 0;
            }
            if (track != null)
            {
                q.ballDetection = ball.Values[BallMetric.DetectionRate].Value/100;
                q.ballTracking = ball.Values[BallMetric.TrackingSuccessRate].Value/100;
                if (track.frames.Count > 0) q.ballInterpolated = track.frames.Count(f => f.observation == "Interpolated")/(double)track.frames.Count;
            }
            var steps = slot.frames.Zip(slot.frames.Skip(1), (a,b) => b.playbackTime-a.playbackTime).OrderBy(t => t).ToArray();
            if (steps.Length > 0)
            {
                double median = steps[steps.Length/2];
                if (BallTrackJson.Finite(1/median)) q.timestampFps = 1/median;
                q.irregularTiming = steps.Any(t => Math.Abs(t-median) > Math.Max(.0005, median*.05));
            }
            if (q.irregularTiming) q.warnings.Add("Irregular presentation timestamps. Timing uses the frame clock.");
            if (q.cameraMotionDetected) q.warnings.Add("Camera motion detected or declared. Translation correction cannot remove parallax and rotation.");
            if (q.cameraView == "Unknown") q.warnings.Add("Camera view unresolved. Projected A/B differences require matching view and setup.");
            if (q.validFrames == null || q.validFrames < .7) q.warnings.Add("Limited frames contain usable pose and timing evidence.");
            if (q.ballDetection < .5) q.warnings.Add("Few direct ball observations.");
            if (!q.releaseEvidence.HasValue || q.releaseEvidence < .65) q.warnings.Add("Release evidence is limited.");
            q.overall = q.validFrames == null || q.validFrames == 0 ? "Unavailable" : q.warnings.Count > 0 ? "Review" : "Usable evidence";
            return q;
        }
    }
}
