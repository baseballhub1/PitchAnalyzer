using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace PitchAnalyzer.Core.Dashboard
{
    public static class DashboardReport
    {
        public static string Html(DashboardDocument document)
        {
            DashboardJson.Validate(document);
            using(var stream=typeof(DashboardReport).Assembly.GetManifestResourceStream("PitchAnalyzer.Core.Dashboard.Web.dashboard.html"))
            using(var reader=new StreamReader(stream??throw new InvalidOperationException("Dashboard template missing."),Encoding.UTF8))
            {
                string json=DashboardJson.Write(DashboardJson.PublicReport(document)).Replace("<","\\u003c").Replace(">","\\u003e").Replace("&","\\u0026").Replace("\u2028","\\u2028").Replace("\u2029","\\u2029");
                return reader.ReadToEnd().Replace("__DASHBOARD_DATA__",json);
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
