using System;
using System.Collections.Generic;
using System.Linq;
using PitchAnalyzer.Core.Models;
using PitchAnalyzer.Core.Utilities;

namespace PitchAnalyzer.Core.Analysis
{
    internal static class TimingAnalyzer
    {
        internal static double?[] Times(PoseFrame[] frames, VideoMetadata m, List<string> diagnostics)
        {
            var times = new double?[frames.Length];
            double scale = m.CaptureSecondsPerPlaybackSecond;
            if (!GeometryUtils.Finite(scale) || scale <= 0)
            {
                diagnostics.Add("Invalid capture-time correction.");
                return times;
            }

            bool fallback = m.ConstantFrameRateConfirmed && GeometryUtils.Finite(m.Fps) && m.Fps > 0;
            var anchor = frames.FirstOrDefault(f => ValidTimestamp(f.TimestampSeconds));
            double? last = null;
            for (int i = 0; i < frames.Length; i++)
            {
                var frame = frames[i];
                double? time = frame.TimestampSeconds;
                if (!time.HasValue && fallback)
                    time = anchor == null ? frame.FrameNumber / m.Fps :
                        anchor.TimestampSeconds + (frame.FrameNumber - anchor.FrameNumber) / m.Fps;
                time *= scale;
                if (!ValidTimestamp(time) || (last.HasValue && time <= last))
                {
                    diagnostics.Add($"Timing unavailable for frame {frame.FrameNumber}.");
                    continue;
                }
                times[i] = time;
                last = time;
            }
            return times;
        }

        private static bool ValidTimestamp(double? time) =>
            time.HasValue && GeometryUtils.Finite(time.Value) && time.Value >= 0;

        internal static double? Step(Frame[] frames, int i, AnalysisSettings settings)
        {
            if (i <= 0 || frames[i].Number - frames[i - 1].Number != 1) return null;
            double? dt = frames[i].Time - frames[i - 1].Time;
            return dt > 0 && dt <= settings.MaxTrackingGapSeconds ? dt : null;
        }

        internal static MeasurementResult Duration(double? from, double? to, int? frameNumber = null, double? confidence = null) =>
            from.HasValue && to.HasValue && to >= from
                ? new MeasurementResult(to.Value - from.Value, "s", frameNumber, confidence, timestamp: to)
                : new MeasurementResult("s", "Valid event timestamps required.");
    }
}
