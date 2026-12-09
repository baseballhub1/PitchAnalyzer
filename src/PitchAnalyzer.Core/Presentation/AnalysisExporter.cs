using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using PitchAnalyzer.Core.Models;

namespace PitchAnalyzer.Core.Presentation
{
    public static class AnalysisExporter
    {
        public static string Csv(ComparisonViewModel model)
        {
            var text = new StringBuilder("Metric,Slot,Value,Unit,Status,EvidenceScore,DetectionRate,JointConfidence,Continuity,EventClarity,Frame,Time,Basis,Manual,Reason,Limitation\r\n");
            foreach (var row in model.Comparison.Rows)
                foreach (var pair in new[] { ("A", row.A), ("B", row.B), ("B-A", row.Difference) })
                {
                    var v = pair.Item2;
                    var q = v.Quality;
                    var fields = new object?[] { row.Metric, pair.Item1, v.Value, v.Unit, v.Status, q?.Score,
                        q?.DetectionRate, q?.JointConfidence, q?.Continuity, q?.EventClarity, v.FrameNumber,
                        v.TimestampSeconds, v.Basis, v.IsManual,
                        string.Join("; ", (q?.Reasons ?? Array.Empty<string>()).Concat(v.FailureReason == null ? Array.Empty<string>() : new[] { v.FailureReason })), v.Limitation };
                    text.AppendLine(string.Join(",", fields.Select(f => Quote(Convert.ToString(f, CultureInfo.InvariantCulture) ?? ""))));
                }
            return text.ToString();
        }

        public static string Json(ComparisonViewModel model)
        {
            var c = model.Comparison;
            var root = Map("schemaVersion", 1, "usesFilteredData", c.UsesFilteredData, "cameraWarning", c.CameraWarning,
                "evidenceNotice", "Scores describe evidence quality, not accuracy probability. Synthetic inputs do not validate real video accuracy.",
                "a", Analysis(c.A), "b", Analysis(c.B), "comparison", c.Rows.Select(r => Map("metric", r.Metric.ToString(),
                    "a", Value(r.A), "b", Value(r.B), "difference", Value(r.Difference))).ToArray());
            var text = new StringBuilder();
            Write(text, root);
            return text.ToString();
        }

        private static object Analysis(PitchAnalysis a) => Map("source", a.Source.ToString(), "cameraSetupId", a.CameraSetupId,
            "timingBasis", a.TimingBasis, "diagnostics", a.Diagnostics, "raw", Metrics(a.Raw), "filtered", Metrics(a.Filtered),
            "jointQuality", a.JointQuality.Select(j => Map("joint", j.Joint.ToString(), "detectionRate", j.DetectionRate, "meanConfidence", j.MeanConfidence)).ToArray(),
            "rawAngles", Angles(a.RawAngles), "filteredAngles", Angles(a.FilteredAngles));
        private static object Angles(IReadOnlyList<AngleSample> samples) => samples.Select(s => Map("frame", s.FrameNumber,
            "time", s.TimestampSeconds, "elbow", Value(s.Elbow), "knee", Value(s.Knee), "torso", Value(s.Torso),
            "shoulder", Value(s.Shoulder), "pelvis", Value(s.Pelvis))).ToArray();
        private static object Metrics(PitchingMetrics m) => Map("events", m.Events.Values.Select(e => Map("phase", e.Phase.ToString(),
            "frame", e.FrameNumber, "time", e.TimestampSeconds, "confidence", e.Confidence, "manual", e.IsManual, "failureReason", e.FailureReason)).ToArray(),
            "measurements", m.Values.Select(v => Map("metric", v.Key.ToString(), "result", Value(v.Value))).ToArray());
        private static object Value(MeasurementResult v) => Map("value", v.Value, "unit", v.Unit, "status", v.Status.ToString(),
            "frame", v.FrameNumber, "time", v.TimestampSeconds, "confidence", v.Confidence, "manual", v.IsManual, "basis", v.Basis,
            "failureReason", v.FailureReason, "limitation", v.Limitation, "quality", v.Quality == null ? null :
                Map("score", v.Quality.Score, "detectionRate", v.Quality.DetectionRate, "jointConfidence", v.Quality.JointConfidence,
                    "continuity", v.Quality.Continuity, "eventClarity", v.Quality.EventClarity, "reasons", v.Quality.Reasons));
        private static Dictionary<string, object?> Map(params object?[] fields)
        {
            var map = new Dictionary<string, object?>();
            for (int i = 0; i < fields.Length; i += 2) map.Add((string)fields[i]!, fields[i + 1]);
            return map;
        }
        private static string Quote(string text) => "\"" + text.Replace("\"", "\"\"") + "\"";
        private static void Write(StringBuilder output, object? value)
        {
            if (value == null) { output.Append("null"); return; }
            if (value is string text)
            {
                output.Append('"');
                foreach (char c in text)
                    if (c == '"' || c == '\\') output.Append('\\').Append(c);
                    else if (c < 32) output.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    else output.Append(c);
                output.Append('"'); return;
            }
            if (value is bool flag) { output.Append(flag ? "true" : "false"); return; }
            if (value is IDictionary<string, object?> map)
            {
                output.Append('{'); bool first = true;
                foreach (var entry in map) { if (!first) output.Append(','); first = false; Write(output, entry.Key); output.Append(':'); Write(output, entry.Value); }
                output.Append('}'); return;
            }
            if (value is IEnumerable list)
            {
                output.Append('['); bool first = true;
                foreach (var item in list) { if (!first) output.Append(','); first = false; Write(output, item); }
                output.Append(']'); return;
            }
            if (value is double number && (double.IsNaN(number) || double.IsInfinity(number))) { output.Append("null"); return; }
            output.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
        }
    }
}
