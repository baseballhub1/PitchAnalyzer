using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using PitchAnalyzer.Core.Models;
using PitchAnalyzer.Core.Presentation;
using UnityEngine;
using UnityEngine.UI;

namespace PitchAnalyzer.Unity
{
    public sealed class ComparisonTableUI : MonoBehaviour
    {
        [Serializable]
        public sealed class Row
        {
            public Text metric;
            public Text a;
            public Text b;
            public Text difference;
            public bool IsConfigured => metric && a && b && difference;
        }

        private static readonly Metric[] DisplayOrder =
        {
            Metric.TimeToEstimatedRelease, Metric.TotalTime, Metric.TimeToPeakLegLift,
            Metric.MaxAnkleHeight, Metric.MaxKneeHeight, Metric.EstimatedReleaseHeight,
            Metric.RelativeStride, Metric.EstimatedReleaseElbowAngle, Metric.EstimatedReleaseTorsoTilt
        };

        [SerializeField] private Row[] rows;
        private Row releaseArm;
        private readonly Dictionary<Metric, Row> extraRows = new Dictionary<Metric, Row>();
        [SerializeField] private Text source;
        [SerializeField] private Text details;
        [SerializeField] private Button detailsButton;

        public bool IsConfigured => rows != null && rows.Length == DisplayOrder.Length &&
            Array.TrueForAll(rows, row => row != null && row.IsConfigured) && source && details && detailsButton;

        public void Configure(Row[] tableRows, Text sourceLabel, Text detailsLabel, Button toggle)
        {
            rows = tableRows;
            source = sourceLabel;
            details = detailsLabel;
            detailsButton = toggle;
            Clear();
        }

        public void Clear()
        {
            if (!IsConfigured) return;
            source.text = "결과 없음";
            details.text = "";
            details.gameObject.SetActive(false);
            detailsButton.gameObject.SetActive(false);
            if (releaseArm != null) releaseArm.metric.transform.parent.gameObject.SetActive(false);
            foreach (var extra in extraRows.Values) extra.metric.transform.parent.gameObject.SetActive(false);
            for (int i = 0; i < rows.Length; i++)
            {
                rows[i].metric.text = Label(DisplayOrder[i]);
                rows[i].a.text = rows[i].b.text = rows[i].difference.text = "—";
            }
        }

        public void Show(ComparisonResult result)
        {
            Clear();
            if (!IsConfigured) return;
            source.text = $"A: {Source(result.A.Source)}   ·   B: {Source(result.B.Source)}\n영상에 투영된 2D 측정값";
            var notes = new StringBuilder();
            foreach (var item in new[] { ("A", result.A), ("B", result.B) })
            {
                if (item.Item2.TimingBasis == null) continue;
                var clock = item.Item2.TimingBasis == "capture time" ? "촬영 배율 보정 시간" : "영상 재생 시간";
                var basis = item.Item2.Raw.Values[Metric.MaxKneeHeight].Basis ?? item.Item2.Raw.Values[Metric.EstimatedReleaseHeight].Basis;
                notes.AppendLine($"{item.Item1} · {clock}" + (basis == "nose-to-ground proxy" ? " · 코–지면 높이 대리 기준" :
                    basis == "manual projected stature" ? " · 수동 정수리–지면 기준" : ""));
            }
            if (!string.IsNullOrEmpty(result.CameraWarning))
                notes.AppendLine("촬영 조건이 다르거나 확인되지 않아 비교 신뢰도가 낮을 수 있습니다.");

            foreach (var value in new ComparisonViewModel(result.A, result.B, result.UsesFilteredData).Comparison.Rows)
            {
                int index = Array.IndexOf(DisplayOrder, value.Metric);
                var row = index >= 0 ? rows[index] : value.Metric == Metric.EstimatedReleaseArmAngle ? GetReleaseArmRow() : GetExtraRow(value.Metric);
                row.a.text = Format(value.A);
                row.b.text = Format(value.B);
                if (!value.Difference.Success && value.A.Success && value.B.Success)
                    notes.AppendLine($"{row.metric.text} 차이 · {value.Difference.FailureReason}");
                row.difference.text = Format(value.Difference, true);
                if (!value.A.Success) notes.AppendLine($"{row.metric.text} A · {value.A.FailureReason}");
                if (!value.B.Success) notes.AppendLine($"{row.metric.text} B · {value.B.FailureReason}");
                foreach (var item in new[] { ("A", value.A), ("B", value.B) })
                {
                    var q = item.Item2.Quality;
                    notes.AppendLine($"{value.Metric} {item.Item1} · {ComparisonViewModel.StatusLabel(item.Item2.Status)} · 근거점수 {q?.Score:F2}");
                    if (q != null) foreach (var reason in q.Reasons) notes.AppendLine(reason);
                    if (item.Item2.Limitation != null) notes.AppendLine(item.Item2.Limitation);
                }
            }
            AddDiagnostics(notes, "A", result.A);
            AddDiagnostics(notes, "B", result.B);
            details.text = notes.ToString().TrimEnd();
            detailsButton.gameObject.SetActive(details.text.Length > 0);
            details.gameObject.SetActive(!string.IsNullOrEmpty(result.CameraWarning));
        }

        private Row GetExtraRow(Metric metric)
        {
            if (!extraRows.TryGetValue(metric, out var row))
            {
                var template = rows[rows.Length - 1].metric.transform.parent;
                var obj = Instantiate(template.gameObject, template.parent);
                obj.name = metric.ToString();
                obj.transform.SetSiblingIndex(template.GetSiblingIndex() + 1);
                row = new Row { metric = obj.transform.Find("Metric").GetComponent<Text>(),
                    a = obj.transform.Find("A").GetComponent<Text>(), b = obj.transform.Find("B").GetComponent<Text>(),
                    difference = obj.transform.Find("Difference").GetComponent<Text>() };
                extraRows.Add(metric, row);
            }
            row.metric.text = Label(metric);
            row.metric.transform.parent.gameObject.SetActive(true);
            return row;
        }

