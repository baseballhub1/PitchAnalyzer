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
            var d=DashboardJson.PublicReport(document);var text=new StringBuilder("Metric,Slot,Value,Unit,Status,EvidenceScore,FailureReason,Limitation\r\n");
            foreach(var m in d.metrics)foreach(var slot in new[]{("A",m.a),("B",m.b),("B-A",m.difference)})
                text.AppendLine(string.Join(",",new object?[]{m.id,slot.Item1,slot.Item2.value,slot.Item2.unit,slot.Item2.status,slot.Item2.confidence,slot.Item2.reason,slot.Item2.limitation}.Select(v=>"\""+(Convert.ToString(v,CultureInfo.InvariantCulture)??"").Replace("\"","\"\"")+"\"")));
            return text.ToString();
        }
    }
}
