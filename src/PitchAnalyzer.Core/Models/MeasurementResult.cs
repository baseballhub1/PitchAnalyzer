namespace PitchAnalyzer.Core.Models
{
    public sealed class MeasurementResult
    {
        internal MeasurementResult(double value, string unit, int? frameNumber = null, double? confidence = null,
            double? timestamp = null, string? basis = null, bool manual = false)
        {
            Value = value;
            Unit = unit;
            FrameNumber = frameNumber;
            Confidence = confidence;
            TimestampSeconds = timestamp;
            Basis = basis;
            IsManual = manual;
        }

        internal MeasurementResult(string unit, string failureReason)
        {
            Unit = unit;
            FailureReason = failureReason;
        }

        public double? Value { get; }
        public string Unit { get; }
        public int? FrameNumber { get; }
        public double? Confidence { get; }
        public double? TimestampSeconds { get; }
        public string? Basis { get; }
        public bool IsManual { get; }
        public MeasurementQuality? Quality { get; internal set; }
        public string? Limitation { get; internal set; }
        public MeasurementStatus Status => Quality?.Status ?? (Success ? MeasurementStatus.Measured : MeasurementStatus.Unavailable);
        internal MeasurementResult At(double? timestamp, bool manual, string? basis = null) =>
            Success ? new MeasurementResult(Value!.Value, Unit, FrameNumber, Confidence, timestamp, basis ?? Basis, manual || IsManual) : this;
        public bool Success => Value.HasValue;
        public string? FailureReason { get; }
    }
}
