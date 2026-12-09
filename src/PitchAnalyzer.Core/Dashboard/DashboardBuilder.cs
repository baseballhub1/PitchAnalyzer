using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PitchAnalyzer.Core.BallTracking;
using PitchAnalyzer.Core.Comparison;
using PitchAnalyzer.Core.Models;

namespace PitchAnalyzer.Core.Dashboard
{
    public static class DashboardBuilder
    {
        private static readonly HashSet<string> Summary = new HashSet<string> { "AverageSpeedKmh", "InitialSpeedKmh", "TotalTime", "EstimatedReleaseHeight",
            "MaxKneeHeight", "RelativeStride", "EstimatedReleaseElbowAngle", "EstimatedReleaseTorsoTilt" };

        public static DashboardDocument Build(PoseVideo a, PitchAnalysis pa, PoseVideo b, PitchAnalysis pb,
            BallTrackDocument? ba = null, BallAnalysis? ar = null, BallTrackDocument? bb = null, BallAnalysis? br = null,
            bool filtered = false, string fileA = "A.json", string fileB = "B.json", bool alignedA = false, bool alignedB = false,
            bool normalizeProgress = false)
        {
            ar ??= MissingBall(); br ??= MissingBall();
            var d = new DashboardDocument { analysisId = Guid.NewGuid().ToString("N"), createdUtc = DateTime.UtcNow.ToString("o"), filtered = filtered,
                synthetic = pa.Source == PoseDataSource.Synthetic || pb.Source == PoseDataSource.Synthetic,
                a = Slot(a, pa, ba, ar, filtered, fileA), b = Slot(b, pb, bb, br, filtered, fileB),
                notice = "2D 투영 측정 · 근거점수는 정확도 확률이 아닙니다. 높고 낮음으로 투구의 좋고 나쁨을 판정하지 않습니다." };
            var comparison = new VideoComparisonAnalyzer().Compare(pa, pb, filtered, includeAllMetrics: true);
            d.cameraWarning = comparison.CameraWarning == null ? "" : "카메라 시점이 다르거나 확인되지 않았습니다. 릴리스 위치를 직접 비교할 수 없습니다.";
            foreach (var row in comparison.Rows) d.metrics.Add(Row(row.Metric.ToString(), "pose", row.A, row.B, row.Difference));
            foreach (var row in BallComparisonAnalyzer.Compare(ar, br)) d.metrics.Add(Row(row.Metric.ToString(), "ball", row.A, row.B, row.Difference));
            d.charts.AddRange(DashboardGraphs.Build(a, pa, ba, b, pb, bb, filtered, alignedA, alignedB));
            var release = new DashboardChart { id = "release", title = "릴리스 위치 · 2D 상대 좌표", group = "compare", kind = "scatter", xLabel = "어깨 기준 좌우 위치 (%)", yLabel = "상대 릴리스 높이 (%)", unit = "%" };
            if (string.IsNullOrEmpty(a.Metadata.CameraSetupId) || a.Metadata.CameraSetupId != b.Metadata.CameraSetupId ||
                pa.Raw.Values[Metric.EstimatedReleaseHeight].Basis != pb.Raw.Values[Metric.EstimatedReleaseHeight].Basis)
                release.warning = "카메라/보정 기준이 다르거나 미확인입니다. 표시된 A/B 위치의 공간적 차이를 직접 해석할 수 없습니다. 3D 위치가 아닙니다.";
            AddRelease(release, "A", filtered ? pa.Filtered : pa.Raw); AddRelease(release, "B", filtered ? pb.Filtered : pb.Raw);
            d.charts.Add(release);
            d.charts.Add(Bars(d, "summary-bars", "선택 지표 A/B", "compare", "EstimatedReleaseElbowAngle"));
            foreach (var metric in new[] { "TimeToPeakLegLift", "PeakLegLiftToFootPlant", "FootPlantToEstimatedRelease", "ReleaseToEnd" })
                d.charts.Add(Bars(d, "phase-"+metric, Label(metric), "compare", metric));
            d.syncModes = VideoSynchronization.Build(d.a, d.b);
            GuardProjection(d);
            if (normalizeProgress) DashboardGraphs.AddProgress(d, alignedA, alignedB);
            return d;
        }

