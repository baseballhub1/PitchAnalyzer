import pytest
from validate_coaching import evaluate, summarize


def test_errors_and_coverage_use_direct_observations():
    annotations = {"releaseFrame": 2, "angles": [{"frame": 2, "metric": "elbow", "degrees": 100}],
                   "ball": [{"frame": 2, "x": 10, "y": 10}, {"frame": 3, "x": 20, "y": 20}]}
    pose = {"releaseFrame": 3, "frames": [{"frame": 2, "elbow": 104}]}
    track = {"width": 100, "height": 100, "frames": [
        {"frameNumber": 2, "observation": "Detected", "x": 13, "y": 14},
        {"frameNumber": 3, "observation": "Interpolated", "x": 20, "y": 20}]}
    checks = evaluate(annotations, pose, track)
    assert [row["error"] for row in checks] == [1, 4, 5, None]
    summary = summarize([{"environment": "side", "measurements": checks},
                         {"environment": "side", "failure": "decode", "measurements": []}])
    assert summary["side"]["failedClips"] == 1
    assert summary["side"]["metrics"]["ball"] == {
        "observed": 1, "annotated": 2, "successRate": .5, "meanAbsoluteError": 5, "maximumAbsoluteError": 5}


def test_absent_and_invalid_coordinates_do_not_score():
    track = {"width": 100, "height": 100, "frames": []}
    pose = {"releaseFrame": None, "frames": []}
    assert evaluate({"releaseFrame": 5}, pose, track)[0]["error"] is None
    with pytest.raises(ValueError, match="inside"):
        evaluate({"ball": [{"frame": 0, "x": -1, "y": 5}]}, pose, track)
