import json
from fractions import Fraction
from pathlib import Path
import av
import numpy as np
import pytest
from ball_tracking.detectors import Candidate, OnnxCandidates, MotionCandidates
from ball_tracking.tracker import BallTracker, interpolate_short_gaps
from ball_tracking.synthetic import generate, NAMES
from ball_tracking.video import analyze, encode_images
from ball_tracking.calibration import fit_plane


@pytest.fixture(scope="module")
def videos(tmp_path_factory):
    directory = tmp_path_factory.mktemp("ball-videos")
    return {name: (directory, *generate(directory, name)) for name in NAMES}


@pytest.mark.parametrize("name", NAMES)
def test_synthetic_video_io_and_positions(videos, name):
    folder, document, truth = videos[name]
    with av.open(str(folder/(name+"-tracked.mp4"))) as source:
        frames = list(source.decode(video=0))
    assert len(frames) == len(truth) == 61
    assert all(abs(float(frame.time)-row["timestampSeconds"]) < 1/90000+.000001 for frame, row in zip(frames, document["frames"]))
    assert document["realBaseballValidated"] is False
    assert document["provenance"] == "synthetic-video"
    for row, expected in zip(document["frames"], truth):
        if row["observation"] == "Detected":
            assert expected["x"] is not None
            assert np.hypot(row["x"]-expected["x"], row["y"]-expected["y"]) < 1
    if name == "no-ball":
        assert document["detectionRate"] == 0
        assert all(row["x"] is None and row["y"] is None for row in document["frames"])
    elif name == "missing":
        assert document["missingFrames"] == 2
        assert document["frames"][15]["observation"] == "Interpolated"
        assert document["frames"][16]["observation"] == "Interpolated"
    elif name == "out-of-frame":
        assert document["frames"][-1]["x"] is None
    elif name == "no-calibration":
        assert document["calibration"] is None
    else:
        assert document["detectionRate"] > .95


def test_vfr_uses_pts_and_slow_motion_is_not_assumed(videos):
    _, vfr, _ = videos["vfr"]
    steps = {round(b["timestampSeconds"]-a["timestampSeconds"], 6) for a, b in zip(vfr["frames"], vfr["frames"][1:])}
    assert len(steps) == 2
    _, slow, _ = videos["slow-motion"]
    assert slow["captureSecondsPerPlaybackSecond"] == .25
    assert abs(slow["frames"][-1]["timestampSeconds"]*.25 - .5) < 1e-8


def test_kalman_rejects_far_jump_and_ambiguous_candidates():
    tracker = BallTracker(seed=(10, 20))
    make = lambda x, y=20: Candidate(x, y, .8, 3, "test")
    assert tracker.update(0, 0, [make(10)], 640, 240)["observation"] == "Detected"
    tracker.update(1, .01, [make(15)], 640, 240)
    tracker.update(2, .02, [make(20)], 640, 240)
    jump = tracker.update(3, .03, [make(500)], 640, 240)
    assert jump["x"] is None
    ambiguity = BallTracker(seed=(100, 20)).update(0, 0, [make(98), make(102)], 640, 240)
    assert ambiguity["observation"] == "Missing" and "Ambiguous" in ambiguity["reason"]


def test_long_loss_does_not_reacquire_different_persons_white_object():
    tracker = BallTracker(seed=(10, 10))
    tracker.update(0, 0, [Candidate(10, 10, .8, 3, "test")], 640, 240)
    assert tracker.update(1, .1, [], 640, 240)["x"] is None
    result = tracker.update(2, .11, [Candidate(10, 10, .9, 3, "test")], 640, 240)
    assert result["x"] is None and "reseeding" in result["reason"]


def test_interpolation_does_not_fill_unbracketed_long_or_ambiguous_gap():
    def row(i, kind, reason="No supported candidate"):
        return dict(frameNumber=i, timestampSeconds=i*.01, observation=kind,
                    x=float(i) if kind == "Detected" else None, y=5 if kind == "Detected" else None,
                    confidence=.8 if kind == "Detected" else 0, reason=reason)
    frames = [row(0, "Missing"), row(1, "Detected"), row(2, "Missing", "Ambiguous candidates"),
              row(3, "Detected"), row(4, "Missing")]
    interpolate_short_gaps(frames)
    assert [f["observation"] for f in frames] == ["Missing", "Detected", "Missing", "Detected", "Missing"]


def test_missing_model_and_unsupported_model_head_are_explicit(tmp_path):
    with pytest.raises(FileNotFoundError):
        OnnxCandidates(tmp_path/"missing.onnx", 0)
    class UnsupportedHead:
        def setInput(self, _): pass
        def forward(self): return np.zeros((1, 84, 8400))
    adapter = object.__new__(OnnxCandidates)
    adapter.net = UnsupportedHead()
    adapter.size, adapter.class_id = 640, 0
    with pytest.raises(ValueError, match="Nx6"):
        adapter.detect(np.zeros((240, 640, 3), np.uint8))


def test_plane_calibration_known_mapping_and_degenerate_points():
    spec = dict(imagePoints=[[0,0], [100,0], [100,100], [0,100]],
                planePointsMeters=[[0,0], [10,0], [10,10], [0,10]], calibrationId="plane", measurementProtocolId="test")
    result = fit_plane(spec)
    matrix = np.array(result["homography"]).reshape(3,3)
    mapped = matrix @ np.array([50, 20, 1])
    assert np.allclose(mapped[:2]/mapped[2], [5, 2])
    assert result["motionInCalibrationPlaneConfirmed"] is False
    with pytest.raises(ValueError):
        fit_plane(dict(imagePoints=[[0,0], [1,0], [2,0], [3,0]], planePointsMeters=[[0,0], [1,0], [2,0], [3,0]]))


def test_bad_input_no_video_and_output_overwrite_are_rejected(tmp_path):
    with pytest.raises(ValueError, match="distinct"):
        analyze(tmp_path/"a.mp4", tmp_path/"a.mp4")
    with pytest.raises(ValueError, match="positive"):
        analyze(tmp_path/"a.mp4", tmp_path/"out.json", capture_scale=-1)
    with pytest.raises((OSError, ValueError)):
        analyze(tmp_path/"does-not-exist.mp4", tmp_path/"out.json")


def test_unconfirmed_video_metadata_stays_unconfirmed(videos, tmp_path):
    folder, _, _ = videos["constant"]
    doc = analyze(folder/"constant.mp4", tmp_path/"out.json", seed=(30,110), frames_dir=tmp_path/"frames")
    assert not doc["captureTimingConfirmed"] and not doc["ballIdentityVerified"]
    assert doc["calibration"] is None
    assert len(list((tmp_path/"frames").glob("*.png"))) == len(doc["frames"])


def test_uniform_lighting_change_does_not_become_a_ball_candidate():
    detector = MotionCandidates()
    assert detector.detect(np.zeros((240, 640, 3), np.uint8)) == []
    assert detector.detect(np.full((240, 640, 3), 255, np.uint8)) == []


def test_invalid_seed_is_rejected(videos, tmp_path):
    folder, _, _ = videos["constant"]
    with pytest.raises(ValueError, match="Seed"):
        analyze(folder/"constant.mp4", tmp_path/"out.json", seed=(float("nan"), 20))
