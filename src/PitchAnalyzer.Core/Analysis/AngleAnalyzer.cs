using PitchAnalyzer.Core.Models;
using PitchAnalyzer.Core.Utilities;

namespace PitchAnalyzer.Core.Analysis
{
    internal static class AngleAnalyzer
    {
        internal static MeasurementResult Joint(Frame? frame, LandmarkType first, LandmarkType vertex, LandmarkType last)
        {
            if (frame != null && frame.Points.TryGetValue(first, out var a) &&
                frame.Points.TryGetValue(vertex, out var b) && frame.Points.TryGetValue(last, out var c))
                return Measure(frame, a - b, c - b);
            return new MeasurementResult("°", "Joint landmarks unavailable.");
        }

        internal static MeasurementResult Torso(Frame? frame)
        {
            if (frame != null && frame.Points.TryGetValue(LandmarkType.LeftShoulder, out var ls) &&
                frame.Points.TryGetValue(LandmarkType.RightShoulder, out var rs) &&
                frame.Points.TryGetValue(LandmarkType.LeftHip, out var lh) &&
                frame.Points.TryGetValue(LandmarkType.RightHip, out var rh))
                return Measure(frame, Point.Midpoint(ls, rs) - Point.Midpoint(lh, rh), new Point(0, -1));
            return new MeasurementResult("°", "Torso landmarks unavailable.");
        }

        private static MeasurementResult Measure(Frame frame, Point a, Point b)
        {
            double? angle = GeometryUtils.Angle(a, b);
            return angle.HasValue ? new MeasurementResult(angle.Value, "°", frame.Number,
                System.Math.Min(a.Confidence, b.Confidence)) : new MeasurementResult("°", "Degenerate joint vector.");
        }
    }

    internal sealed class PitchJoints
    {
        public PitchJoints(ThrowingHand hand) { Right = hand == ThrowingHand.Right; }
        public bool Right { get; }
        public LandmarkType Shoulder => Right ? LandmarkType.RightShoulder : LandmarkType.LeftShoulder;
        public LandmarkType Elbow => Right ? LandmarkType.RightElbow : LandmarkType.LeftElbow;
        public LandmarkType Wrist => Right ? LandmarkType.RightWrist : LandmarkType.LeftWrist;
        public LandmarkType FrontHip => Right ? LandmarkType.LeftHip : LandmarkType.RightHip;
        public LandmarkType FrontKnee => Right ? LandmarkType.LeftKnee : LandmarkType.RightKnee;
        public LandmarkType FrontAnkle => Right ? LandmarkType.LeftAnkle : LandmarkType.RightAnkle;
        public LandmarkType RearAnkle => Right ? LandmarkType.RightAnkle : LandmarkType.LeftAnkle;
    }
}
