using PitchAnalyzer.Core.Models;
using PitchAnalyzer.Core.Utilities;

namespace PitchAnalyzer.Core.Analysis
{
    internal static class AngleAnalyzer
    {
        internal static MeasurementResult BodyLine(Frame? frame, LandmarkType left, LandmarkType right)
        {
            if (frame == null || !frame.Points.TryGetValue(left, out var a) || !frame.Points.TryGetValue(right, out var b))
                return new MeasurementResult("°", "Bilateral body landmarks unavailable.");
            var axis = b - a;
            if (axis.Length < .015) return new MeasurementResult("°", "Body line is foreshortened; camera view cannot resolve it.");
            // An undirected line: invariant to swapping anatomical endpoints, range [-90, 90).
            double angle = System.Math.Atan2(-axis.Y, axis.X) * 180 / System.Math.PI;
            angle = (angle + 270) % 180 - 90;
            return new MeasurementResult(angle, "°", frame.Number, axis.Confidence, frame.Time,
                "projected 2D body line", frame.Manual.Contains(left) || frame.Manual.Contains(right));
        }

        internal static MeasurementResult Separation(Frame? frame)
        {
            var shoulder = BodyLine(frame, LandmarkType.LeftShoulder, LandmarkType.RightShoulder);
            var pelvis = BodyLine(frame, LandmarkType.LeftHip, LandmarkType.RightHip);
            if (!shoulder.Success || !pelvis.Success)
                return new MeasurementResult("°", "Shoulder or pelvis line unavailable or foreshortened.");
            double delta = System.Math.Abs(shoulder.Value!.Value - pelvis.Value!.Value);
            return new MeasurementResult(System.Math.Min(delta, 180 - delta), "°", frame!.Number,
                System.Math.Min(shoulder.Confidence!.Value, pelvis.Confidence!.Value), frame.Time,
                "projected 2D body line", shoulder.IsManual || pelvis.IsManual);
        }

        internal static MeasurementResult Joint(Frame? frame, LandmarkType first, LandmarkType vertex, LandmarkType last)
        {
            if (frame != null && frame.Points.TryGetValue(first, out var a) &&
                frame.Points.TryGetValue(vertex, out var b) && frame.Points.TryGetValue(last, out var c))
                return Measure(frame, a - b, c - b).At(frame.Time,
                    frame.Manual.Contains(first) || frame.Manual.Contains(vertex) || frame.Manual.Contains(last));
            return new MeasurementResult("°", "Joint landmarks unavailable.");
        }

        internal static MeasurementResult Arm(Frame? frame, PitchJoints joints)
        {
            if (frame != null && frame.Points.TryGetValue(joints.Shoulder, out var shoulder) &&
                frame.Points.TryGetValue(joints.Wrist, out var wrist))
            {
                var direction = wrist - shoulder;
                if (direction.Length > 1e-9)
                    return new MeasurementResult(System.Math.Atan2(-direction.Y, System.Math.Abs(direction.X)) * 180 / System.Math.PI,
                        "°", frame.Number, direction.Confidence, frame.Time,
                        manual: frame.Manual.Contains(joints.Shoulder) || frame.Manual.Contains(joints.Wrist));
            }
            return new MeasurementResult("°", "Shoulder or wrist unavailable.");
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
