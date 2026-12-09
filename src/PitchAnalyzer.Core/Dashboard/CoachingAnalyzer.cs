using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using PitchAnalyzer.Core.Models;

namespace PitchAnalyzer.Core.Dashboard
{
    public static class CoachingAnalyzer
    {
        private const double MinimumEvidence = CoachingKinematics.MinimumEvidence;
        private static readonly (string Id,string Label,PitchingPhase Start,PitchingPhase End)[] Phases =
        {
            ("ready","준비 동작",PitchingPhase.Ready,PitchingPhase.Start),
            ("lift","레그 리프트",PitchingPhase.Start,PitchingPhase.PeakLegLift),
            ("stride","스트라이드",PitchingPhase.PeakLegLift,PitchingPhase.FootPlant),
            ("plant","착지",PitchingPhase.FootPlant,PitchingPhase.EstimatedRelease),
            ("release","릴리스",PitchingPhase.EstimatedRelease,PitchingPhase.FollowThrough),
            ("finish","팔로스루",PitchingPhase.FollowThrough,PitchingPhase.End)
        };

        public static CoachingReport Build(DashboardDocument d, PoseVideo a, PitchAnalysis pa, PoseVideo b, PitchAnalysis pb,
            bool targetB = false, bool samePitcher = false)
        {
            var ka=CoachingKinematics.Extract(pa,a,d.a,d.filtered);
            var kb=CoachingKinematics.Extract(pb,b,d.b,d.filtered);
            AnalyzeSlot(ka.Slot,ka.Samples,pa,d.a,d.filtered,true);
            AnalyzeSlot(kb.Slot,kb.Samples,pb,d.b,d.filtered,false);
            var report = Compare(d,ka.Slot,kb.Slot,targetB,samePitcher,ka.Samples,kb.Samples);
            report.videoOverlayAllowed = report.overlayAllowed && Utilities.CoordinateNormalizer.Valid(a.Metadata) &&
                Utilities.CoordinateNormalizer.Valid(b.Metadata);
            return report;
        }

        internal static CoachingReport? Recompare(DashboardDocument d,CoachingReport? left,CoachingReport? right)
        {
            if (left == null || right == null) return null;
            var result=Compare(d,left.a,right.b,false,false,null,null);
            // Source clip orientation and cross-record progress samples are unavailable here.
            result.overlayAllowed=false;
            result.overlayReason="저장 기록에서는 근거 프레임과 지표를 비교할 수 있습니다. 영상 중첩은 원본 A/B 분석에서 사용하세요.";
            return result;
        }

