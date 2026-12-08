"""Fit a plane mapping, not a 3D camera/ball reconstruction."""
import cv2
import numpy as np


def fit_plane(specification):
    image = np.asarray(specification["imagePoints"], dtype=np.float64)
    meters = np.asarray(specification["planePointsMeters"], dtype=np.float64)
    if image.ndim != 2 or image.shape[1] != 2 or image.shape != meters.shape or len(image) < 4:
        raise ValueError("At least four paired 2D image and physical-plane points are required")
    if not np.isfinite(image).all() or not np.isfinite(meters).all():
        raise ValueError("Calibration points must be finite")
    matrix, _ = cv2.findHomography(image, meters, method=0)
    if matrix is None or not np.isfinite(matrix).all() or abs(np.linalg.det(matrix)) < 1e-12:
        raise ValueError("Degenerate calibration: use non-collinear, well-spread correspondences")
    restored = cv2.perspectiveTransform(meters.reshape(-1, 1, 2), np.linalg.inv(matrix)).reshape(-1, 2)
    error = float(np.max(np.linalg.norm(restored-image, axis=1)))
    return dict(method="PlanarHomography", calibrationId=specification.get("calibrationId", ""),
                measurementProtocolId=specification.get("measurementProtocolId", ""),
                captureClockBasis="confirmed-capture-time", homography=matrix.reshape(-1).tolist(),
                pixelUncertainty=float(specification.get("pixelUncertainty", 1)),
                cameraStaticConfirmed=bool(specification.get("cameraStaticConfirmed", False)),
                lensDistortionCorrected=bool(specification.get("lensDistortionCorrected", False)),
                motionInCalibrationPlaneConfirmed=bool(specification.get("motionInCalibrationPlaneConfirmed", False)),
                fitMaximumReprojectionErrorPixels=error,
                warning="Fit residual is not independent calibration accuracy. Ball motion must lie in this plane; ground-plane calibration cannot map an airborne ball generally.")
