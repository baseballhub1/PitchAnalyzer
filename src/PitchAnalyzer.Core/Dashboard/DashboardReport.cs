using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace PitchAnalyzer.Core.Dashboard
{
    public static class DashboardReport
    {
        public static string CoachingCsv(CoachingReport report)
        {
            var text=new StringBuilder("Section,Slot,Item,State,Unit,A,B,Change,FrameA,FrameB,Evidence,Basis,Rule,Review,ReferenceA,ReferenceB,ReferenceFrameA,ReferenceFrameB\r\n");
            Row("Summary","",report.summary);
            Row("Comparison basis","",report.comparisonBasis);
            foreach(var limit in report.limitations)Row("Limitation","",limit);
            foreach(var entry in new[]{("A",report.a),("B",report.b)})
            {
                foreach(var phase in entry.Item2.phases)
                {
                    Row("Phase",entry.Item1,phase.label,phase.duration.HasValue?"Observed":"Unavailable","s",phase.duration,null,null,
                        phase.startFrame,phase.endFrame,phase.evidence,phase.basis,null,string.IsNullOrEmpty(phase.reason)?phase.observation:phase.reason);
                    foreach(var f in phase.features)
                        Row(phase.label,entry.Item1,f.label,f.state,f.unit,f.first,f.last,f.change,f.firstFrame,f.lastFrame,f.evidence,
                            f.basis,"phase-observations",f.reason,f.peak,f.coverage,f.peakFrame);
                }
                foreach(var f in entry.Item2.findings)Finding("Finding",entry.Item1,f);
            }
            foreach(var f in report.comparisons)Finding("Comparison","A/B",f);
            foreach(var f in report.candidates)Finding("Candidate","",f);
            return text.ToString();

            void Finding(string section,string slot,CoachingFinding f)=>Row(section,slot,f.label,f.state,f.unit,f.valueA,f.valueB,f.difference,
                f.frameA,f.frameB,f.evidence,f.basis,f.rule,f.observation+" · "+f.review,f.referenceA,f.referenceB,f.referenceFrameA,f.referenceFrameB);
            void Row(params object?[] cells)
            {
                var fields=Enumerable.Range(0,18).Select(i=>i>=cells.Length?"":Convert.ToString(cells[i],CultureInfo.InvariantCulture)??"");
                text.AppendLine(string.Join(",",fields.Select(v=>"\""+v.Replace("\"","\"\"")+"\"")));
            }
        }
        public static string Html(DashboardDocument document)
        {
            DashboardJson.Validate(document);
            using(var stream=typeof(DashboardReport).Assembly.GetManifestResourceStream("PitchAnalyzer.Core.Dashboard.Web.dashboard.html"))
            using(var reader=new StreamReader(stream??throw new InvalidOperationException("Dashboard template missing."),Encoding.UTF8))
            using(var script=typeof(DashboardReport).Assembly.GetManifestResourceStream("PitchAnalyzer.Core.Dashboard.Web.coaching.js"))
            using(var coaching=new StreamReader(script??throw new InvalidOperationException("Coaching template missing."),Encoding.UTF8))
            using(var library=typeof(DashboardReport).Assembly.GetManifestResourceStream("PitchAnalyzer.Core.Dashboard.Web.library.js"))
            using(var libraryReader=new StreamReader(library??throw new InvalidOperationException("Library template missing."),Encoding.UTF8))
            {
                string json=DashboardJson.Write(DashboardJson.PublicReport(document)).Replace("<","\\u003c").Replace(">","\\u003e").Replace("&","\\u0026").Replace("\u2028","\\u2028").Replace("\u2029","\\u2029");
                return reader.ReadToEnd().Replace("__COACHING_SCRIPT__",coaching.ReadToEnd())
                    .Replace("__LIBRARY_SCRIPT__",libraryReader.ReadToEnd()).Replace("__DASHBOARD_DATA__",json);
            }
        }
        public static string Csv(DashboardDocument document)
        {
            var d=DashboardJson.PublicReport(document);
            var text=new StringBuilder("Metric,Slot,Value,Unit,Status,EvidenceScore,FailureReason,Limitation,BeforeValue,BeforeStatus,CaptureQuality,CameraView,ValidFrameFraction,JointDetectionFraction,BallTrackingFraction,PoseInterpolationFraction,BallInterpolationFraction,ReleaseEvidence,DistanceCalibration\r\n");
            foreach(var m in d.metrics)
            {
                var previous=d.beforeCorrection?.FirstOrDefault(row=>row.id==m.id);
                foreach(var slot in new[]{("A",m.a,previous?.a,d.a.captureQuality),("B",m.b,previous?.b,d.b.captureQuality),
                    ("B-A",m.difference,previous?.difference,(CaptureQuality?)null)})
                {
                    var q=slot.Item4;
                    text.AppendLine(string.Join(",",new object?[]{m.id,slot.Item1,slot.Item2.value,slot.Item2.unit,slot.Item2.status,
                        slot.Item2.confidence,slot.Item2.reason,slot.Item2.limitation,slot.Item3?.value,slot.Item3?.status,q?.overall,q?.cameraView,
                        q?.validFrames,q?.jointDetection,q?.ballTracking,q?.poseInterpolated,q?.ballInterpolated,q?.releaseEvidence,q?.calibration}
                        .Select(v=>"\""+(Convert.ToString(v,CultureInfo.InvariantCulture)??"").Replace("\"","\"\"")+"\"")));
                }
            }
            return text.ToString();
        }
    }
}