        private static CoachingReport Compare(DashboardDocument d,CoachingSlot a,CoachingSlot b,bool target,bool same,
            List<CoachingKinematics.Sample>? sa,List<CoachingKinematics.Sample>? sb)
        {
            var report=new CoachingReport { a=a,b=b,targetB=target,samePitcher=same };
            bool camera=DashboardBuilder.MatchingProjection(d) && d.a.coordinateMode==d.b.coordinateMode;
            bool sameHand=a.hand==b.hand && a.hand!="Unspecified";
            bool knownHands=a.hand!="Unspecified" && b.hand!="Unspecified" && a.hand.Length>0 && b.hand.Length>0;
            var progress=d.syncModes.FirstOrDefault(p=>p.id=="Progress" && p.enabled);
            report.overlayAllowed=camera && knownHands && a.bodyScale>0 && b.bodyScale>0 && progress!=null;
            report.overlayReason=report.overlayAllowed ? "준비 자세의 골반 중심과 몸통 길이에 맞춰 2D 정렬합니다." :
                "중첩에는 동일 촬영 설정·각도, 관측된 준비 자세, 투구 손과 유효한 공통 진행률이 필요합니다.";
            report.comparisonBasis=target ? "B를 개인 참고 영상으로 표시합니다. B의 동작은 목표 예시입니다." : "A/B 관측값을 대등하게 비교합니다.";
            if (same) report.comparisonBasis+=" 동일 투수의 두 투구에서 관측된 편차입니다. 반복성의 범위는 두 시도에 한정됩니다.";
            report.limitations.Add("각도와 위치는 영상 평면의 투영입니다. 회전, 균형 및 관절 각도로 3D 회전, 질량중심 또는 관절 부하를 산출할 수 없습니다.");
            report.limitations.Add("근거점수는 관측 품질이며 정확도 확률이 아닙니다. 낮은 근거, 보간 및 수동 좌표는 자동 코칭 규칙에서 제외합니다.");
            report.limitations.Add("영상 한 쌍의 차이로 이상적인 자세, 구속 변화 또는 손상 위험을 판정할 수 없습니다.");
            foreach (var spec in new[] {
                (Metric.TotalTime,"투구 동작 시간","Start","End",(string?)null,false),
                (Metric.TimeToEstimatedRelease,"시작 후 릴리스 추정 시점","Start","EstimatedRelease",(string?)"throwWrist",false),
                (Metric.MaxKneeHeight,"최대 앞무릎 높이","Start","PeakLegLift",(string?)"frontKnee",true),
                (Metric.RelativeStride,"신장 기준 상대 보폭","PeakLegLift","FootPlant",(string?)"ankle",true),
                (Metric.EstimatedReleaseHeight,"릴리스 추정 높이","FootPlant","EstimatedRelease",(string?)"throwWrist",true),
                (Metric.EstimatedReleaseElbowAngle,"릴리스 팔꿈치 투영 각도","FootPlant","EstimatedRelease",(string?)"throwElbow",true),
                (Metric.ReleaseShoulderLineAngle,"릴리스 어깨선 투영 방향","FootPlant","EstimatedRelease",(string?)"shoulder",true)
            })
            {
                var row=d.metrics.FirstOrDefault(m=>m.id==spec.Item1.ToString());
                if (row==null) continue;
                var ea=d.a.events.FirstOrDefault(e=>e.phase==spec.Item4);
                var eb=d.b.events.FirstOrDefault(e=>e.phase==spec.Item4);
                var ca=d.a.events.FirstOrDefault(e=>e.phase==spec.Item3);
                var cb=d.b.events.FirstOrDefault(e=>e.phase==spec.Item3);
                string? why=!spec.Item6 || camera ? null : "촬영 각도·설정 또는 좌표 보정 방식이 다릅니다.";
                if (spec.Item6 && !sameHand && spec.Item1==Metric.ReleaseShoulderLineAngle)
                    why="방향에 부호가 있는 어깨선 값은 동일 투구 손끼리 비교합니다.";
                if (!Usable(row.a) || !Usable(row.b) || !UsableEvent(ea) || !UsableEvent(eb) || !UsableEvent(ca) || !UsableEvent(cb))
                    why ??= "양쪽의 충분한 직접 관측 또는 근거 프레임이 필요합니다.";
                if (!row.difference.value.HasValue) why ??= "측정 또는 비교 기준이 호환되지 않습니다.";
                // Existing metrics may include manually supplied samples or endpoints even when displayed as measured.
                if (ea?.manual==true || eb?.manual==true || ca?.manual==true || cb?.manual==true ||
                    spec.Item6 && (IntersectsCorrections(a,ca?.frame,ea?.frame)||IntersectsCorrections(b,cb?.frame,eb?.frame)))
                    why ??= "수동 또는 보간 좌표가 근거 구간에 포함됩니다.";
                report.comparisons.Add(why!=null ? Unavailable(spec.Item1.ToString(),spec.Item2,why) :
                    Pair(spec.Item1.ToString(),spec.Item2,row.a.value!.Value,row.b.value!.Value,row.a.unit,
                        new[]{row.a.confidence!.Value,row.b.confidence!.Value,ea!.confidence!.Value,eb!.confidence!.Value,
                            ca!.confidence!.Value,cb!.confidence!.Value}.Min(),ea?.frame,eb?.frame,spec.Item5,
                        spec.Item6 ? "같은 촬영 기준의 2D 투영" : d.a.clockBasis,
                        spec.Item1.ToString().Contains("Release") ? "Estimated" : d.filtered&&spec.Item6?"Smoothed":"Observed",ca?.frame,cb?.frame));
            }
            if (sa != null && sb != null)
            {
                var plantA=d.a.events.FirstOrDefault(e=>e.phase=="FootPlant" && !e.manual && e.confidence>=MinimumEvidence)?.frame;
                var plantB=d.b.events.FirstOrDefault(e=>e.phase=="FootPlant" && !e.manual && e.confidence>=MinimumEvidence)?.frame;
                var releaseA=d.a.events.FirstOrDefault(e=>e.phase=="EstimatedRelease" && !e.manual && e.confidence>=MinimumEvidence)?.frame;
                var releaseB=d.b.events.FirstOrDefault(e=>e.phase=="EstimatedRelease" && !e.manual && e.confidence>=MinimumEvidence)?.frame;
                CompareAt("torso","착지 시 몸통 투영 기울기",plantA,plantB,"°","shoulder",false);
                CompareAt("shoulder","착지 시 투구측 어깨 투영 각도",plantA,plantB,"°","shoulder",false);
                CompareAt("wristX","릴리스 손목 수평 위치 편차",releaseA,releaseB,"torso","throwWrist",true);
                CompareAt("wristY","릴리스 손목 수직 위치 편차",releaseA,releaseB,"torso","throwWrist",false);
                var syncEvents=new[]{d.a,d.b}.SelectMany(s=>new[]{"Start","End"}.Select(phase=>s.events.FirstOrDefault(e=>e.phase==phase))).ToArray();
                if (report.overlayAllowed && progress!=null && sa.Count>0 && sb.Count>0 && syncEvents.All(UsableEvent))
                    report.largestFrameDifference=GreatestDifference(progress,sa,sb,d.filtered,syncEvents.Min(e=>e!.confidence!.Value));

                void CompareAt(string id,string label,int? fa,int? fb,string unit,string joint,bool signed)
                {
                    if (camera && (!signed || sameHand) && TryValue(sa,fa,id,out var av) && TryValue(sb,fb,id,out var bv))
                        report.comparisons.Add(Pair(id,label,av.Value,bv.Value,unit,Math.Min(av.Evidence,bv.Evidence),fa,fb,joint,
                            "지정 이벤트에서 같은 시점의 2D 투영",id.StartsWith("wrist",StringComparison.Ordinal)?"Estimated":d.filtered?"Smoothed":"Observed"));
                    else report.comparisons.Add(Unavailable(id,label,"같은 촬영 기준과 신뢰할 수 있는 이벤트·관절 좌표가 필요합니다. 부호 좌표는 같은 투구 손 기준을 사용합니다."));
                }
            }
            var eligible=a.findings.Concat(b.findings).Where(f=>f.id=="abrupt" || f.id=="balance" && Math.Abs(f.difference??0)>=.01)
                .Concat(target||same ? report.comparisons.Where(f=>f.difference.HasValue && Math.Abs(f.difference.Value)>=.01) :
                    Enumerable.Empty<CoachingFinding>())
                .Where(f=>f.evidence>=MinimumEvidence);
            report.candidates=eligible.OrderByDescending(f=>f.evidence).ThenBy(f=>f.id,StringComparer.Ordinal).Take(3).ToList();
            report.summary=$"구간 시간 확인 A {a.phases.Count(p=>p.duration.HasValue)}/6 · B {b.phases.Count(p=>p.duration.HasValue)}/6. 자동 비교 근거 {report.comparisons.Count(c=>c.difference.HasValue)}개.";
            return report;
        }

