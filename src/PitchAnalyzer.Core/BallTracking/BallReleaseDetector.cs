using System;
using System.Linq;
using PitchAnalyzer.Core.Models;

namespace PitchAnalyzer.Core.BallTracking
{
    internal static class BallReleaseDetector
    {
        internal static BallReleaseResult Find(BallTrackDocument track, PoseVideo? pose, PitchAnalysis? posture, BallReleaseOptions options)
        {
            if (options.manualFrame.HasValue)
            {
                var selected = track.frames.FirstOrDefault(f => f.frameNumber == options.manualFrame.Value);
                return selected == null ? new BallReleaseResult { reason = "Manual release frame is absent." } :
                    new BallReleaseResult { status = "Manual", frame = selected.frameNumber,
                        timestampSeconds = Time(track, selected), confidence = .7, reason = "Operator supplied frame; not an observed exact separation instant." };
            }
            string reason = "Ball identity, aligned wrist observations or separation evidence unavailable.";
            if (pose != null && options.alignmentConfirmed && track.ballIdentityVerified &&
                pose.Metadata.Width == track.width && pose.Metadata.Height == track.height &&
                (pose.Metadata.ThrowingHand == ThrowingHand.Left || pose.Metadata.ThrowingHand == ThrowingHand.Right) &&
                BallTrackJson.Finite(options.poseTimeOffsetSeconds) && options.nearWristPixels > 0 &&
                options.separatedWristPixels > options.nearWristPixels)
            {
                var wrist = pose.Metadata.ThrowingHand == ThrowingHand.Right ? LandmarkType.RightWrist : LandmarkType.LeftWrist;
                var poseByNumber = pose.Frames.GroupBy(p => p.FrameNumber).Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.Single());
                var distances = track.frames.Select(f =>
                {
                    poseByNumber.TryGetValue(f.frameNumber, out var frame);
                    if (frame != null && (!frame.TimestampSeconds.HasValue ||
                        Math.Abs(frame.TimestampSeconds.Value - (f.timestampSeconds + track.timestampOriginSeconds + options.poseTimeOffsetSeconds)) >= .002)) frame = null;
                    var point = frame?.ImageLandmarks.Where(p => p.Type == wrist &&
                        BallTrackJson.Finite(p.X) && BallTrackJson.Finite(p.Y) && p.X >= 0 && p.X <= 1 && p.Y >= 0 && p.Y <= 1 &&
                        p.Visibility >= .5 && p.Visibility <= 1 && (!p.Presence.HasValue || p.Presence >= .5 && p.Presence <= 1))
                        .OrderByDescending(p => p.Visibility).FirstOrDefault();
                    if (frame != null && pose.Metadata.JointCorrections.TryGetValue((frame.FrameNumber, wrist), out var correction) &&
                        correction.x >= 0 && correction.x <= 1 && correction.y >= 0 && correction.y <= 1)
                        point = new PoseLandmark { Type = wrist, X = correction.x, Y = correction.y, Visibility = .7, Presence = .7 };
                    return (frame: f, distance: point == null || f.observation != "Detected" ? (double?)null :
                        Distance(f.x!.Value - point.X * track.width, f.y!.Value - point.Y * track.height),
                        confidence: point == null ? 0 : Math.Min(point.Visibility, point.Presence ?? point.Visibility));
                }).ToArray();
                int lastNear = -1;
                for (int i = 1; i + 1 < distances.Length; i++)
                {
                    var a = distances[i - 1]; var b = distances[i]; var c = distances[i + 1];
                    double dt = Time(track, b.frame) - Time(track, a.frame);
                    if (a.distance.HasValue && a.distance <= options.nearWristPixels) lastNear = i-1;
                    if (options.allowOccludedBracket && !a.distance.HasValue && lastNear >= 0 && i-lastNear <= 3 &&
                        b.distance >= options.separatedWristPixels && c.distance > b.distance &&
                        c.frame.frameNumber == b.frame.frameNumber+1 && b.frame.frameNumber-distances[lastNear].frame.frameNumber == i-lastNear &&
                        Time(track, c.frame)-Time(track,b.frame) <= .05)
                    {
                        var near = distances[lastNear];
                        double from = Time(track,near.frame), to = Time(track,b.frame);
                        if (to-from <= .09 && Distance(b.frame.x!.Value-near.frame.x!.Value,b.frame.y!.Value-near.frame.y!.Value)/(to-from) >= 50)
                            return new BallReleaseResult { status = "BallTrackBasedEstimate", frame = b.frame.frameNumber,
                                timestampSeconds = to, bracketStartSeconds = from, bracketEndSeconds = to,
                                confidence = Math.Min(.55, Math.Min(near.frame.confidence, Math.Min(b.frame.confidence,c.frame.confidence))),
                                reason = "Observed near-wrist and departing ball bracket a short occlusion. Timestamp is the first observed separated frame." };
                    }
                    if (!a.distance.HasValue || !b.distance.HasValue || b.frame.frameNumber != a.frame.frameNumber+1 || dt <= 0 || dt > .05)
                    { if (!options.allowOccludedBracket) lastNear = -1; continue; }
                    if (!a.distance.HasValue || !b.distance.HasValue || !c.distance.HasValue ||
                        b.frame.frameNumber != a.frame.frameNumber + 1 || c.frame.frameNumber != b.frame.frameNumber + 1 ||
                        dt <= 0 || dt > .05 || Time(track, c.frame) - Time(track, b.frame) > .05 ||
                        lastNear < 0 || Time(track, b.frame)-Time(track, distances[lastNear].frame) > .05 ||
                        b.distance <= a.distance || b.distance < options.separatedWristPixels ||
                        c.distance <= b.distance ||
                        Distance(b.frame.x!.Value - a.frame.x!.Value, b.frame.y!.Value - a.frame.y!.Value) / dt < 50)
                        continue;
                    return new BallReleaseResult { status = "BallTrackBasedEstimate", frame = b.frame.frameNumber,
                        timestampSeconds = Time(track, b.frame), bracketStartSeconds = Time(track, distances[lastNear].frame), bracketEndSeconds = Time(track, b.frame),
                        confidence = Math.Min(.85, Math.Min(a.frame.confidence, Math.Min(b.frame.confidence, Math.Min(c.frame.confidence,
                            Math.Min(a.confidence, Math.Min(b.confidence, c.confidence)))))),
                        reason = "First observed separation bracket; detachment may occur between frames. Not the exact release instant." };
                }
            }
            if (posture != null && posture.Raw.Events.TryGetValue(PitchingPhase.EstimatedRelease, out var e) && e.Success)
                return new BallReleaseResult { status = "PoseBasedEstimate", frame = e.FrameNumber, timestampSeconds = e.TimestampSeconds,
                    confidence = e.Confidence, reason = reason + " Using posture estimate only." };
            return new BallReleaseResult { reason = reason };
        }
        internal static double Time(BallTrackDocument d, BallFrame f) => f.timestampSeconds * d.captureSecondsPerPlaybackSecond;
        internal static double Distance(double x, double y) => Math.Sqrt(x * x + y * y);
    }
}
