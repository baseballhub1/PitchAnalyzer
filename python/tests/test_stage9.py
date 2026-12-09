import cv2
import numpy as np
import pytest

from ball_tracking.detectors import Candidate, MotionCandidates
from ball_tracking.tracker import BallTracker
from ball_tracking.video import analyze, encode_images


@pytest.mark.parametrize("fps", [24, 60, 120])
def test_low_resolution_blur_occlusion_and_vfr(tmp_path, fps):
    width, height = 192, 108
    times = [(i + (.2 if i >= 8 else 0))/fps for i in range(18)]
    truth = [30 + 170*t for t in times]

    def images():
        for i, (x, time) in enumerate(zip(truth, times)):
            image = np.full((height, width, 3), 45, np.uint8)
            cv2.circle(image, (165, 18), 4, (255,)*3, -1)
            if i != 6:
                cv2.line(image, (round(x)-7, 65), (round(x)+7, 65), (235,)*3, 3)
            yield image, time

    path = tmp_path/"clip.mp4"
    encode_images(path, images(), width, height, fps)
    result = analyze(path, tmp_path/"track.json", seed=(30,65))
    assert result["width"] == width and result["height"] == height
    assert result["irregularTiming"]
    assert result["frames"][6]["observation"] == "Interpolated"
    assert result["detectionRate"] >= .9
    assert max(abs(p["x"]-x) for p,x in zip(result["frames"],truth)) < 1.5


def shake_scene():
    width, height = 320, 180
    rng = np.random.default_rng(19)
    background = rng.integers(15, 135, (height,width), np.uint8)
    background = cv2.cvtColor(cv2.GaussianBlur(background,(3,3),0), cv2.COLOR_GRAY2BGR)
    for x,y in [(46,82),(69,94),(123,86),(160,100),(209,76),(250,103)]:
        cv2.circle(background,(x,y),4,(245,)*3,-1)
    for i in range(30):
        dx, dy = (0,0) if i == 0 else (int(8*np.sin(i*1.8)),int(5*np.cos(i*1.8)))
        image = background.copy()
        x = 36 + 4*i
        if i not in (10,11):
            cv2.circle(image,(x,90),3,(255,)*3,-1)
        matrix = np.float32([[1,0,dx],[0,1,dy]])
        yield cv2.warpAffine(image,matrix,(width,height),borderMode=cv2.BORDER_REFLECT),i/60,(x+dx,90+dy)


def test_background_translation_and_false_detections(tmp_path):
    samples = list(shake_scene())
    path = tmp_path/"shake.mp4"
    encode_images(path, ((image,t) for image,t,_ in samples), 320, 180, 60)
    result = analyze(path, tmp_path/"out.json", seed=(36,90))
    assert result["cameraMotionDetected"] and result["cameraMotionCoverage"] > .9
    assert sum(f["observation"] == "Detected" for f in result["frames"]) >= 25
    for row, (_, _, truth) in zip(result["frames"], samples):
        if row["observation"] != "Missing":
            assert np.hypot(row["x"]-truth[0],row["y"]-truth[1]) < 2


def test_inconsistent_acceleration_rejected_after_timestamp_gap():
    tracker = BallTracker(seed=(15,30))
    for i in range(4):
        tracker.update(i,i*.01,[Candidate(15+i*6,30,.8,3,"test")],320,180)
    row = tracker.update(5,.05,[Candidate(24,30,.98,3,"test")],320,180)
    assert row["observation"] == "Missing"
    row = tracker.update(6,.06,[Candidate(51,30,.8,3,"test")],320,180)
    assert row["observation"] == "Detected"


def test_textureless_scene_abstains_on_stabilization():
    detector = MotionCandidates()
    for i in range(3):
        detector.detect(np.full((120,160,3),25+i,np.uint8))
        assert detector.shift is None
