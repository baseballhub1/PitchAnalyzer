using System;
using PitchAnalyzer.Core.Models;
using PitchAnalyzer.Core.Utilities;

namespace PitchAnalyzer.Core.Analysis
{
    internal sealed class MediaPipeEventSearch
    {
        private readonly Frame[] frames;
        private readonly PitchJoints joints;
        private readonly AnalysisSettings settings;

        internal MediaPipeEventSearch(Frame[] frames, PitchJoints joints, AnalysisSettings settings)
        {
            this.frames = frames;
            this.joints = joints;
            this.settings = settings;
        }

        internal (Frame?, double?) Start(Frame? reference)
        {
            int first = 0;
            double duration = 0;
            bool rested = false;
            for (int i = 1; i < frames.Length; i++)
            {
                if (frames[i].Number <= reference?.Number) continue;
                double? dt = TimingAnalyzer.Step(frames, i, settings);
                bool ankle = Motion(i, joints.FrontAnkle, out var foot);
                bool knee = Motion(i, joints.FrontKnee, out var leg);
                bool hip = HipMotion(i, out var body);
                bool wrist = Motion(i, joints.Wrist, out var arm);
                double threshold = .25 * (dt ?? 0);
                bool active = dt.HasValue && ((ankle && -foot.Y > threshold) || (knee && -leg.Y > threshold) ||
                    (ankle && Math.Abs(foot.X) > .16 * dt.Value && wrist && arm.Length > .04 * dt.Value) ||
                    (hip && Math.Abs(body.X) > threshold && wrist && arm.Length > 2 * threshold));
                if (!active)
                {
                    // Missing observations and already-moving cropped clips do not establish a ready pose.
                    if (!dt.HasValue) rested = false;
                    else if ((ankle || knee || hip) && (!ankle || foot.Length / dt.Value < .25) &&
                        (!knee || leg.Length / dt.Value < .25) && (!hip || body.Length / dt.Value < .25)) rested = true;
                    duration = 0;
                    continue;
                }
                if (duration == 0) first = i;
                duration += dt!.Value;
                if (rested && i > first && duration >= settings.MinimumStartMotionSeconds)
                    return (frames[first], .55);
            }
            return default;
        }

        internal (Frame?, double?) Peak(Frame? start, Frame? reference)
        {
            Frame? peak = null;
            double lowest = double.PositiveInfinity;
            double minimum = reference != null && reference.Points.TryGetValue(joints.FrontKnee, out var baseline)
                ? baseline.Y - settings.MinimumPeakLift * .5 : double.PositiveInfinity;
            bool rising = false;
            for (int i = 1; i < frames.Length; i++)
            {
                if (frames[i].Number <= start?.Number) continue;
                var dt = TimingAnalyzer.Step(frames, i, settings);
                if (!dt.HasValue || !Motion(i, joints.FrontKnee, out var step))
                { rising = false; peak = null; lowest = double.PositiveInfinity; continue; }
                var knee = frames[i].Points[joints.FrontKnee];
                if (step.Y / dt.Value < -.24) rising = true;
                if (!rising) continue;
                if (peak != null && knee.Y - lowest >= settings.StartLift) return (peak, .55);
                if (knee.Y < lowest && knee.Y < minimum) { peak = frames[i]; lowest = knee.Y; }
            }
            return default;
        }

        internal (Frame?, double?) Plant(Frame? after)
        {
            double descent = 0;
            for (int i = 1; i < frames.Length; i++)
            {
                var frame = frames[i];
                if (frame.Number <= after?.Number) continue;
                double? dt = TimingAnalyzer.Step(frames, i, settings);
                if (!dt.HasValue || !Motion(i, joints.FrontAnkle, out var ankle) ||
                    !frame.Points.TryGetValue(joints.RearAnkle, out var rear))
                { descent = 0; continue; }
                var front = frame.Points[joints.FrontAnkle];
                if (ankle.Y > .04 * dt.Value) { descent += ankle.Y; continue; }
                bool contact = ContactIsStable(i, dt.Value);
                if (descent >= .015 && contact && Math.Abs(front.X - rear.X) >= settings.PlantMinimumSeparation &&
                    Math.Abs(ankle.Y) / dt.Value <= settings.PlantMaximumVerticalSpeed && HipMotion(i, out var hip) &&
                    Math.Abs(hip.X) / dt.Value >= .04)
                    return (frame, .55);
                if (ankle.Y < 0 || !contact) descent = 0;
            }
            return default;
        }

        private bool ContactIsStable(int i, double dt)
        {
            bool heel = Motion(i, joints.Right ? LandmarkType.LeftHeel : LandmarkType.RightHeel, out var heelStep);
            bool toe = Motion(i, joints.Right ? LandmarkType.LeftFootIndex : LandmarkType.RightFootIndex, out var toeStep);
            return heel && Math.Abs(heelStep.Y) <= dt * settings.PlantMaximumVerticalSpeed ||
                toe && Math.Abs(toeStep.Y) <= dt * settings.PlantMaximumVerticalSpeed;
        }

