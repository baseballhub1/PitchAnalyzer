using System;
using System.Collections.Generic;
using System.Linq;

namespace PitchAnalyzer.Core.BallTracking
{
    public static class SpeedEstimator
    {
        public static double KilometersPerHour(double metersPerSecond) => metersPerSecond * 3.6;
        public static double MilesPerHour(double metersPerSecond) => metersPerSecond / .44704;

        public static bool TryMap(SpeedCalibration? c, double x, double y, out double mx, out double my)
        {
            mx = my = 0;
            if (c == null) return false;
            if (c.method == "UniformPlaneScale" && BallTrackJson.Finite(c.metersPerPixel) && c.metersPerPixel > 0)
            { mx = x * c.metersPerPixel; my = y * c.metersPerPixel; return BallTrackJson.Finite(mx) && BallTrackJson.Finite(my); }
            if (c.method != "PlanarHomography" || c.homography == null || c.homography.Length != 9 || c.homography.Any(h => !BallTrackJson.Finite(h))) return false;
            var h = c.homography;
            double determinant = h[0]*(h[4]*h[8]-h[5]*h[7]) - h[1]*(h[3]*h[8]-h[5]*h[6]) + h[2]*(h[3]*h[7]-h[4]*h[6]);
            double denominator = h[6]*x+h[7]*y+h[8];
            if (Math.Abs(determinant) < 1e-12 || Math.Abs(denominator) < 1e-8) return false;
            mx = (h[0]*x+h[1]*y+h[2])/denominator; my = (h[3]*x+h[4]*y+h[5])/denominator;
            return BallTrackJson.Finite(mx) && BallTrackJson.Finite(my);
        }

        internal static string? CalibrationFailure(BallTrackDocument d)
        {
            var c = d.calibration;
            if (!d.captureTimingConfirmed) return "Capture timing/slow-motion multiplier is unconfirmed; nominal FPS is insufficient.";
            if (!d.ballIdentityVerified) return "Tracked object's baseball identity has not been verified.";
            if (c == null) return "No physical distance calibration; pixel speed cannot be converted to ball speed.";
            if (string.IsNullOrWhiteSpace(c.calibrationId) || string.IsNullOrWhiteSpace(c.measurementProtocolId) || c.captureClockBasis != "confirmed-capture-time")
                return "Calibration ID, measurement protocol and confirmed capture clock are required.";
            if (c.method == "MeasuredFlightDistance")
                return c.distanceIsReleaseToCatch && c.endpointsManuallyVerified && c.measuredFlightPathLengthConfirmed &&
                    c.startFrame.HasValue && c.endFrame.HasValue && c.startFrame < c.endFrame &&
                    BallTrackJson.Finite(c.knownFlightDistanceMeters) && c.knownFlightDistanceMeters > 0
                        ? null : "Verified release/catch endpoints and actual measured flight path length are required; mound-to-plate distance is not accepted.";
            if (d.cameraMotionDetected) return "Detected camera translation invalidates static planar speed calibration.";
            if (!c.cameraStaticConfirmed || !c.lensDistortionCorrected || !c.motionInCalibrationPlaneConfirmed)
                return "Static camera, lens correction/negligible distortion and ball motion in the calibrated plane must be confirmed.";
            if (c.method == "UniformPlaneScale" && !c.uniformScaleValidConfirmed)
                return "Uniform pixel-to-meter scale must be verified across the entire observed ball path; perspective views need a plane homography.";
            if (!BallTrackJson.Finite(c.pixelUncertainty) || c.pixelUncertainty < 0 || !TryMap(c, 0, 0, out _, out _))
                return "Invalid scale, homography or pixel uncertainty.";
            return null;
        }

        internal static BallFrame[] LongestObservedRun(BallTrackDocument d)
        {
            var best = new List<BallFrame>(); var current = new List<BallFrame>();
            foreach (var f in d.frames)
            {
                if (f.observation != "Detected" || f.confidence < .5)
                { if (current.Count > best.Count) best = new List<BallFrame>(current); current.Clear(); continue; }
                if (current.Count > 0)
                {
                    var before = current[current.Count - 1];
                    double dt = BallReleaseDetector.Time(d, f) - BallReleaseDetector.Time(d, before);
                    if (f.frameNumber != before.frameNumber + 1 || dt <= 0 ||
                        f.timestampSeconds - before.timestampSeconds > .1 ||
                        BallReleaseDetector.Distance(f.x!.Value-before.x!.Value, f.y!.Value-before.y!.Value)/dt > 6000)
                    { if (current.Count > best.Count) best = new List<BallFrame>(current); current.Clear(); }
                }
                current.Add(f);
            }
            if (current.Count > best.Count) best = current;
            return best.ToArray();
        }

        internal static (double? speed, double? error, string? failure) Planar(BallTrackDocument d, BallFrame[] run)
        {
            if (run.Length < 3) return (null, null, "At least three consecutive, directly detected, confident ball samples are required.");
            var c = d.calibration!;
            double distance = 0, error = 0;
            double px = 0, py = 0;
            foreach (var f in run)
            {
                if (!TryMap(c, f.x!.Value, f.y!.Value, out double x, out double y) ||
                    !TryMap(c, f.x.Value+c.pixelUncertainty, f.y.Value, out double ex, out double ey) ||
                    !TryMap(c, f.x.Value, f.y.Value+c.pixelUncertainty, out double fx, out double fy))
                    return (null, null, "Ball position is outside a resolvable calibration mapping.");
                if (f != run[0]) distance += BallReleaseDetector.Distance(x-px, y-py);
                error += 2 * Math.Sqrt(2) * Math.Max(BallReleaseDetector.Distance(ex-x, ey-y), BallReleaseDetector.Distance(fx-x, fy-y));
                px = x; py = y;
            }
            double time = BallReleaseDetector.Time(d, run[run.Length - 1]) - BallReleaseDetector.Time(d, run[0]);
            if (!BallTrackJson.Finite(distance) || !BallTrackJson.Finite(error) || time <= 0 || distance <= 0)
                return (null, null, "No measurable physical displacement over valid timestamps.");
            return (distance/time, error/time, null);
        }
    }
}
