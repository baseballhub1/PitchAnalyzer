using System;
using System.Collections.Generic;
using System.Linq;

namespace PitchAnalyzer.Core.BallTracking
{
    public static class BallComparisonAnalyzer
    {
        public static IReadOnlyList<BallComparisonRow> Compare(BallAnalysis a, BallAnalysis b) =>
            Enum.GetValues(typeof(BallMetric)).Cast<BallMetric>().Select(m =>
            {
                bool sameDefinition = m == BallMetric.DetectionRate || m == BallMetric.TrackingSuccessRate || m == BallMetric.MissingDetectionFrames;
                bool calibrated = a.ComparisonBasis != null && a.ComparisonBasis == b.ComparisonBasis;
                bool compatible = sameDefinition || calibrated && m != BallMetric.BallReleaseFrame && m != BallMetric.ProjectedPixelSpeed;
                if (m == BallMetric.BallReleaseTime || m == BallMetric.BallMinusPoseReleaseSeconds)
                    compatible &= a.Release.status == b.Release.status;
                return new BallComparisonRow(m, a.Values[m], b.Values[m], compatible,
                    "Different or missing calibration/protocol/clock/release evidence, or video-specific frame/pixel units. Difference omitted.");
            }).ToArray();
    }
}
