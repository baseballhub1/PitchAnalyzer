using System;
using System.Collections.Generic;
using System.Linq;
using PitchAnalyzer.Core.BallTracking;
using PitchAnalyzer.Core.Models;
using PitchAnalyzer.Core.Utilities;

namespace PitchAnalyzer.Core.Dashboard
{
    internal static class DashboardGraphs
    {
        internal static void AddProgress(DashboardDocument d, bool alignedA, bool alignedB)
        {
            foreach (var chart in d.charts.Where(c => new[] { "elbow", "shoulder", "torso", "knee-height", "ball-x", "ball-y" }.Contains(c.id)).ToArray())
            {
                bool ball = chart.group == "ball";
                var progress = new DashboardChart { id = chart.id+"-progress", group = "compare", title = chart.title+" · 0–100%",
                    xLabel = "Pitch progress (%)", unit = ball ? "%" : chart.unit, yLabel = ball ? "Frame coordinate (% of axis)" : chart.yLabel,
                    warning = DashboardBuilder.MatchingProjection(d) ? "" : "Perspective differs or is unknown. Curves show each video's 2D projection." };
                foreach (var series in chart.series)
                {
                    bool a = series.slot == "A";
                    var slot = a ? d.a : d.b;
                    var start = slot.events.FirstOrDefault(e => e.phase == "Start")?.playbackTime;
                    var end = slot.events.FirstOrDefault(e => e.phase == "End")?.playbackTime;
                    var copy = new ChartSeries { slot = series.slot, label = series.label };
                    progress.series.Add(copy);
                    int axis = chart.id == "ball-x" ? slot.width : slot.height;
                    if (!start.HasValue || !end.HasValue || end <= start || ball && (!(a ? alignedA : alignedB) || axis <= 0))
                    {
                        progress.warning += " "+series.slot+": valid start/end and (for ball) confirmed video alignment are required.";
                        continue;
                    }
                    var time = slot.frames.ToDictionary(f => f.frame, f => f.playbackTime);
                    foreach (var p in series.points)
                        if (time.TryGetValue(p.frame, out double t) && t >= start && t <= end && (!ball || Math.Abs(t-p.x) < .002))
                            copy.points.Add(new ChartPoint { frame = p.frame, x = 100*(t-start.Value)/(end.Value-start.Value),
                                y = ball ? p.y*100/axis : p.y, confidence = p.confidence, state = p.state, reason = p.reason,
                                breakBefore = p.breakBefore || copy.points.Count > 0 && copy.points[copy.points.Count-1].frame+1 != p.frame });
                }
                d.charts.Add(progress);
            }
        }
        internal static List<DashboardChart> Build(PoseVideo a, PitchAnalysis pa, BallTrackDocument? ba,
            PoseVideo b, PitchAnalysis pb, BallTrackDocument? bb, bool filtered, bool alignedA, bool alignedB)
        {
            var charts = new List<DashboardChart>();
            foreach (var item in new[] { ("elbow","팔꿈치 각도"), ("knee","무릎 각도"), ("torso","상체 기울기"),
                ("shoulder","어깨선 방향 · 2D"), ("pelvis","골반선 방향 · 2D"), ("wrist-x","손목 X"), ("wrist-y","손목 Y"),
                ("knee-height","상대 무릎 높이"), ("ankle-height","상대 발목 높이") })
            {
                bool angle = !item.Item1.Contains("-"); string unit = angle ? "°" : item.Item1.StartsWith("wrist",StringComparison.Ordinal) ? "norm" : "%";
                var chart = new DashboardChart { id=item.Item1,title=item.Item2,unit=unit,xLabel="영상별 분석 시간 (s)",yLabel=item.Item2+" ("+unit+")" };
                if (pa.CameraSetupId == null || pa.CameraSetupId != pb.CameraSetupId) chart.warning="카메라 시점이 다르거나 미확인입니다. 2D 곡선의 차이를 신체 성능 차이로 단정하지 마세요.";
                chart.series.Add(Body("A",a,pa,item.Item1,filtered)); chart.series.Add(Body("B",b,pb,item.Item1,filtered)); charts.Add(chart);
            }
            foreach (var definition in new[] { ("ball-path","공 이동 궤적","px","trajectory","원본 X (px)","원본 Y (px)"),
                ("ball-x","프레임별 공 X","px","line","영상 재생 시간 (s)","X (px)"), ("ball-y","프레임별 공 Y","px","line","영상 재생 시간 (s)","Y (px)"),
                ("pixel-speed","영상 평면 이동 속도","px/playback-s","line","영상 재생 시간 (s)","픽셀 / 재생초"),
                ("ball-speed","보정된 구속 · 3관측 이동 평균","km/h","line","영상별 촬영 시간 (s)","조건부 평면 속도 (km/h)"),
                ("wrist-ball-distance","손목–공 거리","px","line","영상 재생 시간 (s)","원본 거리 (px)"),
                ("ball-confidence","공 후보 검출 근거","score","line","영상 재생 시간 (s)","검출 근거 (0–1, 확률 아님)") })
            {
                var c = new DashboardChart { id=definition.Item1,title=definition.Item2,group="ball",unit=definition.Item3,kind=definition.Item4,
                    xLabel=definition.Item5,yLabel=definition.Item6,warning="직접 검출과 보간을 구분합니다. 카메라별 픽셀 좌표는 물리 공간의 공통 좌표가 아닙니다." };
                c.series.Add(Ball("A",a,ba,definition.Item1,alignedA)); c.series.Add(Ball("B",b,bb,definition.Item1,alignedB)); charts.Add(c);
            }
            return charts;
        }
        private static ChartSeries Body(string slot, PoseVideo video, PitchAnalysis p, string id, bool filtered)
        {
            var series=new ChartSeries{slot=slot,label=slot};
            double origin=video.Frames.Select(f=>f.TimestampSeconds).FirstOrDefault(t=>t.HasValue&&!double.IsNaN(t.Value)&&!double.IsInfinity(t.Value))??0;
            var angles=filtered?p.FilteredAngles:p.RawAngles; var motion=filtered?p.FilteredMotion:p.RawMotion;
            foreach(var sample in angles)
            {
                if(!sample.TimestampSeconds.HasValue||double.IsNaN(sample.TimestampSeconds.Value)||double.IsInfinity(sample.TimestampSeconds.Value))continue;
                MeasurementResult? value=id switch{"elbow"=>sample.Elbow,"knee"=>sample.Knee,"torso"=>sample.Torso,"shoulder"=>sample.Shoulder,"pelvis"=>sample.Pelvis,_=>null};
                string state=filtered&&p.Interpolated.Any(i=>i.frame==sample.FrameNumber)?"Interpolated":value?.IsManual==true?"Manual":filtered?"Filtered":"Detected";
                if(value==null)
                {
                    var m=motion.FirstOrDefault(f=>f.FrameNumber==sample.FrameNumber);
                    value=id switch{"wrist-x"=>m?.WristX,"wrist-y"=>m?.WristY,"knee-height"=>m?.KneeHeight,_=>m?.AnkleHeight};
                    state=id.StartsWith("wrist",StringComparison.Ordinal)?m?.WristState??"Missing":id=="knee-height"?m?.KneeState??"Missing":m?.AnkleState??"Missing";
                }
                series.points.Add(new ChartPoint{frame=sample.FrameNumber,x=sample.TimestampSeconds.Value-origin*video.Metadata.CaptureSecondsPerPlaybackSecond,
                    y=value?.Value,confidence=value?.Confidence,state=value?.Success==true?state:"Missing",reason=value?.FailureReason??""});
            }
            Breaks(series,video.Metadata.CaptureSecondsPerPlaybackSecond*.15); return series;
        }
        private static ChartSeries Ball(string slot,PoseVideo pose,BallTrackDocument? d,string id,bool aligned)
        {
            var s=new ChartSeries{slot=slot,label=slot}; if(d==null)return s;
            var poseFrames=pose.Frames.GroupBy(f=>f.FrameNumber).Where(g=>g.Count()==1).ToDictionary(g=>g.Key,g=>g.Single());
            for(int i=0;i<d.frames.Count;i++)
            {
                var f=d.frames[i]; var point=new ChartPoint{frame=f.frameNumber,x=id=="ball-path"?f.x??0:id=="ball-speed"?f.timestampSeconds*d.captureSecondsPerPlaybackSecond:f.timestampSeconds,
                    confidence=f.confidence,state=f.observation,reason=f.reason??""};
                if(id=="ball-x")point.y=f.x; else if(id=="ball-y"||id=="ball-path")point.y=f.y;
                else if(id=="ball-confidence")point.y=f.observation=="Detected"?f.confidence:(double?)null;
                else if(id=="pixel-speed" && i>0 && Direct(d.frames[i-1],f,d.captureSecondsPerPlaybackSecond))point.y=BallReleaseDetector.Distance(f.x!.Value-d.frames[i-1].x!.Value,f.y!.Value-d.frames[i-1].y!.Value)/(f.timestampSeconds-d.frames[i-1].timestampSeconds);
                else if(id=="ball-speed")
                {
                    point.reason=SpeedEstimator.CalibrationFailure(d)??"3개의 연속 직접 관측이 필요합니다.";
                    if(i>=2&&SpeedEstimator.CalibrationFailure(d)==null&&d.calibration?.method!="MeasuredFlightDistance"&&Direct(d.frames[i-2],d.frames[i-1],d.captureSecondsPerPlaybackSecond)&&Direct(d.frames[i-1],f,d.captureSecondsPerPlaybackSecond)&&
                        (!d.calibration!.startFrame.HasValue||d.frames[i-2].frameNumber>=d.calibration.startFrame)&&(!d.calibration.endFrame.HasValue||f.frameNumber<=d.calibration.endFrame))
                    {
                        var r=SpeedEstimator.Planar(d,new[]{d.frames[i-2],d.frames[i-1],f});
                        if(r.speed>0&&r.error/r.speed<.5){point.y=SpeedEstimator.KilometersPerHour(r.speed.Value);point.reason="연속 3관측 구간 평균 · 순간 구속 아님";}
                    }
                }
                else if(id=="wrist-ball-distance"&&aligned&&pose.Metadata.Width==d.width&&pose.Metadata.Height==d.height&&poseFrames.TryGetValue(f.frameNumber,out var pf)&&
                    pf.TimestampSeconds.HasValue&&Math.Abs(pf.TimestampSeconds.Value-f.timestampSeconds-d.timestampOriginSeconds)<.002&&f.observation=="Detected")
                {
                    var joint=pose.Metadata.ThrowingHand==ThrowingHand.Right?LandmarkType.RightWrist:LandmarkType.LeftWrist;
                    var wrist=pf.ImageLandmarks.Where(w=>w.Type==joint&&ConfidenceValidator.Usable(w,.5)).OrderByDescending(ConfidenceValidator.Score).FirstOrDefault();
                    if(pose.Metadata.JointCorrections.TryGetValue((pf.FrameNumber,joint),out var correction)&&correction.x>=0&&correction.x<=1&&correction.y>=0&&correction.y<=1)
                    { wrist=new PoseLandmark{Type=joint,X=correction.x,Y=correction.y,Visibility=.7,Presence=.7};point.state="Manual"; }
                    if(wrist!=null)point.y=BallReleaseDetector.Distance(f.x!.Value-wrist.X*d.width,f.y!.Value-wrist.Y*d.height);
                }
                if(!point.y.HasValue){point.state="Missing";if(point.reason.Length==0)point.reason="유효 관측 또는 원본/시간 정합성이 없습니다.";}
                s.points.Add(point);
            }
            if(id!="ball-path")Breaks(s,id=="ball-speed"?.1*d.captureSecondsPerPlaybackSecond:.1);
            else for(int i=1;i<s.points.Count;i++)s.points[i].breakBefore=d.frames[i].frameNumber!=d.frames[i-1].frameNumber+1||d.frames[i].timestampSeconds-d.frames[i-1].timestampSeconds>.1;
            return s;
        }
        private static bool Direct(BallFrame a,BallFrame b,double scale)=>a.x.HasValue&&a.y.HasValue&&b.x.HasValue&&b.y.HasValue&&a.observation=="Detected"&&b.observation=="Detected"&&a.confidence>=.5&&b.confidence>=.5&&
            b.frameNumber==a.frameNumber+1&&b.timestampSeconds>a.timestampSeconds&&b.timestampSeconds-a.timestampSeconds<=.1&&BallReleaseDetector.Distance(b.x!.Value-a.x!.Value,b.y!.Value-a.y!.Value)/((b.timestampSeconds-a.timestampSeconds)*scale)<=6000;
        private static void Breaks(ChartSeries s,double gap)
        {for(int i=1;i<s.points.Count;i++)s.points[i].breakBefore=s.points[i].frame!=s.points[i-1].frame+1||s.points[i].x<=s.points[i-1].x||s.points[i].x-s.points[i-1].x>gap;}
    }
}
