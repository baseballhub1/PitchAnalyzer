namespace PitchAnalyzer.Core.Models
{
    public sealed class MotionSample
    {
        internal MotionSample(int frame, double? time, MeasurementResult wx, MeasurementResult wy, MeasurementResult knee, MeasurementResult ankle,
            string wristState, string kneeState, string ankleState)
        { FrameNumber = frame; TimestampSeconds = time; WristX = wx; WristY = wy; KneeHeight = knee; AnkleHeight = ankle;
            WristState = wristState; KneeState = kneeState; AnkleState = ankleState; }
        public int FrameNumber { get; }
        public double? TimestampSeconds { get; }
        public MeasurementResult WristX { get; }
        public MeasurementResult WristY { get; }
        public MeasurementResult KneeHeight { get; }
        public MeasurementResult AnkleHeight { get; }
        public string WristState { get; }
        public string KneeState { get; }
        public string AnkleState { get; }
    }
}
