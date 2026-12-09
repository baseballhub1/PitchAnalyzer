using System;
using System.Linq;
using PitchAnalyzer.Core.Models;

namespace PitchAnalyzer.Core.Comparison
{
    public sealed class VideoComparisonAnalyzer
    {
        private static readonly Metric[] Metrics =
        {
            Metric.TimeToEstimatedRelease, Metric.TotalTime, Metric.TimeToPeakLegLift,
            Metric.MaxAnkleHeight, Metric.MaxKneeHeight, Metric.EstimatedReleaseHeight,
            Metric.RelativeStride, Metric.EstimatedReleaseElbowAngle, Metric.EstimatedReleaseTorsoTilt
        };

        public ComparisonResult Compare(PitchAnalysis a, PitchAnalysis b, bool useFilteredData = false, bool includeAllMetrics = false)
        {
            if (a == null) throw new ArgumentNullException(nameof(a));
            if (b == null) throw new ArgumentNullException(nameof(b));
            var valuesA = (useFilteredData ? a.Filtered : a.Raw).Values;
            var valuesB = (useFilteredData ? b.Filtered : b.Raw).Values;
            var selected = a.Source == PoseDataSource.MediaPipe && b.Source == PoseDataSource.MediaPipe
                ? Metrics.Concat(new[] { Metric.EstimatedReleaseArmAngle }) : Metrics;
            if (includeAllMetrics) selected = Enum.GetValues(typeof(Metric)).Cast<Metric>();
            var rows = selected.Select(metric => new ComparisonRow(metric, valuesA[metric], valuesB[metric])).ToArray();
            string? warning = string.IsNullOrWhiteSpace(a.CameraSetupId) || string.IsNullOrWhiteSpace(b.CameraSetupId) ||
                !string.Equals(a.CameraSetupId, b.CameraSetupId, StringComparison.Ordinal)
                ? "Camera setup differs or is unknown. Perspective and viewing angle may lower comparison confidence." : null;
            return new ComparisonResult(a, b, Array.AsReadOnly(rows), warning, useFilteredData);
        }
    }
}