        private Row GetReleaseArmRow()
        {
            if (releaseArm == null)
            {
                var sourceRow = rows[rows.Length - 1].metric.transform.parent;
                var obj = Instantiate(sourceRow.gameObject, sourceRow.parent);
                obj.name = "Release Arm Angle";
                obj.transform.SetSiblingIndex(sourceRow.GetSiblingIndex());
                releaseArm = new Row
                {
                    metric = obj.transform.Find("Metric").GetComponent<Text>(),
                    a = obj.transform.Find("A").GetComponent<Text>(),
                    b = obj.transform.Find("B").GetComponent<Text>(),
                    difference = obj.transform.Find("Difference").GetComponent<Text>()
                };
                releaseArm.metric.text = "팔 각도 (릴리스 추정)";
            }
            releaseArm.metric.transform.parent.gameObject.SetActive(true);
            return releaseArm;
        }

        public string DisplayedValue(Metric metric, int column)
        {
            int index = Array.IndexOf(DisplayOrder, metric);
            if (!IsConfigured || index < 0) return null;
            var row = rows[index];
            return column == 0 ? row.a.text : column == 1 ? row.b.text : row.difference.text;
        }

        public void ToggleDetails()
        {
            if (details && !string.IsNullOrEmpty(details.text)) details.gameObject.SetActive(!details.gameObject.activeSelf);
        }

        private static void AddDiagnostics(StringBuilder notes, string slot, PitchAnalysis analysis)
        {
            var unique = new HashSet<string>();
            foreach (var phase in analysis.Raw.Events.Values)
                if (!phase.Success && unique.Add(phase.FailureReason))
                    notes.AppendLine($"{slot} {phase.Phase} · {phase.FailureReason}");
            if (analysis.Source == PoseDataSource.MediaPipe)
            {
                foreach (var phase in analysis.Raw.Events.Values)
                    if (phase.Success) notes.AppendLine($"{slot} {phase.Phase} · {phase.FrameNumber}번 · {phase.TimestampSeconds:F3}초" +
                        (phase.IsManual ? " · 수동" : " · 자동"));
                foreach (var metric in new[] { Metric.MaxAnkleHeight, Metric.MaxKneeHeight, Metric.EstimatedReleaseArmAngle })
                {
                    var raw = analysis.Raw.Values[metric];
                    var filtered = analysis.Filtered.Values[metric];
                    if (raw.Success && filtered.Success)
                        notes.AppendLine($"{slot} {Label(metric)} · 원본 {Format(raw)} / 보정 {Format(filtered)}");
                }
                if (analysis.Interpolated.Count > 0)
                    notes.AppendLine($"{slot} · 보정 좌표 {analysis.Interpolated.Count}개 (원본 JSON 보존)");
            }
            int displayed = 0;
            foreach (var note in analysis.Diagnostics)
            {
                if (!unique.Add(note)) continue;
                if (displayed++ == 8) { notes.AppendLine($"{slot} · 추가 진단 정보가 있습니다."); break; }
                notes.AppendLine($"{slot} · {note}");
            }
        }

        private static string Format(MeasurementResult result, bool difference = false)
        {
            if (!result.Value.HasValue) return "측정 불가";
            var unit = result.Unit == "s" ? "초" : result.Unit;
            var format = difference ? "+0.00;-0.00;0.00" : "0.00";
            return result.Value.Value.ToString(format, CultureInfo.InvariantCulture) + unit + (result.IsManual ? " · 수동" : "");
        }

        private static string Source(PoseDataSource source)
        {
            switch (source)
            {
                case PoseDataSource.Synthetic: return "가상 데이터";
                case PoseDataSource.MediaPipe: return "영상 관절 데이터";
                default: return "출처 미지정";
            }
        }

        private static string Label(Metric metric)
        {
            switch (metric)
            {
                case Metric.TimeToEstimatedRelease: return "투구 시간 (릴리스 추정까지)";
                case Metric.TotalTime: return "전체 동작 시간";
                case Metric.TimeToPeakLegLift: return "최대 레그킥 도달 시간";
                case Metric.MaxAnkleHeight: return "최대 발목 높이";
                case Metric.MaxKneeHeight: return "최대 무릎 높이";
                case Metric.EstimatedReleaseHeight: return "릴리스 추정 높이";
                case Metric.RelativeStride: return "상대 보폭";
                case Metric.EstimatedReleaseElbowAngle: return "팔꿈치 각도 (릴리스 추정)";
                case Metric.EstimatedReleaseTorsoTilt: return "상체 기울기 (릴리스 추정)";
                case Metric.ReleaseShoulderLineAngle: return "어깨선 각도 (2D 투영)";
                case Metric.ReleasePelvisLineAngle: return "골반선 각도 (2D 투영)";
                case Metric.ReleaseShoulderPelvisSeparation: return "어깨–골반선 차이 (2D 투영)";
                case Metric.ReleasePelvisOffsetX: return "골반 기준 릴리스 좌우 위치";
                case Metric.FootPlantKneeAngle: return "앞발 착지 무릎 각도";
                case Metric.PeakLegLiftKneeAngle: return "최대 레그킥 무릎 각도";
                default: return metric.ToString();
            }
        }
    }
}
