namespace PitchAnalyzer.Core.Models
{
    public sealed class MeasurementResult
    {
        internal MeasurementResult(double value, string unit, int? frameNumber = null, double? confidence = null)
        {
            Value = value;
            Unit = unit;
            FrameNumber = frameNumber;
            Confidence = confidence;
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
        public bool Success => Value.HasValue;
        public string? FailureReason { get; }
    }
}
