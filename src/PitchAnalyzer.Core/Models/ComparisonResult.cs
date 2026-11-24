using System.Collections.Generic;

namespace PitchAnalyzer.Core.Models
{
    public sealed class ComparisonRow
    {
        internal ComparisonRow(Metric metric, MeasurementResult a, MeasurementResult b)
        {
            Metric = metric;
            A = a;
            B = b;
            Difference = a.Success && b.Success
                ? new MeasurementResult(b.Value!.Value - a.Value!.Value, a.Unit == "%" ? "%p" : a.Unit)
                : new MeasurementResult(a.Unit == "%" ? "%p" : a.Unit, "A or B measurement unavailable.");
        }

        public Metric Metric { get; }
        public MeasurementResult A { get; }
        public MeasurementResult B { get; }
        public MeasurementResult Difference { get; }
    }

    public sealed class ComparisonResult
    {
        internal ComparisonResult(PitchAnalysis a, PitchAnalysis b, IReadOnlyList<ComparisonRow> rows,
            string? cameraWarning, bool usesFilteredData)
        {
            A = a;
            B = b;
            Rows = rows;
            CameraWarning = cameraWarning;
            UsesFilteredData = usesFilteredData;
        }

        public PitchAnalysis A { get; }
        public PitchAnalysis B { get; }
        public IReadOnlyList<ComparisonRow> Rows { get; }
        public string? CameraWarning { get; }
        public bool UsesFilteredData { get; }
    }
}
