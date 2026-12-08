using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Text;
using PitchAnalyzer.Core.Models;

namespace PitchAnalyzer.Core.BallTracking
{
    public sealed class BallReportValue
    {
        public double? value, evidenceScore;
        public string unit = "", status = "", reason = "";
        public string? basis, limitation;
        public static BallReportValue From(MeasurementResult v) => new BallReportValue { value = v.Value, unit = v.Unit,
            status = v.Status.ToString(), evidenceScore = v.Quality?.Score, basis = v.Basis, limitation = v.Limitation,
            reason = string.Join("; ", (v.Quality?.Reasons ?? Array.Empty<string>()).Concat(v.FailureReason == null ? Array.Empty<string>() : new[] { v.FailureReason })) };
    }
    public sealed class BallReportRow
    {
        public string metric = "";
        public BallReportValue a = new BallReportValue(), b = new BallReportValue(), difference = new BallReportValue();
    }
    public sealed class BallComparisonReport
    {
        public int schemaVersion = 1;
        public string evidenceNotice = "Conditional estimates; scores are not accuracy probabilities. Real baseball validation is pending.";
        public BallReleaseResult releaseA = new BallReleaseResult(), releaseB = new BallReleaseResult();
        public int? speedStartFrameA, speedEndFrameA, speedStartFrameB, speedEndFrameB;
        public double? speedUncertaintyMpsA, speedUncertaintyMpsB;
        public string? comparisonBasisA, comparisonBasisB;
        public List<string> diagnosticsA = new List<string>(), diagnosticsB = new List<string>();
        public List<BallReportRow> rows = new List<BallReportRow>();
    }

    public static class BallReportExporter
    {
        public static BallComparisonReport Report(BallAnalysis a, BallAnalysis b) => new BallComparisonReport {
            releaseA = a.Release, releaseB = b.Release,
            speedStartFrameA = a.SpeedStartFrame, speedEndFrameA = a.SpeedEndFrame,
            speedStartFrameB = b.SpeedStartFrame, speedEndFrameB = b.SpeedEndFrame,
            speedUncertaintyMpsA = a.SpeedUncertaintyMps, speedUncertaintyMpsB = b.SpeedUncertaintyMps,
            comparisonBasisA = a.ComparisonBasis, comparisonBasisB = b.ComparisonBasis,
            diagnosticsA = a.Diagnostics.ToList(), diagnosticsB = b.Diagnostics.ToList(),
            rows = BallComparisonAnalyzer.Compare(a, b).Select(r => new BallReportRow { metric = r.Metric.ToString(),
                a = BallReportValue.From(r.A), b = BallReportValue.From(r.B), difference = BallReportValue.From(r.Difference) }).ToList() };

        public static string Json(BallAnalysis a, BallAnalysis b)
        {
            using (var stream = new MemoryStream())
            {
                new DataContractJsonSerializer(typeof(BallComparisonReport)).WriteObject(stream, Report(a, b));
                return Encoding.UTF8.GetString(stream.ToArray());
            }
        }
        public static string Csv(BallAnalysis a, BallAnalysis b)
        {
            var output = new StringBuilder("Metric,Slot,Value,Unit,Status,EvidenceScore,Basis,Reason,Limitation\r\n");
            foreach (var row in Report(a, b).rows)
                foreach (var slot in new[] { ("A", row.a), ("B", row.b), ("B-A", row.difference) })
                {
                    var v = slot.Item2;
                    output.AppendLine(string.Join(",", new object?[] { row.metric, slot.Item1, v.value, v.unit, v.status, v.evidenceScore, v.basis, v.reason, v.limitation }
                        .Select(f => "\"" + (Convert.ToString(f, CultureInfo.InvariantCulture) ?? "").Replace("\"", "\"\"") + "\"")));
                }
            return output.ToString();
        }
    }
}