        public static DashboardDocument Recompare(DashboardDocument recordA, DashboardDocument recordB)
        {
            DashboardJson.Validate(recordA); DashboardJson.Validate(recordB);
            if(recordA.shareOnly||recordB.shareOnly)throw new InvalidDataException("익명 공유 리포트에는 재비교 조건이 없습니다. 원본 로컬 기록을 사용하세요.");
            var d = DashboardJson.Read(DashboardJson.Write(recordA));
            d.analysisId = Guid.NewGuid().ToString("N"); d.createdUtc = DateTime.UtcNow.ToString("o");
            d.a = DashboardJson.Clone(recordA.a); d.b = DashboardJson.Clone(recordB.b);
            d.a.coordinateMode ??= recordA.filtered?"filtered":"raw";d.b.coordinateMode ??= recordB.filtered?"filtered":"raw";
            d.synthetic = d.a.source == "Synthetic" || d.b.source == "Synthetic";
            var pa = RestorePose(d.a); var pb = RestorePose(d.b);
            var a = RestoreBall(d.a); var b = RestoreBall(d.b);
            d.metrics.Clear();
            var comparison=new VideoComparisonAnalyzer().Compare(pa,pb,includeAllMetrics:true);
            foreach (var r in comparison.Rows) d.metrics.Add(Row(r.Metric.ToString(), "pose", r.A, r.B,
                d.a.coordinateMode==d.b.coordinateMode?r.Difference:new MeasurementResult(r.A.Unit,"A/B coordinate processing differs (raw versus filtered). Use matching processing settings.")));
            foreach (var r in BallComparisonAnalyzer.Compare(a,b)) d.metrics.Add(Row(r.Metric.ToString(), "ball", r.A,r.B,r.Difference));
            d.charts.Clear();
            foreach (var chart in recordA.charts)
            {
                var copy = DashboardJson.Clone(chart); copy.series.RemoveAll(s => s.slot != "A");
                var other = recordB.charts.FirstOrDefault(c => c.id == chart.id && c.unit == chart.unit && c.kind == chart.kind);
                if (other != null) copy.series.AddRange(other.series.Where(s => s.slot == "B").Select(DashboardJson.Clone));
                copy.warning += " 기록 A 슬롯과 기록 B 슬롯의 재비교. 원본 카메라/보정/단위 기준을 확인하세요.";
                d.charts.Add(copy);
            }
            d.cameraWarning = (comparison.CameraWarning!=null?"카메라 시점이 다르거나 미확인입니다. 릴리스 위치를 직접 비교할 수 없습니다. ":"")+"저장 기록을 재비교했습니다. 영상 원본은 별도로 선택해야 합니다.";
            d.syncModes = VideoSynchronization.Build(d.a,d.b);
            d.beforeCorrection = null;
            d.analysisEngine = recordA.analysisEngine == recordB.analysisEngine ? recordA.analysisEngine : null;
            GuardProjection(d);
            d.coaching = CoachingAnalyzer.Recompare(d,recordA.coaching,recordB.coaching);
            return d;
        }

