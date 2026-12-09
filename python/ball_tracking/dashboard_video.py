"""Optional local MediaPipe Tasks adapter for the dashboard's video upload."""
import json
import math
import sys
from pathlib import Path

import cv2
from .video import analyze


def extract(video, model, output):
    if not Path(model).is_file():
        raise ValueError("Configure an existing MediaPipe Pose Landmarker .task model.")
    import mediapipe as mp
    from mediapipe.tasks.python import BaseOptions, vision

    options = vision.PoseLandmarkerOptions(
        base_options=BaseOptions(model_asset_path=model),
        running_mode=vision.RunningMode.VIDEO, num_poses=1)
    frames = []
    previous_ms = -1

    with vision.PoseLandmarker.create_from_options(options) as landmarker:
        def observe(image, number, original_time, relative_time):
            nonlocal previous_ms
            timestamp_ms = round(relative_time * 1000)
            if timestamp_ms <= previous_ms:
                raise ValueError("Frame timestamps are too close for MediaPipe's millisecond clock.")
            previous_ms = timestamp_ms
            rgb = mp.Image(image_format=mp.ImageFormat.SRGB, data=cv2.cvtColor(image, cv2.COLOR_BGR2RGB))
            result = landmarker.detect_for_video(rgb, timestamp_ms)
            landmarks = result.pose_landmarks[0] if result.pose_landmarks else []
            frames.append(dict(frameNumber=number, timestampSeconds=original_time, imageLandmarks=[
                dict(type=i, x=p.x, y=p.y, z=p.z, visibility=p.visibility, presence=p.presence)
                for i, p in enumerate(landmarks) if all(math.isfinite(v) for v in (p.x, p.y, p.z, p.visibility))
            ]))

        folder = Path(output)
        track = analyze(video, folder/"ball.json", observe_frame=observe, maximum_frames=2400)
        for pose, ball in zip(frames, track["frames"]):
            pose.update(cameraOffsetX=ball["cameraOffsetX"], cameraOffsetY=ball["cameraOffsetY"])
        metadata = dict(width=track["width"], height=track["height"], fps=track["fps"],
                        cameraMotionOrTilt=track["cameraMotionDetected"])
        (folder/"pose.json").write_text(json.dumps(dict(source=2, metadata=metadata, frames=frames),
                                                  allow_nan=False), encoding="utf-8")


if __name__ == "__main__":
    extract(*sys.argv[1:])