        private static bool IntersectsCorrections(CoachingSlot slot,int? start,int? end) =>
            slot.frames.Any(f=>f.frame>=start && f.frame<=end && f.points.Any(p=>p.state=="Manual" || p.state=="Interpolated"));

        private static bool Usable(DisplayValue v) => v.value.HasValue && v.status=="Measured" &&
            !v.manual && v.confidence>=MinimumEvidence;
        private static bool UsableEvent(TimelineEvent? e) => e?.frame!=null && !e.manual && e.confidence>=MinimumEvidence;

        private static CoachingFinding Unavailable(string id,string label,string why) => new CoachingFinding
            { id=id,label=label,observation="비교 근거 부족",review=why,rule="compatible-evidence" };

        private static CoachingFinding Pair(string id,string label,double a,double b,string unit,double evidence,int? fa,int? fb,
            string? joint,string basis,string state,int? ra=null,int? rb=null)
        {
            double difference=b-a;
            string comparison=Math.Abs(difference)<.005?"표시 정밀도에서 차이가 같음":id=="TimeToEstimatedRelease"?
                $"{(difference>0?"A":"B")}가 {(difference>0?"B":"A")}보다 {Number(Math.Abs(difference))}초 빠르게 릴리스한 것으로 추정":
                $"{(difference>0?"B":"A")}가 {(difference>0?"A":"B")}보다 {Number(Math.Abs(difference))} {(unit=="%"?"%p":unit)} {(unit=="s"?"긺":"큼")}";
            return new CoachingFinding { id=id,label=label,observation=comparison,basis=basis,rule="aligned-pair",
                review="근거 프레임을 함께 재생하고 촬영·타이밍 조건이 같은 반복 투구에서 차이를 다시 확인하세요.",
                unit=unit,state=state,joint=joint,frameA=fa,frameB=fb,referenceFrameA=ra,referenceFrameB=rb,
                valueA=a,valueB=b,difference=difference,evidence=evidence };
        }