        private static DashboardSlot Slot(PoseVideo video, PitchAnalysis p, BallTrackDocument? track, BallAnalysis ball, bool filtered, string file)
        {
            var metrics = filtered ? p.Filtered : p.Raw;
            double origin = video.Frames.Where(f => f.TimestampSeconds.HasValue && !double.IsNaN(f.TimestampSeconds.Value)&&!double.IsInfinity(f.TimestampSeconds.Value)).Select(f => f.TimestampSeconds!.Value).DefaultIfEmpty(0).First();
            var s = new DashboardSlot { coordinateMode=filtered?"filtered":"raw",videoFileName = SafeName(file), hand = video.Metadata.ThrowingHand.ToString(), source = p.Source.ToString(),
                clockBasis = p.TimingBasis ?? (video.Metadata.CaptureSecondsPerPlaybackSecond != 1 ? "capture time" : "playback time"), cameraId = video.Metadata.CameraSetupId ?? "",
                captureScale = video.Metadata.CaptureSecondsPerPlaybackSecond, timestampOrigin = origin, width = video.Metadata.Width, height = video.Metadata.Height,
                hasBall = track != null, ballReleaseMethod = ball.Release.status, ballComparisonBasis = ball.ComparisonBasis ?? "" };
            var valid = new List<FrameStamp>(); double previous = -1;
            foreach (var f in video.Frames.OrderBy(f => f.FrameNumber).GroupBy(f => f.FrameNumber).Where(g => g.Count()==1).Select(g => g.Single()))
            {
                if (!f.TimestampSeconds.HasValue || double.IsNaN(f.TimestampSeconds.Value) || double.IsInfinity(f.TimestampSeconds.Value)) continue;
                double time = f.TimestampSeconds.Value-origin;
                if (time < 0 || time <= previous || f.FrameNumber < 0) continue;
                valid.Add(new FrameStamp { frame = f.FrameNumber, playbackTime = time, analysisTime = f.TimestampSeconds.Value*s.captureScale }); previous = time;
            }
            s.frames = valid;
            foreach (var e in metrics.Events.Values.Where(e => e.Phase <= PitchingPhase.End))
                s.events.Add(new TimelineEvent { phase = e.Phase.ToString(), frame = e.FrameNumber, time = e.TimestampSeconds,
                    playbackTime = e.TimestampSeconds.HasValue ? e.TimestampSeconds.Value/s.captureScale-origin : (double?)null,
                    manual = e.IsManual, confidence = e.Confidence, reason = e.FailureReason ?? "",
                    status = !e.Success ? "Unavailable" : e.IsManual ? "Manual" : (e.Confidence ?? 0) < .7 ? "LowConfidence" : "Automatic" });
            s.poseValues = Enum.GetValues(typeof(Metric)).Cast<Metric>().Select(m => Display(metrics.Values[m])).ToList();
            s.ballValues = Enum.GetValues(typeof(BallMetric)).Cast<BallMetric>().Select(m => Display(ball.Values[m])).ToList();
            s.diagnostics.AddRange(p.Diagnostics); if (track != null) s.diagnostics.AddRange(ball.Diagnostics);
            s.captureQuality = CaptureAssessment.Quality(video, p, s, track, ball, filtered);
            return s;
        }
        internal static bool MatchingProjection(DashboardDocument d) =>
            !string.IsNullOrWhiteSpace(d.a.cameraId) && d.a.cameraId == d.b.cameraId &&
            d.a.captureQuality?.cameraView is string view && view != "Unknown" && view == d.b.captureQuality?.cameraView &&
            !d.a.captureQuality.cameraMotionDetected && !d.b.captureQuality!.cameraMotionDetected;

