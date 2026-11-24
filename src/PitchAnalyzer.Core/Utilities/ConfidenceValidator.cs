using System;
using PitchAnalyzer.Core.Models;

namespace PitchAnalyzer.Core.Utilities
{
    internal static class ConfidenceValidator
    {
        internal static bool Usable(PoseLandmark p, double threshold) =>
            (int)p.Type >= 0 && (int)p.Type <= 32 &&
            GeometryUtils.Finite(p.X) && p.X >= 0 && p.X <= 1 &&
            GeometryUtils.Finite(p.Y) && p.Y >= 0 && p.Y <= 1 &&
            GeometryUtils.Finite(p.Z) &&
            p.Visibility >= threshold && p.Visibility <= 1 &&
            (!p.Presence.HasValue || (p.Presence.Value >= threshold && p.Presence.Value <= 1));

        internal static double Score(PoseLandmark p) => Math.Min(p.Visibility, p.Presence ?? p.Visibility);
    }
}
