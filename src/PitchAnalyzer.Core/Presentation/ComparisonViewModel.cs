using System.Collections.Generic;
using PitchAnalyzer.Core.Comparison;
using PitchAnalyzer.Core.Models;

namespace PitchAnalyzer.Core.Presentation
{
    // Shared by console and Unity. No UnityEngine or scene dependencies.
    public sealed class ComparisonViewModel
    {
        public ComparisonViewModel(PitchAnalysis a, PitchAnalysis b, bool filtered = false)
        {
            Comparison = new VideoComparisonAnalyzer().Compare(a, b, filtered, includeAllMetrics: true);
            EventsA = (filtered ? a.Filtered : a.Raw).Events;
            EventsB = (filtered ? b.Filtered : b.Raw).Events;
            AnglesA = filtered ? a.FilteredAngles : a.RawAngles;
            AnglesB = filtered ? b.FilteredAngles : b.RawAngles;
        }
        public ComparisonResult Comparison { get; }
        public IReadOnlyDictionary<PitchingPhase, PitchingEvent> EventsA { get; }
        public IReadOnlyDictionary<PitchingPhase, PitchingEvent> EventsB { get; }
        public IReadOnlyList<AngleSample> AnglesA { get; }
        public IReadOnlyList<AngleSample> AnglesB { get; }
        public static string StatusLabel(MeasurementStatus status) => status switch
        {
            MeasurementStatus.Measured => "측정 성공", MeasurementStatus.LowConfidence => "낮은 신뢰도",
            MeasurementStatus.NeedsManualCorrection => "수동 보정 필요", _ => "측정 불가"
        };
    }
}
