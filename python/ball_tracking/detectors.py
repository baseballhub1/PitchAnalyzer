"""Candidate generators. Neither adapter guarantees that a candidate is a baseball."""
from dataclasses import dataclass
from pathlib import Path
import cv2
import numpy as np


@dataclass
class Candidate:
    x: float
    y: float
    confidence: float
    radius: float
    method: str


class CameraTranslation:
    """Estimate dominant translation from distributed background features."""

    def __init__(self):
        self.previous = None
        self.offset = np.zeros(2)

    def update(self, gray):
        previous, self.previous = self.previous, gray
        if previous is None:
            return None, None
        points = cv2.goodFeaturesToTrack(previous, 120, .015, 7)
        if points is None or len(points) < 12:
            return previous, None
        moved, status, _ = cv2.calcOpticalFlowPyrLK(previous, gray, points, None)
        if moved is None or status is None:
            return previous, None
        good = status.ravel() == 1
        vectors = (moved - points)[good, 0]
        if len(vectors) < 12:
            return previous, None
        shift = np.median(vectors, axis=0)
        inliers = np.linalg.norm(vectors - shift, axis=1) < 1.25
        locations = points[good, 0][inliers]
        h, w = gray.shape
        if (inliers.mean() < .7 or np.ptp(locations[:, 0]) < w*.4
                or np.ptp(locations[:, 1]) < h*.4):
            return previous, None
        if np.linalg.norm(shift) < .35:
            shift[:] = 0
        self.offset += shift
        transform = np.float32([[1, 0, shift[0]], [0, 1, shift[1]]])
        return cv2.warpAffine(previous, transform, (w, h), borderMode=cv2.BORDER_REPLICATE), shift


class MotionCandidates:
    mode = "experimental-motion-brightness"
    model_sha256 = None

    def __init__(self, minimum_area=4, maximum_area=900):
        self.camera = CameraTranslation()
        self.bright_age = None
        self.minimum_area = minimum_area
        self.maximum_area = maximum_area

    def detect(self, image):
        gray = cv2.cvtColor(image, cv2.COLOR_BGR2GRAY)
        hsv = cv2.cvtColor(image, cv2.COLOR_BGR2HSV)
        bright = cv2.inRange(hsv, (0, 0, 155), (179, 110, 255))
        previous, self.shift = self.camera.update(gray)
        difference = None if previous is None else cv2.absdiff(gray, previous)
        current_bright = bright != 0
        if self.bright_age is None or self.shift is None:
            self.bright_age = current_bright.astype(np.uint8)
        else:
            dx, dy = self.shift
            transform = np.float32([[1, 0, dx], [0, 1, dy]])
            age = cv2.warpAffine(self.bright_age, transform, gray.shape[::-1], flags=cv2.INTER_NEAREST)
            self.bright_age = np.where(current_bright, np.minimum(age, 10)+1, 0).astype(np.uint8)
            bright[self.bright_age >= 4] = 0
        candidates = []
        for contour in cv2.findContours(bright, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)[0]:
            area = cv2.contourArea(contour)
            x, y, width, height = cv2.boundingRect(contour)
            if not self.minimum_area <= area <= self.maximum_area or not .09 <= width / height <= 11:
                continue
            # Keep the full current bright blob, not only its leading difference edge.
            moving = 1.0 if difference is None else float(np.mean(difference[y:y+height, x:x+width] > 15))
            if moving < .035:
                continue
            moments = cv2.moments(contour)
            if not moments["m00"]:
                continue
            fill = area / (width * height)
            candidates.append(Candidate(moments["m10"] / moments["m00"], moments["m01"] / moments["m00"],
                                        min(.8, .45 + .2 * fill + .15 * moving), min(width, height) / 2, self.mode))
        return candidates


class OnnxCandidates:
    """Explicit postprocessed Nx6 [x1,y1,x2,y2,score,class] pixel output contract.

    Input: RGB /255 resized to input_size square, NCHW. Raw YOLO heads are NOT accepted.
    Export/postprocessing/class mapping must match the supplied model. No model is bundled.
    """
    mode = "onnx-object-candidates-unvalidated"

    def __init__(self, path, class_id, input_size=640):
        import hashlib
        if not Path(path).is_file():
            raise FileNotFoundError(f"ONNX model missing: {path}")
        self.model_sha256 = hashlib.sha256(Path(path).read_bytes()).hexdigest()
        self.net = cv2.dnn.readNetFromONNX(str(path))
        self.class_id = class_id
        self.size = input_size

    def detect(self, image):
        self.net.setInput(cv2.dnn.blobFromImage(image, 1/255, (self.size, self.size), swapRB=True))
        rows = np.asarray(self.net.forward())
        if rows.ndim == 3 and rows.shape[0] == 1:
            rows = rows[0]
        if rows.ndim != 2 or rows.shape[1] != 6:
            raise ValueError("Unsupported ONNX output: expected postprocessed Nx6 xyxy/score/class, not raw detector heads")
        height, width = image.shape[:2]
        result = []
        for x1, y1, x2, y2, score, class_id in rows:
            if not np.isfinite([x1, y1, x2, y2, score, class_id]).all():
                continue
            if int(class_id) != self.class_id or not .25 <= score <= 1 or not (0 <= x1 < x2 <= self.size and 0 <= y1 < y2 <= self.size):
                continue
            result.append(Candidate(float((x1+x2)/2/self.size*width), float((y1+y2)/2/self.size*height),
                                    float(score), float(max((x2-x1)*width, (y2-y1)*height)/self.size/2), self.mode))
        return result
