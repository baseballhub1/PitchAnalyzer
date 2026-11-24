using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using PitchAnalyzer.Core.Models;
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
            if (!string.IsNullOrEmpty(result.CameraWarning))
                notes.AppendLine("촬영 조건이 다르거나 확인되지 않아 비교 신뢰도가 낮을 수 있습니다.");

            foreach (var value in result.Rows)
            {
                int index = Array.IndexOf(DisplayOrder, value.Metric);
                if (index < 0) continue;
                var row = rows[index];
                row.a.text = Format(value.A);
                row.b.text = Format(value.B);
                row.difference.text = Format(value.Difference, true);
                if (!value.A.Success) notes.AppendLine($"{row.metric.text} A · {value.A.FailureReason}");
                if (!value.B.Success) notes.AppendLine($"{row.metric.text} B · {value.B.FailureReason}");
            }
            AddDiagnostics(notes, "A", result.A);
            AddDiagnostics(notes, "B", result.B);
            details.text = notes.ToString().TrimEnd();
            detailsButton.gameObject.SetActive(details.text.Length > 0);
            details.gameObject.SetActive(!string.IsNullOrEmpty(result.CameraWarning));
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
            return result.Value.Value.ToString(format, CultureInfo.InvariantCulture) + unit;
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
                default: return metric.ToString();
            }
        }
    }
}
