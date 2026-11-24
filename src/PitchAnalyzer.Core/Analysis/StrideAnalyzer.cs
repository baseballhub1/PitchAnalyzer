using System;
using PitchAnalyzer.Core.Models;
using PitchAnalyzer.Core.Utilities;

namespace PitchAnalyzer.Core.Analysis
{
    internal static class StrideAnalyzer
    {
        internal static (MeasurementResult projected, MeasurementResult relative) Measure(
            Frame? frame, PitchJoints joints, StandingReference? reference)
        {
            if (frame == null || !frame.Points.TryGetValue(joints.FrontAnkle, out var a) ||
                !frame.Points.TryGetValue(joints.RearAnkle, out var b))
                return (new MeasurementResult("image heights", "Plant or ankle landmarks unavailable."),
                    new MeasurementResult("%", "Plant or ankle landmarks unavailable."));
            Point displacement = a - b;
            return (new MeasurementResult(displacement.Length, "image heights", frame.Number, displacement.Confidence),
                reference == null ? new MeasurementResult("%", "Standing reference unavailable.") :
                new MeasurementResult(Math.Abs(displacement.X) / reference.Height * 100, "%", frame.Number,
                    Math.Min(reference.Confidence, displacement.Confidence), frame.Time, reference.Basis,
                    frame.Manual.Contains(joints.FrontAnkle) || frame.Manual.Contains(joints.RearAnkle)));
        }
    }
}
