from fractions import Fraction
from pathlib import Path
import hashlib
import json
import math
from collections import deque
import av
import cv2
import numpy as np
from .detectors import MotionCandidates, OnnxCandidates
from .tracker import BallTracker, interpolate_short_gaps


def file_hash(path):
    digest = hashlib.sha256()
    with open(path, "rb") as stream:
        for chunk in iter(lambda: stream.read(1024*1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def encode_images(path, images, width, height, rate=120):
    """images yields (BGR ndarray, presentation seconds); VFR PTS are retained."""
    with av.open(str(path), "w") as output:
        stream = output.add_stream("libx264", rate=rate)
        stream.width = width
        stream.height = height
        stream.pix_fmt = "yuv420p"
        stream.time_base = Fraction(1, 90000)
        stream.codec_context.time_base = Fraction(1, 90000)
        stream.codec_context.max_b_frames = 0
        stream.options = {"crf": "15", "preset": "fast"}
        for image, time in images:
            frame = av.VideoFrame.from_ndarray(image, format="bgr24")
            frame.pts = round(time*90000)
            frame.time_base = Fraction(1, 90000)
            for packet in stream.encode(frame):
                output.mux(packet)
        for packet in stream.encode():
            output.mux(packet)


def analyze(input_path, json_path, annotated_path=None, *, seed=None, model=None, class_id=None,
            capture_scale=1.0, timing_confirmed=False, identity_verified=False, calibration=None, frames_dir=None,
            observe_frame=None, maximum_frames=None):
    if capture_scale <= 0 or not math.isfinite(capture_scale):
        raise ValueError("Capture seconds per playback second must be finite and positive")
    input_path, json_path = Path(input_path), Path(json_path)
    outputs = [json_path] + ([Path(annotated_path)] if annotated_path else [])
    if any(path.resolve() == input_path.resolve() for path in outputs) or len({p.resolve() for p in outputs}) != len(outputs):
        raise ValueError("Input, JSON and annotated video must use distinct paths")
    if model and class_id is None:
        raise ValueError("Supply the model's ball class ID explicitly")
    detector = OnnxCandidates(model, class_id) if model else MotionCandidates()
    tracker = BallTracker(seed)
    rows, origin = [], None
    if frames_dir:
        Path(frames_dir).mkdir(parents=True, exist_ok=True)
    with av.open(str(input_path)) as source:
        if not source.streams.video:
            raise ValueError("Input has no video stream")
        stream = source.streams.video[0]
        width, height = stream.codec_context.width, stream.codec_context.height
        if seed is not None and (len(seed) != 2 or not all(math.isfinite(p) for p in seed) or
                                 not 0 <= seed[0] < width or not 0 <= seed[1] < height):
            raise ValueError("Seed must be a finite point inside the original decoded image")
        rate = stream.average_rate or Fraction(30, 1)  # encoding hint only; never used for measurement timestamps
        tracker.maximum_gap = .09
        for number, frame in enumerate(source.decode(stream)):
            if maximum_frames is not None and number >= maximum_frames:
                raise ValueError("Video exceeds the frame limit. Trim to a single pitch.")
            if frame.pts is None or frame.time_base is None:
                raise ValueError(f"Frame {number}: original presentation timestamp is missing; no FPS fallback")
            original_time = float(frame.pts * frame.time_base)
            if origin is None:
                origin = original_time
            time = original_time-origin
            if rows and time <= rows[-1]["timestampSeconds"]:
                raise ValueError("Duplicate or reversed presentation timestamps")
            image = frame.to_ndarray(format="bgr24")
            if image.shape[:2] != (height, width):
                raise ValueError("Variable decoded frame dimensions are unsupported")
            candidates = detector.detect(image)
            if number == 0 and seed is None and isinstance(detector, MotionCandidates):
                candidates = []
            shift = detector.shift if isinstance(detector, MotionCandidates) else None
            row = tracker.update(number, time, candidates, width, height, shift)
            offset = detector.camera.offset if isinstance(detector, MotionCandidates) else (0, 0)
            row.update(cameraOffsetX=float(offset[0]), cameraOffsetY=float(offset[1]), cameraMotionSupported=shift is not None)
            row.update(sourcePts=frame.pts, timeBaseNumerator=frame.time_base.numerator, timeBaseDenominator=frame.time_base.denominator)
            rows.append(row)
            if observe_frame:
                observe_frame(image, number, original_time, time)
            if frames_dir and not cv2.imwrite(str(Path(frames_dir)/f"frame-{number:06d}.png"), image):
                raise OSError("Could not write extracted frame")
    if not rows:
        raise ValueError("Input contains no decoded frames")
    interpolate_short_gaps(rows, maximum_seconds=.09, bounds=(width, height))
    detected = sum(f["observation"] == "Detected" for f in rows)
    supported = sum(f["observation"] != "Missing" for f in rows)
    steps = np.diff([f["timestampSeconds"] for f in rows])
    median_step = float(np.median(steps)) if len(steps) else None
    translation = any(math.hypot(f["cameraOffsetX"], f["cameraOffsetY"]) >= 2 for f in rows)
    document = dict(schemaVersion=1, sourceVideoId=file_hash(input_path), sourcePath=str(input_path.resolve()),
                    width=width, height=height, fps=float(rate), timestampOriginSeconds=origin,
                    captureSecondsPerPlaybackSecond=capture_scale, captureTimingConfirmed=timing_confirmed,
                    ballIdentityVerified=identity_verified, coordinateSpace="original-decoded-pixels",
                    provenance="video", detectorMode=detector.mode, modelSha256=detector.model_sha256,
                    realBaseballValidated=False, calibration=calibration, frames=rows,
                    timingSource="presentation-timestamps", medianFrameIntervalSeconds=median_step,
                    irregularTiming=bool(median_step and np.any(abs(steps-median_step) > max(.0005, median_step*.05))),
                    cameraMotionDetected=translation,
                    cameraMotionCoverage=sum(f["cameraMotionSupported"] for f in rows)/max(1, len(rows)-1),
                    detectionRate=detected/len(rows), trackingSuccessRate=supported/len(rows),
                    missingFrames=len(rows)-detected,
                    warnings=["Candidate identity and real baseball accuracy are unvalidated.",
                              "Interpolated coordinates are estimates; they are excluded from C# speed and release detection.",
                              "Annotated MP4 preserves relative presentation timing but omits audio."])
    for output in outputs:
        output.parent.mkdir(parents=True, exist_ok=True)
    if annotated_path:
        def annotated():
            with av.open(str(input_path)) as source:
                trail = deque(maxlen=48)
                for frame, row in zip(source.decode(video=0), rows):
                    image = frame.to_ndarray(format="bgr24")
                    if row["x"] is not None:
                        point = (round(row["x"]), round(row["y"]))
                        color = (0, 240, 0) if row["observation"] == "Detected" else (0, 160, 255)
                        cv2.circle(image, point, 8, color, 1)
                        trail.append((point, color))
                    else:
                        trail.append(None)
                    for before, current in zip(trail, list(trail)[1:]):
                        if before is not None and current is not None:
                            cv2.line(image, before[0], current[0], current[1], 1)
                    cv2.putText(image, f'{row["frameNumber"]} {row["timestampSeconds"]:.4f}s {row["observation"]}',
                                (8, 20), cv2.FONT_HERSHEY_SIMPLEX, .45, (180, 220, 255), 1)
                    yield image, row["timestampSeconds"]
        encode_images(annotated_path, annotated(), width, height, rate)
    json_path.write_text(json.dumps(document, indent=2, allow_nan=False), encoding="utf-8")
    return document