        internal (Frame?, double?) Release(Frame? plant, Frame? start)
        {
            Frame? best = null;
            double score = 0;
            double runnerUp = 0;
            for (int i = 2; i < frames.Length; i++)
            {
                var f = frames[i];
                var dt = TimingAnalyzer.Step(frames, i, settings);
                var prior = TimingAnalyzer.Step(frames, i - 1, settings);
                if (!dt.HasValue || !prior.HasValue || f.Number <= (plant ?? start)?.Number ||
                    plant != null && (!f.Time.HasValue || f.Time - plant.Time > settings.ReleaseWindowSeconds) ||
                    !Motion(i, joints.Wrist, out var wrist) || !Motion(i - 1, joints.Wrist, out var previous) ||
                    !f.Points.TryGetValue(joints.Wrist, out var hand) ||
                    !f.Points.TryGetValue(joints.Shoulder, out var shoulder) || f.Interpolated.Contains(joints.Shoulder)) continue;
                if (plant == null && !LowerBodyEvidence(i)) continue;
                double direction = Direction(plant ?? f);
                if (direction == 0 || (hand.X - shoulder.X) * direction < .018) continue;
                var extension = AngleAnalyzer.Joint(f, joints.Shoulder, joints.Elbow, joints.Wrist);
                if (extension.Value == null || extension.Value < settings.ReleaseMinimumElbowAngle) continue;
                double speed = wrist.Length / dt.Value;
                double forward = wrist.X * direction / Math.Max(wrist.Length, 1e-9);
                if (speed < settings.ReleaseMinimumSpeed || forward < settings.ReleaseMinimumForwardFraction ||
                    previous.X * direction / prior.Value < settings.ReleaseMinimumSpeed * .25) continue;
                var precedingAngle = AngleAnalyzer.Joint(frames[i - 1], joints.Shoulder, joints.Elbow, joints.Wrist).Value;
                double precedingSpeed = previous.Length / prior.Value;
                double timingEvidence = Math.Max(0, Math.Min(3, speed - precedingSpeed)) * .08;
                if (i + 1 < frames.Length && TimingAnalyzer.Step(frames, i + 1, settings) is double nextDt &&
                    Motion(i + 1, joints.Wrist, out var next))
                    timingEvidence += Math.Max(0, Math.Min(3, speed - next.Length / nextDt)) * .15;
                double value = Math.Min(speed, 3) * forward + extension.Value.Value / 180 + timingEvidence +
                    (precedingAngle.HasValue ? Math.Max(0, extension.Value.Value - precedingAngle.Value) / 90 : 0);
                if (value <= score) { runnerUp = Math.Max(runnerUp, value); continue; }
                runnerUp = score;
                best = f;
                score = value;
            }
            // Similar candidates lower the evidence score; this is not an accuracy probability.
            double margin = score <= 0 ? 0 : (score - runnerUp) / score;
            return best == null ? default : (best, plant == null ? .45 : .45 + .23 * Math.Min(1, margin / .15));
        }

        private bool LowerBodyEvidence(int i)
        {
            var now = frames[i];
            if (!now.Time.HasValue || Direction(now) == 0 ||
                !PoseContinuity.Pair(now, LandmarkType.LeftHip, LandmarkType.RightHip, out var hip)) return false;
            for (int j = i - 1; j >= 0; j--)
            {
                var earlier = frames[j];
                if (!earlier.Time.HasValue || now.Time - earlier.Time > .35 || frames[j + 1].Rejected) break;
                if (PoseContinuity.Pair(earlier, LandmarkType.LeftHip, LandmarkType.RightHip, out var point) &&
                    (hip.X - point.X) * Direction(now) >= .035) return true;
            }
            return false;
        }

        private double Direction(Frame f) => f.Points.TryGetValue(joints.FrontAnkle, out var a) &&
            f.Points.TryGetValue(joints.RearAnkle, out var b) && Math.Abs(a.X - b.X) >= settings.PlantMinimumSeparation
            ? Math.Sign(a.X - b.X) : 0;

        private bool Motion(int i, LandmarkType id, out Point delta)
        {
            delta = default;
            if (!frames[i].Points.TryGetValue(id, out var current) ||
                !frames[i - 1].Points.TryGetValue(id, out var previous)) return false;
            delta = current - previous;
            return true;
        }

        private bool HipMotion(int i, out Point delta)
        {
            delta = default;
            if (!PoseContinuity.Pair(frames[i], LandmarkType.LeftHip, LandmarkType.RightHip, out var a) ||
                !PoseContinuity.Pair(frames[i - 1], LandmarkType.LeftHip, LandmarkType.RightHip, out var b)) return false;
            delta = a - b;
            return true;
        }
    }
}
