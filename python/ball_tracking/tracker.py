import math
import cv2
import numpy as np


class BallTracker:
    """Variable-dt Kalman association. Predictions never masquerade as detections."""
    def __init__(self, seed=None, maximum_gap_seconds=.075, maximum_speed=6000):
        self.seed = seed
        self.maximum_gap = maximum_gap_seconds
        self.maximum_speed = maximum_speed
        self.filter = None
        self.last_time = None
        self.last_detection = None
        self.observations = 0
        self.lost = False

    def update(self, number, time, candidates, width, height):
        result = dict(frameNumber=number, timestampSeconds=time, observation="Missing", x=None, y=None,
                      confidence=0.0, candidateCount=len(candidates), radiusPixels=None,
                      filteredX=None, filteredY=None, reason="No supported candidate")
        if self.last_time is not None and (time <= self.last_time or time-self.last_time > .25):
            self.lost = True
        prediction = None
        if self.filter is not None and not self.lost:
            dt = time - self.last_time
            self.filter.transitionMatrix = np.array([[1, 0, dt, 0], [0, 1, 0, dt], [0, 0, 1, 0], [0, 0, 0, 1]], np.float32)
            self.filter.processNoiseCov = np.diag([2, 2, 400, 400]).astype(np.float32) * max(dt, .001)
            prediction = self.filter.predict()[:2, 0]
            if time - self.last_detection[2] > self.maximum_gap:
                self.lost = True
                result["reason"] = "Track lost; explicit reseeding required"
        self.last_time = time
        if self.lost:
            result["reason"] = "Track lost; explicit reseeding required"
            return result
        ranked = []
        for candidate in candidates:
            if not 0 <= candidate.x < width or not 0 <= candidate.y < height:
                continue
            distance = 0
            if prediction is not None:
                elapsed = time - self.last_detection[2]
                distance = math.hypot(candidate.x-prediction[0], candidate.y-prediction[1])
                gate = max(18, elapsed * self.maximum_speed if self.observations < 3 else 18 + elapsed * 600)
                actual_step = math.hypot(candidate.x-self.last_detection[0], candidate.y-self.last_detection[1])
                if distance > gate or actual_step > self.maximum_speed * elapsed:
                    continue
                distance /= gate
            elif self.seed is not None:
                distance = math.hypot(candidate.x-self.seed[0], candidate.y-self.seed[1])
                if distance > 35:
                    continue
                distance /= 35
            ranked.append((candidate.confidence - .65 * distance, candidate))
        ranked.sort(key=lambda v: v[0], reverse=True)
        if not ranked:
            return result
        if len(ranked) > 1 and ranked[0][0] - ranked[1][0] < .08:
            result["reason"] = "Ambiguous candidates; no observation selected"
            return result
        candidate = ranked[0][1]
        if self.filter is None:
            self.filter = cv2.KalmanFilter(4, 2)
            self.filter.measurementMatrix = np.array([[1, 0, 0, 0], [0, 1, 0, 0]], np.float32)
            self.filter.measurementNoiseCov = np.eye(2, dtype=np.float32)
            self.filter.errorCovPost = np.diag([1, 1, 1e6, 1e6]).astype(np.float32)
            self.filter.statePost = np.array([[candidate.x], [candidate.y], [0], [0]], np.float32)
            corrected = self.filter.statePost
        else:
            corrected = self.filter.correct(np.array([[candidate.x], [candidate.y]], np.float32))
        self.last_detection = (candidate.x, candidate.y, time)
        self.observations += 1
        result.update(observation="Detected", x=candidate.x, y=candidate.y, confidence=candidate.confidence,
                      radiusPixels=candidate.radius, filteredX=float(corrected[0, 0]), filteredY=float(corrected[1, 0]), reason=None)
        return result


def interpolate_short_gaps(frames, maximum_seconds=.05, maximum_frames=2):
    """Only bracketed short gaps; preserve missing leading/trailing/long/ambiguous runs."""
    left = None
    for i, frame in enumerate(frames):
        if frame["observation"] != "Detected":
            continue
        if left is not None and 1 < i-left <= maximum_frames+1:
            a, b = frames[left], frame
            dt = b["timestampSeconds"] - a["timestampSeconds"]
            if (0 < dt <= maximum_seconds and b["frameNumber"]-a["frameNumber"] == i-left
                    and all(f["reason"] == "No supported candidate" for f in frames[left+1:i])):
                speed = math.hypot(b["x"]-a["x"], b["y"]-a["y"])/dt
                if speed <= 6000:
                    for gap in frames[left+1:i]:
                        t = (gap["timestampSeconds"]-a["timestampSeconds"])/dt
                        gap.update(observation="Interpolated", x=a["x"]+(b["x"]-a["x"])*t,
                                   y=a["y"]+(b["y"]-a["y"])*t, confidence=min(a["confidence"], b["confidence"])*.5,
                                   reason="Short bracketed gap; estimated, not directly detected")
        left = i