        private static void AnalyzeSlot(CoachingSlot slot,List<CoachingKinematics.Sample> samples,PitchAnalysis pitch,
            DashboardSlot dashboard,bool filtered,bool isA)
        {
            var events=(filtered?pitch.Filtered:pitch.Raw).Events;
            foreach (var spec in Phases)
            {
                events.TryGetValue(spec.Start,out var start);
                events.TryGetValue(spec.End,out var end);
                var phase=new CoachingPhase { id=spec.Id,label=spec.Label,basis=dashboard.clockBasis,
                    startFrame=start?.FrameNumber,endFrame=end?.FrameNumber };
                slot.phases.Add(phase);
                if (spec.Start==PitchingPhase.Ready && phase.startFrame==null && end?.FrameNumber is int startFrame)
                {
                    var first=slot.frames.FirstOrDefault(f=>f.frame<startFrame && f.points.Count>=8);
                    if (first!=null)
                    {
                        phase.startFrame=first.frame;
                        phase.basis+=" · 최초 관측 프레임부터";
                    }
                }
                var window=samples.Where(s=>s.Frame>=phase.startFrame && s.Frame<=phase.endFrame).ToList();
                if (phase.startFrame==null || phase.endFrame==null || window.Count<2 ||
                    window[0].Frame!=phase.startFrame || window[window.Count-1].Frame!=phase.endFrame)
                {
                    phase.reason="정렬된 시작·끝 프레임이 부족합니다.";
                    continue;
                }
                double duration=window[window.Count-1].Time-window[0].Time;
                if (duration<=0) { phase.reason="유효한 구간 시간이 없습니다."; continue; }
                phase.duration=duration;
                if (start?.Confidence is double x && end?.Confidence is double y && !start.IsManual && !end.IsManual)
                    phase.evidence=Math.Min(x,y);
                if (start?.IsManual==true || end?.IsManual==true) phase.basis+=" · 수동 이벤트";
                foreach (var feature in CoachingKinematics.Features)
                {
                    if ((feature.Id=="wristX" || feature.Id=="wristY") && spec.Id!="release") continue;
                    var result=Summarize(window,feature,filtered,feature.Id.StartsWith("wrist",StringComparison.Ordinal));
                    phase.features.Add(result);
                }
                if (start?.IsManual!=true && end?.IsManual!=true && phase.evidence>=MinimumEvidence)
                {
                    phase.observation=PhaseObservation(phase);
                    if (spec.Id=="plant") AddRotation(window,slot,isA);
                    if (spec.Id=="finish") AddBalance(window,slot,isA);
                    AddAbrupt(window,slot,isA,spec.Label);
                }
            }
        }

        private static string PhaseObservation(CoachingPhase phase)
        {
            string id=phase.id switch
            {
                "ready"=>"headX","lift"=>"kneeHeight","stride"=>"stride","plant"=>"frontKnee",
                "release"=>"wristY",_=>"balance"
            };
            var focus=phase.features.FirstOrDefault(f=>f.id==id && f.evidence>=MinimumEvidence && f.coverage>=.5);
            if(focus==null)return "";
            if(phase.id=="release" && focus.first is double release)
                return $"{focus.firstFrame}번에서 {focus.label} {Number(release)} {focus.unit}로 추정.";
            if(phase.id=="lift" && focus.peak is double peak)
                return $"{focus.peakFrame}번에서 {focus.label} 최대 관측값 {Number(peak)} {focus.unit}.";
            return focus.change is double change ?
                $"{focus.firstFrame}–{focus.lastFrame}번에서 {focus.label} {Number(change)} {focus.unit} 변화." : "";
        }

