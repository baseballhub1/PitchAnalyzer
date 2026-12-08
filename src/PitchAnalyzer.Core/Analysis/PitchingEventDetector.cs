using System;
using System.Collections.Generic;
using System.Linq;
using PitchAnalyzer.Core.Models;
using PitchAnalyzer.Core.Utilities;

namespace PitchAnalyzer.Core.Analysis
{
    internal sealed class PitchingEventDetector
    {
        private readonly Frame[] frames;
        private readonly PitchJoints joints;
        private readonly AnalysisSettings settings;

        internal PitchingEventDetector(Frame[] frames, PitchJoints joints, AnalysisSettings settings)
        { this.frames = frames; this.joints = joints; this.settings = settings; }

        internal Dictionary<PitchingPhase, PitchingEvent> Detect(Frame? reference,
            IReadOnlyDictionary<PitchingPhase, int>? manualFrames, bool mediaPipe)
        {
            var events = new Dictionary<PitchingPhase, PitchingEvent>();
            int last = -1;
            double? lastTime = null;
            bool hasBaseline = reference != null && reference.Points.ContainsKey(joints.FrontAnkle);
            Point baseline = hasBaseline ? reference!.Points[joints.FrontAnkle] : default;
            var search = new MediaPipeEventSearch(frames, joints, settings);
            Frame? start = Select(PitchingPhase.Start, mediaPipe ? search.Start(reference) : hasBaseline ? Start(reference!, baseline) : default,
                "Standing ankle reference or initial lift unavailable.");
            Frame? peak = Select(PitchingPhase.PeakLegLift, mediaPipe ? search.Peak(start, reference) : start != null && hasBaseline ? Peak(start, baseline) : default,
                "No qualifying peak after start.");
            Frame? plant = Select(PitchingPhase.FootPlant, mediaPipe ? search.Plant(peak ?? start) : peak != null && hasBaseline ? Plant(peak, baseline) : default,
                "No stable, separated front ankle near its standing level.");
            Frame? release = Select(PitchingPhase.EstimatedRelease, mediaPipe ? search.Release(plant, start) : plant != null ? ReleasePointAnalyzer.Find(frames, plant, joints, settings) : default,
                "No qualifying wrist motion and elbow extension after foot plant.");
            Frame? follow = Select(PitchingPhase.FollowThrough, release != null ? Follow(release) : default,
                "No qualifying wrist drop after estimated release.");
            Select(PitchingPhase.End, follow != null ? End(follow, mediaPipe) : default, "No sustained ankle and wrist stability after follow-through.");
            return events;

            Frame? Select(PitchingPhase phase, (Frame? frame, double? confidence) candidate, string reason)
            {
                bool manual = false;
                Frame? frame = candidate.frame;
                if (manualFrames != null && manualFrames.TryGetValue(phase, out int number))
                {
                    manual = true;
                    frame = Array.Find(frames, f => f.Number == number);
                    reason = "Manual frame does not exist.";
                }

                if (frame != null && (frame.Number <= last || (lastTime.HasValue && frame.Time.HasValue && frame.Time <= lastTime)))
                {
                    frame = null;
                    reason = "Frame violates pitching phase order.";
                }
                if (!manual && frame != null && manualFrames != null &&
                    manualFrames.Any(entry => (int)entry.Key > (int)phase && entry.Key <= PitchingPhase.End && entry.Value <= frame.Number &&
                        Array.Exists(frames, f => f.Number == entry.Value)))
                {
                    frame = null;
                    reason = "Automatic frame conflicts with a later manual phase.";
                }

                if (frame != null)
                {
                    last = frame.Number;
                    if (frame.Time.HasValue) lastTime = frame.Time;
                }
                events.Add(phase, new PitchingEvent(phase, frame?.Number, frame?.Time,
                    frame == null || manual ? null : candidate.confidence, manual, frame == null ? reason : null));
                return frame;
            }
        }

        private (Frame?, double?) Start(Frame reference, Point baseline)
        {
            for (int i = 1; i < frames.Length; i++)
            {
                if (frames[i].Number <= reference.Number || !TimingAnalyzer.Step(frames, i, settings).HasValue ||
                    !frames[i].Points.TryGetValue(joints.FrontAnkle, out var current) ||
                    !frames[i - 1].Points.TryGetValue(joints.FrontAnkle, out var previous)) continue;
                if (baseline.Y - current.Y >= settings.StartLift && baseline.Y - previous.Y < settings.StartLift)
                    return (frames[i], Math.Min(baseline.Confidence, Math.Min(current.Confidence, previous.Confidence)));
            }
            return (null, null);
        }

