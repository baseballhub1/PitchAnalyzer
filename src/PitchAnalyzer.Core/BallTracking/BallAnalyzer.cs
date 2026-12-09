using System;
using System.Collections.Generic;
using System.Linq;
using PitchAnalyzer.Core.Models;

namespace PitchAnalyzer.Core.BallTracking
{
    public sealed class BallAnalyzer
    {
        public BallAnalysis Analyze(BallTrackDocument track, PoseVideo? pose = null, PitchAnalysis? posture = null, BallReleaseOptions? options = null)
        {
            BallTrackJson.Validate(track);
            options ??= new BallReleaseOptions();
            var result = new BallAnalysis();
            var values = new Dictionary<BallMetric, MeasurementResult>();
            foreach (BallMetric m in Enum.GetValues(typeof(BallMetric))) values[m] = Missing(Unit(m), "Measurement conditions unavailable.");
            result.Values = new System.Collections.ObjectModel.ReadOnlyDictionary<BallMetric, MeasurementResult>(values);
            result.Release = BallReleaseDetector.Find(track, pose, posture, options);
            var release = result.Release;
            int total = track.frames.Count == 0 ? 0 : track.frames[track.frames.Count - 1].frameNumber - track.frames[0].frameNumber + 1;
            int detected = track.frames.Count(f => f.observation == "Detected"), supported = track.frames.Count(f => f.observation != "Missing");
            values[BallMetric.DetectionRate] = total == 0 ? Missing("%", "No frames.") : Value(detected*100.0/total, "%", "direct-detection-rate");
            values[BallMetric.TrackingSuccessRate] = total == 0 ? Missing("%", "No frames.") : Value(supported*100.0/total, "%", "detected-plus-short-interpolation-rate");
            values[BallMetric.MissingDetectionFrames] = Value(total-detected, "frame", "undetected-including-interpolated");
            var run = SpeedEstimator.LongestObservedRun(track);
            if (run.Length >= 2)
            {
                double pixels = 0;
                for (int i = 1; i < run.Length; i++) pixels += BallReleaseDetector.Distance(run[i].x!.Value-run[i-1].x!.Value, run[i].y!.Value-run[i-1].y!.Value);
                double dt = run[run.Length-1].timestampSeconds-run[0].timestampSeconds;
                values[BallMetric.ProjectedPixelSpeed] = Value(pixels/dt, "px/playback-s", "unscaled-image-plane");
            }
            string? calibrationFailure = SpeedEstimator.CalibrationFailure(track);
            string? failure = calibrationFailure;
            var c = track.calibration;
            var diagnostics = new List<string> { "Real baseball detection accuracy has not been validated. Evidence scores are not accuracy probabilities.",
                "Detected positions, Kalman filtered states and interpolated gaps are distinct; speed uses direct detections only." };
            double? average = null, uncertainty = null;
            if (failure == null && c != null)
            {
                result.ComparisonBasis = c.method + "|" + c.measurementProtocolId + "|" + c.captureClockBasis;
                if (c.method == "MeasuredFlightDistance")
                {
                    var first = track.frames.FirstOrDefault(f => f.frameNumber == c.startFrame && f.observation == "Detected");
                    var last = track.frames.FirstOrDefault(f => f.frameNumber == c.endFrame && f.observation == "Detected");
                    if (first == null || last == null) failure = "Verified release/catch frames need directly detected positions.";
                    else
                    {
                        average = c.knownFlightDistanceMeters / (BallReleaseDetector.Time(track, last)-BallReleaseDetector.Time(track, first));
                        result.SpeedStartFrame = first.frameNumber; result.SpeedEndFrame = last.frameNumber;
                        diagnostics.Add("Average uses operator-verified actual flight path length/time; distance and endpoint uncertainty are not calibrated.");
                    }
                }
                else
                {
                    if (c.startFrame.HasValue || c.endFrame.HasValue)
                    {
                        if (!c.startFrame.HasValue || !c.endFrame.HasValue || c.startFrame >= c.endFrame)
                            failure = "Both ordered speed-window endpoints are required.";
                        else
                        {
                            run = track.frames.Where(f => f.frameNumber >= c.startFrame && f.frameNumber <= c.endFrame).ToArray();
                            if (run.Length == 0 || run[0].frameNumber != c.startFrame || run[run.Length-1].frameNumber != c.endFrame ||
                                SpeedEstimator.LongestObservedRun(new BallTrackDocument { frames = run.ToList(), captureSecondsPerPlaybackSecond = track.captureSecondsPerPlaybackSecond }).Length != run.Length)
                                failure = "Explicit speed window contains missing, interpolated, uncertain or discontinuous observations.";
                        }
                    }
                    if (failure == null)
                    {
                        var estimate = SpeedEstimator.Planar(track, run);
                        average = estimate.speed; uncertainty = estimate.error; failure = estimate.failure;
                        if (run.Length > 0) { result.SpeedStartFrame = run[0].frameNumber; result.SpeedEndFrame = run[run.Length-1].frameNumber; }
                    }
                    diagnostics.Add("Calibrated planar speed estimate, conditional on the declared camera/plane calibration; not a recovered 3D or radar speed.");
                }
            }
            if (average.HasValue && (!BallTrackJson.Finite(average.Value) || average <= 0)) { average = null; failure = "Invalid physical speed."; }
            if (average.HasValue && uncertainty.HasValue && uncertainty.Value / average.Value >= .5)
            { average = null; failure = "Pixel uncertainty is at least half of the measured displacement; physical speed is unresolved."; }
            result.SpeedUncertaintyMps = uncertainty;
            double observedConfidence = run.Length == 0 ? 0 : run.Min(f => f.confidence);
            double score = average.HasValue ? Math.Min(observedConfidence, uncertainty.HasValue ? Math.Max(0, 1-uncertainty.Value/average.Value) : .5) : 0;
            string basis = result.ComparisonBasis ?? "unavailable-calibration";
            if (c != null && c.method != "MeasuredFlightDistance" && !c.startFrame.HasValue && run.Length > 0)
                basis += "|auto-observed-capture-window:" + BallReleaseDetector.Time(track, run[0]).ToString("F6", System.Globalization.CultureInfo.InvariantCulture) +
                    ":" + BallReleaseDetector.Time(track, run[run.Length-1]).ToString("F6", System.Globalization.CultureInfo.InvariantCulture);
            SetSpeed(BallMetric.AverageSpeedMps, BallMetric.AverageSpeedKmh, BallMetric.AverageSpeedMph, average, failure, basis, score,
                c?.method == "MeasuredFlightDistance" ? "Observed flight interval average; physical distance uncertainty is unquantified." : "Conditional calibrated-plane flight interval average. Not instantaneous initial or recovered 3D speed.");
            values[BallMetric.SpeedEvidenceScore] = average.HasValue ? Value(score, "score", basis) : Missing("score", failure ?? "Speed unavailable.");
            bool ballRelease = release.status == "BallTrackBasedEstimate" || release.status == "Manual";
            string releaseBasis = "relative-video-start|" + (track.captureTimingConfirmed ? "capture" : "playback") + "|" + c?.measurementProtocolId;
            values[BallMetric.BallReleaseFrame] = ballRelease && release.frame.HasValue ?
                new MeasurementResult(release.frame.Value, "frame", release.frame, release.confidence, release.timestampSeconds, "video-specific-frame", release.status == "Manual") : Missing("frame", release.reason ?? "No ball release.");
            values[BallMetric.BallReleaseTime] = ballRelease && release.timestampSeconds.HasValue ?
                new MeasurementResult(release.timestampSeconds.Value, "s", release.frame, release.confidence, release.timestampSeconds, releaseBasis, release.status == "Manual") : Missing("s", release.reason ?? "No ball release.");
            var releasePoint = track.frames.FirstOrDefault(f => f.frameNumber == release.frame && f.observation == "Detected");
            if (ballRelease && calibrationFailure == null && releasePoint != null && SpeedEstimator.TryMap(c, releasePoint.x!.Value, releasePoint.y!.Value, out double rx, out double ry))
            {
                values[BallMetric.CalibratedReleaseX] = Value(rx, "m", "calibrated-plane-origin|"+c!.calibrationId);
                values[BallMetric.CalibratedReleaseY] = Value(ry, "m", "calibrated-plane-origin|"+c!.calibrationId);
            }
            if (ballRelease && options.alignmentConfirmed && posture != null && posture.Raw.Events.TryGetValue(PitchingPhase.EstimatedRelease, out var pe) && pe.TimestampSeconds.HasValue && release.timestampSeconds.HasValue && pose != null &&
                pose.Metadata.Width == track.width && pose.Metadata.Height == track.height &&
                Math.Abs(pose.Metadata.CaptureSecondsPerPlaybackSecond-track.captureSecondsPerPlaybackSecond) < 1e-9)
            {
                double normalizedPoseTime = pe.TimestampSeconds.Value - (track.timestampOriginSeconds + options.poseTimeOffsetSeconds)*track.captureSecondsPerPlaybackSecond;
                values[BallMetric.BallMinusPoseReleaseSeconds] = Value(release.timestampSeconds.Value-normalizedPoseTime, "s", releaseBasis);
            }
            double? initial = null, initialDuration = null;
            double initialEvidence = 0;
            string initialFailure = calibrationFailure ?? "Initial speed requires a ball-based or manually verified release and at least three early observed intervals within 0.08 capture seconds.";
            if (calibrationFailure == null && ballRelease && c != null && c.method != "MeasuredFlightDistance")
            {
                var early = track.frames.Where(f => f.frameNumber >= release.frame).Take(4).ToArray();
                if (early.Length == 4 && early[0].frameNumber == release.frame && early.All(f => f.observation == "Detected" && f.confidence >= .5) &&
                    early[3].frameNumber-early[0].frameNumber == 3 && BallReleaseDetector.Time(track, early[3])-BallReleaseDetector.Time(track, early[0]) <= .080001)
                {
                    initialDuration = BallReleaseDetector.Time(track, early[3])-BallReleaseDetector.Time(track, early[0]);
                    var estimate = SpeedEstimator.Planar(track, early);
                    if (estimate.speed > 0 && estimate.error / estimate.speed <= .25)
                    {
                        initial = estimate.speed;
                        initialEvidence = Math.Min(.7, Math.Min(early.Min(f => f.confidence), 1-estimate.error!.Value/estimate.speed.Value));
                    }
                    else initialFailure = "Early-window displacement error is excessive or calibration mapping is invalid.";
                }
            }
            SetSpeed(BallMetric.InitialSpeedMps, BallMetric.InitialSpeedKmh, BallMetric.InitialSpeedMph, initial, initialFailure,
                (result.ComparisonBasis ?? "unavailable-calibration")+"|first-three-intervals-at-release|duration:" +
                    (initialDuration?.ToString("F6", System.Globalization.CultureInfo.InvariantCulture) ?? "unknown"),
                initialEvidence, "Conditional first-three-interval average near release, not an exact instantaneous initial speed.");
            if (failure != null) diagnostics.Add(failure);
            diagnostics.Add("Release: " + release.status + "; " + release.reason);
            result.Diagnostics = diagnostics.AsReadOnly();
            return result;

            void SetSpeed(BallMetric mps, BallMetric kmh, BallMetric mph, double? speed, string? why, string speedBasis, double evidence, string limitation)
            {
                foreach (var item in new[] { (mps, speed), (kmh, speed.HasValue ? SpeedEstimator.KilometersPerHour(speed.Value) : (double?)null),
                    (mph, speed.HasValue ? SpeedEstimator.MilesPerHour(speed.Value) : (double?)null) })
                {
                    var value = item.Item2.HasValue ? Value(item.Item2.Value, Unit(item.Item1), speedBasis) : Missing(Unit(item.Item1), why ?? "Speed unavailable.");
                    value.Limitation = limitation;
                    value.Quality = new MeasurementQuality(!value.Success ? MeasurementStatus.Unavailable : evidence < .75 ? MeasurementStatus.LowConfidence : MeasurementStatus.Measured,
                        evidence, total == 0 ? 0 : (double)detected/total, observedConfidence, run.Length >= 3 ? 1 : 0,
                        release.confidence ?? 0, new[] { limitation, "Evidence is not accuracy probability; uncertainty excludes calibration/model error." });
                    values[item.Item1] = value;
                }
            }
        }

        private static MeasurementResult Value(double value, string unit, string basis) => new MeasurementResult(value, unit, basis: basis);
        private static MeasurementResult Missing(string unit, string reason) => new MeasurementResult(unit, reason);
        private static string Unit(BallMetric metric) => metric == BallMetric.DetectionRate || metric == BallMetric.TrackingSuccessRate ? "%" :
            metric == BallMetric.BallReleaseFrame || metric == BallMetric.MissingDetectionFrames ? "frame" :
            metric == BallMetric.BallReleaseTime || metric == BallMetric.BallMinusPoseReleaseSeconds ? "s" :
            metric == BallMetric.CalibratedReleaseX || metric == BallMetric.CalibratedReleaseY ? "m" :
            metric == BallMetric.SpeedEvidenceScore ? "score" : metric == BallMetric.ProjectedPixelSpeed ? "px/playback-s" :
            metric.ToString().EndsWith("Kmh", StringComparison.Ordinal) ? "km/h" : metric.ToString().EndsWith("Mph", StringComparison.Ordinal) ? "mph" : "m/s";
    }
}
