using System;
using System.Collections.Generic;
using System.Linq;

namespace PitchAnalyzer.Core.Dashboard
{
    public static class VideoSynchronization
    {
        public static List<SyncPlan> Build(DashboardSlot a, DashboardSlot b)
        {
            var plans = new List<SyncPlan> { Plan("Original", "원본 시간 기준", null, false) };
            foreach (var phase in new[] { "Start", "PeakLegLift", "FootPlant", "EstimatedRelease" }) plans.Add(Plan(phase, (phase=="Start"?"투구 시작":phase=="PeakLegLift"?"최대 레그킥":phase=="FootPlant"?"앞발 착지":"릴리스 추정") + " 기준", phase, false));
            plans.Add(Plan("Progress", "전체 투구 진행률 · 실제 시간 비교 아님", "Start", true));
            return plans;

            SyncPlan Plan(string id, string label, string? phase, bool progress)
            {
                var p = new SyncPlan { id = id, label = label, unit = progress ? "progress" : "s" };
                if (a.frames.Count < 2 || b.frames.Count < 2) { p.reason = "양쪽 영상의 유효 원본 타임스탬프가 필요합니다."; return p; }
                double anchorA = 0, anchorB = 0, durationA = 1, durationB = 1;
                if (phase != null)
                {
                    var ea = a.events.FirstOrDefault(e => e.phase == phase); var eb = b.events.FirstOrDefault(e => e.phase == phase);
                    if (ea?.playbackTime == null || eb?.playbackTime == null)
                    { p.reason = "양쪽 " + phase + " 이벤트가 필요합니다. 누락 프레임을 대체하지 않습니다."; return p; }
                    anchorA = ea!.playbackTime!.Value; anchorB = eb!.playbackTime!.Value;
                }
                if (progress)
                {
                    var endA = a.events.FirstOrDefault(e => e.phase == "End"); var endB = b.events.FirstOrDefault(e => e.phase == "End");
                    if (endA?.playbackTime == null || endB?.playbackTime == null || endA.playbackTime <= anchorA || endB.playbackTime <= anchorB)
                    { p.reason = "양쪽 투구 시작과 종료가 필요합니다."; return p; }
                    durationA = endA.playbackTime.Value-anchorA; durationB = endB.playbackTime.Value-anchorB;
                    p.minimum = 0; p.maximum = 1; p.rateMultiplierB = durationB/durationA; p.positionPerPlaybackSecond = 1/durationA;
                }
                else
                {
                    p.minimum = Math.Max(a.frames[0].playbackTime-anchorA, b.frames[0].playbackTime-anchorB);
                    p.maximum = Math.Min(a.frames[a.frames.Count-1].playbackTime-anchorA, b.frames[b.frames.Count-1].playbackTime-anchorB);
                }
                if (!(p.maximum > p.minimum)) { p.reason = "겹치는 재생 구간이 없습니다."; return p; }
                p.enabled = true;
                for (int i = 0; i <= 200; i++)
                {
                    double position = p.minimum+(p.maximum-p.minimum)*i/200;
                    var fa = Nearest(a.frames, anchorA+position*(progress ? durationA : 1));
                    var fb = Nearest(b.frames, anchorB+position*(progress ? durationB : 1));
                    p.samples.Add(new SyncSample { position = position, frameA = fa?.frame, frameB = fb?.frame, timeA = fa?.playbackTime, timeB = fb?.playbackTime });
                }
                return p;
            }
        }
        public static FrameStamp? Nearest(IReadOnlyList<FrameStamp> frames, double time)
        {
            if (frames.Count == 0 || double.IsNaN(time) || double.IsInfinity(time) || time < frames[0].playbackTime-1e-8 || time > frames[frames.Count-1].playbackTime+1e-8) return null;
            int low = 0, high = frames.Count-1;
            while (low < high) { int middle = (low+high)/2; if (frames[middle].playbackTime < time) low = middle+1; else high = middle; }
            return low > 0 && Math.Abs(frames[low-1].playbackTime-time) <= Math.Abs(frames[low].playbackTime-time) ? frames[low-1] : frames[low];
        }
    }
}