        private static CoachingFeature Summarize(List<CoachingKinematics.Sample> window,
            (string Id,string Label,string Unit,string Joint) spec,bool filtered,bool release)
        {
            var samples=window.Where(s=>s.Values.ContainsKey(spec.Id)).ToArray();
            var f=new CoachingFeature { id=spec.Id,label=spec.Label,unit=spec.Unit,
                basis=spec.Unit=="torso"?"준비 구간 몸통 길이 기준":spec.Unit=="%"?"기존 서기 신장 대용치 기준":"영상 평면 투영",
                coverage=(double)samples.Length/window.Count };
            if (samples.Length==0 || release && samples[0].Frame!=window[0].Frame)
            { f.reason="이벤트 위치 또는 충분한 직접 관측이 없습니다."; return f; }
            var first=samples[0]; var last=samples[samples.Length-1];
            var peak=samples.OrderByDescending(s=>s.Values[spec.Id].Value).First();
            f.first=first.Values[spec.Id].Value; f.firstFrame=first.Frame; f.evidence=first.Values[spec.Id].Evidence;
            f.state=release?"Estimated":filtered?"Smoothed":"Observed";
            if (release) return f;
            f.last=last.Values[spec.Id].Value; f.lastFrame=last.Frame; f.peak=peak.Values[spec.Id].Value; f.peakFrame=peak.Frame;
            f.evidence=samples.Min(s=>s.Values[spec.Id].Evidence);
            if (samples.Length>=2)
            {
                double change=f.last.Value-f.first.Value;
                f.change=spec.Id.EndsWith("Line",StringComparison.Ordinal)?CoachingKinematics.WrapLine(change):change;
            }
            return f;
        }

        private static List<(double Rate,CoachingKinematics.Sample Start,CoachingKinematics.Sample End,double Evidence)> Rates(
            List<CoachingKinematics.Sample> window,string id)
        {
            var rates=new List<(double,CoachingKinematics.Sample,CoachingKinematics.Sample,double)>();
            for(int i=1;i<window.Count;i++)
            {
                var a=window[i-1]; var b=window[i]; double dt=b.Time-a.Time;
                if (b.Frame!=a.Frame+1 || dt<.002 || dt>.12 || !a.Values.TryGetValue(id,out var av) ||
                    !b.Values.TryGetValue(id,out var bv)) continue;
                double dx=bv.Value-av.Value;
                if (id.EndsWith("Line",StringComparison.Ordinal)) dx=CoachingKinematics.WrapLine(dx);
                rates.Add((Math.Abs(dx/dt),a,b,Math.Min(av.Evidence,bv.Evidence)));
            }
            return rates;
        }

        private static void AddRotation(List<CoachingKinematics.Sample> window,CoachingSlot slot,bool isA)
        {
            var hips=Rates(window,"pelvisLine").OrderByDescending(r=>r.Rate).ToList();
            var shoulders=Rates(window,"shoulderLine").OrderByDescending(r=>r.Rate).ToList();
            if (hips.Count<3 || shoulders.Count<3 || hips[0].Rate<=1.2*hips[1].Rate || shoulders[0].Rate<=1.2*shoulders[1].Rate) return;
            double delta=shoulders[0].End.Time-hips[0].End.Time;
            var f=Single("rotationTiming","골반선·어깨선 변화 타이밍",
                $"최대 투영 변화율 구간 사이 시간차 {Number(delta)} s",delta,"s",Math.Min(hips[0].Evidence,shoulders[0].Evidence),
                shoulders[0].End.Frame,hips[0].End.Frame,isA,"shoulder","projected-peak-rate",
                "착지~릴리스의 연속 관측. 두 변화율 피크가 각각 차순위보다 20% 이상 커야 합니다.",
                "두 근거 프레임에서 어깨·골반선의 가림과 카메라 투영을 확인하세요.");
            f.state="Estimated";
            slot.findings.Add(f);
        }