        private static void GuardProjection(DashboardDocument d)
        {
            if (MatchingProjection(d) || d.a.source == "Synthetic" && d.b.source == "Synthetic" &&
                d.a.captureQuality?.cameraView == "Unknown" && d.b.captureQuality?.cameraView == "Unknown") return;
            foreach (var row in d.metrics.Where(r => r.group == "pose" && (r.a.unit == "%" || r.a.unit == "°" || r.a.unit == "deg" ||
                r.a.unit == "norm" || r.a.unit == "image heights")))
                row.difference = Display(new MeasurementResult(row.difference.unit,
                    "Projected comparison requires a matching camera view and setup without camera motion."));
        }
        public static string SafeName(string file) => Path.GetFileName((file ?? "").Replace('\\','/'));
        public static DisplayValue Display(MeasurementResult v) => new DisplayValue { value = v.Value, unit = v.Unit, status = v.Status.ToString(),
            confidence = v.Quality?.Score ?? v.Confidence, reason = string.Join("; ", new[] { v.FailureReason ?? "" }.Concat(v.Quality?.Reasons ?? Array.Empty<string>()).Where(t => t.Length>0)),
            basis = v.Basis ?? "", limitation = v.Limitation ?? "", manual = v.IsManual };
        private static DashboardMetric Row(string id, string group, MeasurementResult a, MeasurementResult b, MeasurementResult difference) => new DashboardMetric {
            id = id, label = Label(id), group = group, a = Display(a), b = Display(b), difference = Display(difference), summary = Summary.Contains(id) };
        public static string Label(string id) => id switch {
            "AverageSpeedKmh" => "평균 구속", "InitialSpeedKmh" => "조건부 초기 구속", "TotalTime" => "투구 동작 시간",
            "EstimatedReleaseHeight" => "상대 릴리스 높이", "MaxKneeHeight" => "최대 레그킥 · 무릎 높이", "MaxAnkleHeight" => "최대 발목 높이",
            "RelativeStride" => "상대 보폭", "EstimatedReleaseElbowAngle" => "릴리스 팔꿈치 각도", "EstimatedReleaseTorsoTilt" => "릴리스 상체 기울기",
            "TimeToPeakLegLift" => "시작 → 최대 레그킥", "PeakLegLiftToFootPlant" => "레그킥 → 착지", "FootPlantToEstimatedRelease" => "착지 → 릴리스", "ReleaseToEnd" => "릴리스 → 종료", _ => id };
        private static void AddRelease(DashboardChart chart, string slot, PitchingMetrics p)
        {
            var x = p.Values[Metric.EstimatedReleaseWristOffsetX]; var y = p.Values[Metric.EstimatedReleaseHeight];
            chart.series.Add(new ChartSeries { slot = slot, label = slot, points = new List<ChartPoint> { new ChartPoint { frame = y.FrameNumber ?? -1,
                x = x.Value ?? 0, y = x.Success && y.Success ? y.Value : null, confidence = y.Quality?.Score ?? y.Confidence,
                state = x.Success && y.Success ? y.IsManual ? "Manual" : "Detected" : "Missing", reason = y.FailureReason ?? x.FailureReason ?? "2D relative projection" } } });
        }
        private static DashboardChart Bars(DashboardDocument d, string id, string title, string group, string metric)
        {
            var m = d.metrics.Single(r => r.id == metric);
            return new DashboardChart { id = id, title = title, group = group, kind = "bar", xLabel = "A / B", yLabel = m.a.unit, unit = m.a.unit,
                series = new List<ChartSeries> { new ChartSeries { slot="A", label="A", points=new List<ChartPoint>{ new ChartPoint { x=0,y=m.a.value,state=m.a.value.HasValue?"Detected":"Missing",reason=m.a.reason } } },
                    new ChartSeries { slot="B",label="B",points=new List<ChartPoint>{new ChartPoint{x=1,y=m.b.value,state=m.b.value.HasValue?"Detected":"Missing",reason=m.b.reason}} } } };
        }
        private static BallAnalysis MissingBall() => new BallAnalysis { Values = Enum.GetValues(typeof(BallMetric)).Cast<BallMetric>().ToDictionary(m => m,
            m => new MeasurementResult(m.ToString().EndsWith("Kmh",StringComparison.Ordinal)?"km/h":m.ToString().EndsWith("Mps",StringComparison.Ordinal)?"m/s":m.ToString().EndsWith("Mph",StringComparison.Ordinal)?"mph":
                m==BallMetric.DetectionRate||m==BallMetric.TrackingSuccessRate?"%":m==BallMetric.BallReleaseTime||m==BallMetric.BallMinusPoseReleaseSeconds?"s":m==BallMetric.CalibratedReleaseX||m==BallMetric.CalibratedReleaseY?"m":m==BallMetric.SpeedEvidenceScore?"score":m==BallMetric.ProjectedPixelSpeed?"px/playback-s":"frame", "공 추적 JSON을 불러오지 않았습니다.")) };
        private static MeasurementResult Restore(DisplayValue v)
        {
            var r = v.value.HasValue ? new MeasurementResult(v.value.Value,v.unit,confidence:v.confidence,basis:string.IsNullOrEmpty(v.basis)?null:v.basis,manual:v.manual) : new MeasurementResult(v.unit,v.reason);
            r.Limitation=v.limitation;
            if(Enum.TryParse(v.status,out MeasurementStatus status)) r.Quality=new MeasurementQuality(status,v.confidence??0,0,0,0,0,new[]{v.reason});
            return r;
        }
        private static PitchAnalysis RestorePose(DashboardSlot s)
        {
            var values=Enum.GetValues(typeof(Metric)).Cast<Metric>().ToDictionary(m=>m,m=>Restore(s.poseValues[(int)m]));
            var p=new PitchingMetrics(new Dictionary<PitchingPhase,PitchingEvent>(),values);
            return new PitchAnalysis(Enum.TryParse(s.source,out PoseDataSource source)?source:PoseDataSource.Unspecified,s.cameraId,p,p,s.diagnostics);
        }
        private static BallAnalysis RestoreBall(DashboardSlot s) => new BallAnalysis { ComparisonBasis=string.IsNullOrEmpty(s.ballComparisonBasis)?null:s.ballComparisonBasis,
            Release=new BallReleaseResult{status=s.ballReleaseMethod}, Values=Enum.GetValues(typeof(BallMetric)).Cast<BallMetric>().ToDictionary(m=>m,m=>Restore(s.ballValues[(int)m])) };
    }
}
