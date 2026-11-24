using System;

namespace PitchAnalyzer.Core.Utilities
{
    internal readonly struct Point
    {
        public Point(double x, double y, double confidence = 1) { X = x; Y = y; Confidence = confidence; }
        public double X { get; }
        public double Y { get; }
        public double Confidence { get; }
        public double Length => Math.Sqrt(X * X + Y * Y);
        public static Point operator -(Point a, Point b) => new Point(a.X - b.X, a.Y - b.Y, Math.Min(a.Confidence, b.Confidence));
        public static Point Midpoint(Point a, Point b) => new Point((a.X + b.X) / 2, (a.Y + b.Y) / 2, Math.Min(a.Confidence, b.Confidence));
    }

    public static class GeometryUtils
    {
        internal static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

        public static double? AngleDegrees(double ax, double ay, double bx, double by)
        {
            var a = new Point(ax, ay);
            var b = new Point(bx, by);
            double lengthA = a.Length;
            double lengthB = b.Length;
            if (!Finite(lengthA) || !Finite(lengthB) || lengthA < 1e-9 || lengthB < 1e-9)
                return null;
            double dot = ax / lengthA * (bx / lengthB) + ay / lengthA * (by / lengthB);
            return Math.Acos(Math.Max(-1, Math.Min(1, dot))) * 180 / Math.PI;
        }

        internal static double? Angle(Point a, Point b) => AngleDegrees(a.X, a.Y, b.X, b.Y);
    }
}