        private static void AddBalance(List<CoachingKinematics.Sample> window,CoachingSlot slot,bool isA)
        {
            var valid=window.Where(s=>s.Values.ContainsKey("balance")).ToArray();
            if(valid.Length<3 || valid.Length*2<window.Count) return;
            var first=valid[0]; var last=valid[valid.Length-1];
            double start=first.Values["balance"].Value,end=last.Values["balance"].Value;
            var f=Single("balance","팔로스루에서 골반과 발목 중심의 상대 이동",
                $"구간 양끝 사이 {Number(end-start)} 몸통 길이 이동",end,"torso",
                Math.Min(first.Values["balance"].Evidence,last.Values["balance"].Evidence),last.Frame,first.Frame,
                isA,"hip","support-center-change","팔로스루에서 관측한 양 발목 중심에 대한 골반의 수평 투영. 첫 관측 프레임이 기준입니다.",
                "종료 자세에서 지지발과 골반의 상대 위치를 확인하고 같은 각도의 반복 투구와 비교하세요.");
            f.difference=end-start;
            if (isA) f.referenceA=start; else f.referenceB=start;
            slot.findings.Add(f);
        }

        private static void AddAbrupt(List<CoachingKinematics.Sample> window,CoachingSlot slot,bool isA,string phase)
        {
            var rates=Rates(window,"frontKnee").OrderBy(r=>r.Rate).ToArray();
            if (rates.Length<4 || rates.Length*2<window.Count) return;
            double median=rates[rates.Length/2].Rate;
            var peak=rates[rates.Length-1];
            if (median<=0 || peak.Rate<3*median) return;
            var f=Single("abrupt",phase+" · 앞무릎 각도 변화",
                $"연속 프레임 변화율 {Number(peak.Rate)} °/s, 구간 중앙값 {Number(median)} °/s",peak.Rate,"°/s",
                peak.Evidence,peak.End.Frame,peak.Start.Frame,isA,"frontKnee","within-phase-rate",
                "직접 관측된 연속 프레임에서 변화율이 구간 중앙값의 3배 이상인 지점을 표시합니다.",
                "두 프레임을 나란히 확인해 인식 오류와 실제 동작 변화를 구분하세요.");
            if (isA) f.referenceA=median; else f.referenceB=median;
            slot.findings.Add(f);
        }

        private static CoachingFinding Single(string id,string label,string observation,double value,string unit,double evidence,
            int frame,int previous,bool a,string joint,string rule,string basis,string review) => new CoachingFinding
        {
            id=id,label=label,observation=observation,unit=unit,evidence=evidence,
            frameA=a?frame:(int?)null,frameB=a?(int?)null:frame,referenceFrameA=a?previous:(int?)null,referenceFrameB=a?(int?)null:previous,
            valueA=a?value:(double?)null,valueB=a?(double?)null:value, joint=joint,rule=rule,basis=basis,review=review,state="Observed"
        };

        private static CoachingFinding? GreatestDifference(SyncPlan progress,List<CoachingKinematics.Sample> a,List<CoachingKinematics.Sample> b,
            bool filtered,double phaseEvidence)
        {
            CoachingFinding? best=null;
            var aa=a.ToDictionary(x=>x.Frame); var bb=b.ToDictionary(x=>x.Frame);
            foreach(var pair in progress.samples)
            {
                if (!pair.frameA.HasValue || !pair.frameB.HasValue || !aa.TryGetValue(pair.frameA.Value,out var x) ||
                    !bb.TryGetValue(pair.frameB.Value,out var y)) continue;
                foreach (var id in new[]{"elbow","frontKnee","torso","shoulder"})
                {
                    if (!x.Values.TryGetValue(id,out var av) || !y.Values.TryGetValue(id,out var bv) || Math.Abs(bv.Value-av.Value)<=Math.Abs(best?.difference??0))
                        continue;
                    var feature=CoachingKinematics.Features.Single(f=>f.Id==id);
                    best=Pair("maxFrame",feature.Label,av.Value,bv.Value,"°",Math.Min(phaseEvidence,Math.Min(av.Evidence,bv.Evidence)),x.Frame,y.Frame,feature.Joint,
                        $"동일 진행률 {Number(pair.position*100)}%의 유효 표본 중 가장 큰 비교 각도 차이",filtered?"Smoothed":"Observed");
                }
            }
            return best;
        }

        private static bool TryValue(List<CoachingKinematics.Sample> samples,int? frame,string id,out (double Value,double Evidence) value)
        {
            var sample=samples.FirstOrDefault(s=>s.Frame==frame);
            if(sample!=null) return sample.Values.TryGetValue(id,out value);
            value=default; return false;
        }

        private static string Number(double n) => n.ToString("0.##",CultureInfo.InvariantCulture);
    }
}
