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
            bool comparable = a.Unit == b.Unit && a.Basis == b.Basis;
            Difference = a.Success && b.Success && comparable
                ? new MeasurementResult(b.Value!.Value - a.Value!.Value, a.Unit == "%" ? "%p" : a.Unit)
                : new MeasurementResult(a.Unit == "%" ? "%p" : a.Unit, !a.Success || !b.Success ? "A or B measurement unavailable." : "Normalization or timing basis differs.");
            if (Difference.Success && a.Quality != null && b.Quality != null)
            {
                var status = a.Status == MeasurementStatus.NeedsManualCorrection || b.Status == MeasurementStatus.NeedsManualCorrection
                    ? MeasurementStatus.NeedsManualCorrection
                    : a.Status == MeasurementStatus.LowConfidence || b.Status == MeasurementStatus.LowConfidence
                        ? MeasurementStatus.LowConfidence : MeasurementStatus.Measured;
                Difference.Quality = new MeasurementQuality(status, System.Math.Min(a.Quality.Score, b.Quality.Score),
                    System.Math.Min(a.Quality.DetectionRate, b.Quality.DetectionRate), System.Math.Min(a.Quality.JointConfidence, b.Quality.JointConfidence),
                    System.Math.Min(a.Quality.Continuity, b.Quality.Continuity), System.Math.Min(a.Quality.EventClarity, b.Quality.EventClarity),
                    new[] { "Comparison inherits the weaker input evidence; camera perspective still requires review." });
            }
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