        private (Frame?, double?) Peak(Frame start, Point baseline)
        {
            Frame? best = null;
            double maxLift = double.NegativeInfinity;
            double? confidence = null;
            bool descending = false;
            foreach (var frame in frames)
            {
                if (frame.Number < start.Number || !frame.Points.TryGetValue(joints.FrontAnkle, out var ankle)) continue;
                double lift = baseline.Y - ankle.Y;
                if (best != null && lift < maxLift - settings.StartLift) descending = true;
                if (descending) break;
                if (frame.Number == start.Number || lift < settings.MinimumPeakLift || lift <= maxLift) continue;
                best = frame;
                maxLift = lift;
                confidence = Math.Min(ankle.Confidence, baseline.Confidence);
            }
            return descending ? (best, confidence) : (null, null);
        }

        private (Frame?, double?) Plant(Frame peak, Point baseline)
        {
            for (int i = 1; i < frames.Length; i++)
            {
                Frame frame = frames[i];
                double? dt = TimingAnalyzer.Step(frames, i, settings);
                if (frame.Number <= peak.Number || !dt.HasValue ||
                    !frame.Points.TryGetValue(joints.FrontAnkle, out var front) ||
                    !frames[i - 1].Points.TryGetValue(joints.FrontAnkle, out var previous) ||
                    !frame.Points.TryGetValue(joints.RearAnkle, out var rear)) continue;

                if (Math.Abs(front.Y - baseline.Y) <= settings.PlantGroundTolerance &&
                    Math.Abs(front.X - rear.X) >= settings.PlantMinimumSeparation &&
                    Math.Abs(front.Y - previous.Y) / dt.Value <= settings.PlantMaximumVerticalSpeed)
                    return (frame, Math.Min(baseline.Confidence, Math.Min((front - rear).Confidence, previous.Confidence)));
            }
            return (null, null);
        }

        private (Frame?, double?) Follow(Frame release)
        {
            if (!release.Points.TryGetValue(joints.Wrist, out var wrist)) return (null, null);
            int index = Array.FindIndex(frames, f => f.Number == release.Number);
            for (int i = index + 1; i < frames.Length; i++)
            {
                var frame = frames[i];
                if (!TimingAnalyzer.Step(frames, i, settings).HasValue || !frame.Points.ContainsKey(joints.Wrist)) break;
                if (frame.Number > release.Number && frame.Points.TryGetValue(joints.Wrist, out var later) &&
                    later.Y - wrist.Y >= settings.FollowThroughDrop)
                    return (frame, Math.Min(wrist.Confidence, later.Confidence));
            }
            return (null, null);
        }

        private (Frame?, double?) End(Frame follow, bool mediaPipe)
        {
            double still = 0;
            double confidence = 1;
            for (int i = 1; i < frames.Length; i++)
            {
                if (frames[i - 1].Number < follow.Number) continue;
                double? dt = TimingAnalyzer.Step(frames, i, settings);
                if (dt.HasValue && Slow(joints.FrontAnkle, i, dt.Value, out var ankle) &&
                    Slow(joints.Wrist, i, dt.Value, out var wrist) && (!mediaPipe || UpperBodySettled(i, dt.Value)))
                {
                    still += dt.Value;
                    confidence = Math.Min(confidence, Math.Min(ankle, wrist));
                    if (still >= settings.EndStillSeconds) return (frames[i], confidence);
                }
                else { still = 0; confidence = 1; }
            }
            return (null, null);
        }

        private bool UpperBodySettled(int i, double dt)
        {
            return PoseContinuity.Pair(frames[i - 1], LandmarkType.LeftShoulder, LandmarkType.RightShoulder, out var before) &&
                PoseContinuity.Pair(frames[i], LandmarkType.LeftShoulder, LandmarkType.RightShoulder, out var after) &&
                (after - before).Length / dt <= settings.EndMaximumSpeed;
        }

        private bool Slow(LandmarkType joint, int i, double dt, out double confidence)
        {
            confidence = 0;
            if (!frames[i].Points.TryGetValue(joint, out var current) ||
                !frames[i - 1].Points.TryGetValue(joint, out var previous)) return false;
            Point motion = current - previous;
            confidence = motion.Confidence;
            return motion.Length / dt <= settings.EndMaximumSpeed;
        }
    }
}
