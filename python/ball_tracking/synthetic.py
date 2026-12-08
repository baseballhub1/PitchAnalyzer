"""Deterministic artificial videos, not real baseball validation."""
from pathlib import Path
import json
import math
import cv2
import numpy as np
from .video import encode_images, analyze

NAMES = ("constant", "decelerating", "curved", "no-ball", "missing", "distractor", "60fps", "vfr", "slow-motion", "no-calibration", "out-of-frame", "blur")


def plane_calibration():
    return dict(method="UniformPlaneScale", calibrationId="synthetic-plane", measurementProtocolId="observed-flight-average",
                metersPerPixel=1/15, pixelUncertainty=.15, cameraStaticConfirmed=True,
                uniformScaleValidConfirmed=True,
                lensDistortionCorrected=True, motionInCalibrationPlaneConfirmed=True,
                captureClockBasis="confirmed-capture-time")


def generate(folder, scenario):
    if scenario not in NAMES:
        raise ValueError(scenario)
    folder = Path(folder)
    folder.mkdir(parents=True, exist_ok=True)
    times = [0.0]
    for i in range(1, 61):
        times.append(times[-1] + (1/60 if scenario == "60fps" else (1/60 if i % 2 else 1/120) if scenario == "vfr" else 1/120))
    scale = .25 if scenario == "slow-motion" else 1.0
    truth = []
    def images():
        for i, capture_time in enumerate(times):
            image = np.full((240, 640, 3), 24, np.uint8)
            x = 30 + 600*capture_time - (180*capture_time*capture_time if scenario == "decelerating" else 0)
            y = 110 + (40*math.sin(capture_time*4) if scenario == "curved" else 0)
            if scenario == "out-of-frame":
                x = 300 + 900*capture_time
            present = scenario != "no-ball" and not (scenario == "missing" and i in (15, 16)) and x < 635
            if present:
                cv2.circle(image, (round(x), round(y)), 4, (255, 255, 255), -1)
            if scenario == "distractor":
                cv2.circle(image, (200, 180), 7, (255, 255, 255), -1)
                cv2.circle(image, (500-round(180*capture_time), 35), 5, (255, 255, 255), -1)
            if scenario == "blur":
                image = cv2.filter2D(image, -1, np.ones((1, 7), np.float32)/7)
            truth.append(dict(frameNumber=i, timestampSeconds=capture_time/scale, x=x if present else None,
                              y=y if present else None, expectedInstantSpeedMps=(600-360*capture_time)/15 if scenario == "decelerating" else
                              60 if scenario == "out-of-frame" else math.hypot(600,160*math.cos(capture_time*4))/15 if scenario == "curved" else 40))
            yield image, capture_time/scale
    path = folder/(scenario+".mp4")
    encode_images(path, images(), 640, 240, 120)
    calibration = None if scenario == "no-calibration" else plane_calibration()
    doc = analyze(path, folder/(scenario+".json"), folder/(scenario+"-tracked.mp4"), seed=(300, 110) if scenario == "out-of-frame" else (30, 110),
                  capture_scale=scale, timing_confirmed=True, identity_verified=True, calibration=calibration)
    doc["provenance"] = "synthetic-video"
    # Identity/plane/timing are known by construction, not by successful real-world model validation.
    (folder/(scenario+".json")).write_text(json.dumps(doc, indent=2, allow_nan=False), encoding="utf-8")
    (folder/(scenario+"-truth.json")).write_text(json.dumps(truth, indent=2), encoding="utf-8")
    return doc, truth
