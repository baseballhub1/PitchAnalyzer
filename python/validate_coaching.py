"""Compare automatic local video analysis with independently annotated frames."""
import argparse
from collections import defaultdict
import json
import math
from pathlib import Path
from statistics import mean
from urllib.parse import urlparse
from urllib.request import Request, urlopen
from uuid import uuid4


ANGLE_KEYS = {"elbow", "frontKnee", "shoulder", "torso"}


def finite(value):
    return isinstance(value, (int, float)) and not isinstance(value, bool) and math.isfinite(value)


def index(value):
    if type(value) is not int or value < 0:
        raise ValueError("Annotation frames must be non-negative original decoded frame numbers.")
    return value


def evaluate(annotations, coaching, track):
    """Unobserved samples count as missing, including interpolated ball locations."""
    frames = {row["frame"]: row for row in coaching["frames"]}
    detected = {row["frameNumber"]: row for row in track["frames"] if row["observation"] == "Detected"}
    result = []
    if "releaseFrame" in annotations:
        expected = index(annotations["releaseFrame"])
        actual = coaching.get("releaseFrame")
        result.append(row("release", expected, expected, actual, "frame"))
    for annotation in annotations.get("angles", []):
        frame, metric, expected = index(annotation["frame"]), annotation["metric"], annotation["degrees"]
        if metric not in ANGLE_KEYS or not finite(expected) or not 0 <= expected <= 180:
            raise ValueError("Angle needs a supported metric and a finite angle from 0 to 180 degrees.")
        value = frames.get(frame, {}).get(metric)
        result.append(row(metric, frame, expected, value, "deg"))
    for annotation in annotations.get("ball", []):
        frame, x, y = index(annotation["frame"]), annotation["x"], annotation["y"]
        if not finite(x) or not finite(y) or not 0 <= x < track["width"] or not 0 <= y < track["height"]:
            raise ValueError("Ball annotations need coordinates inside the original decoded image.")
        value = detected.get(frame)
        entry = {"metric": "ball", "frame": frame, "expected": [x, y], "unit": "px",
                 "actual": [value["x"], value["y"]] if value else None, "error": None}
        if value:
            entry["error"] = math.hypot(value["x"]-x, value["y"]-y)
        result.append(entry)
    if not result:
        raise ValueError("At least one independent annotation is required per clip.")
    return result


def row(metric, frame, expected, actual, unit):
    return {"metric": metric, "frame": frame, "expected": expected, "actual": actual, "unit": unit,
            "signedError": actual-expected if finite(actual) else None,
            "error": abs(actual-expected) if finite(actual) else None}


def summarize(clips):
    environments = defaultdict(lambda: {"clipCount": 0, "failedClips": 0, "metrics": defaultdict(list)})
    for clip in clips:
        group = environments[clip["environment"]]
        group["clipCount"] += 1
        group["failedClips"] += int("failure" in clip)
        for r in clip["measurements"]:
            group["metrics"][r["metric"]].append(r["error"])
    for group in environments.values():
        group["clipSuccessRate"] = (group["clipCount"]-group["failedClips"])/group["clipCount"]
        for name, errors in group["metrics"].items():
            observed = [e for e in errors if finite(e)]
            group["metrics"][name] = {"observed": len(observed), "annotated": len(errors),
                                      "successRate": len(observed)/len(errors),
                                      "meanAbsoluteError": mean(observed) if observed else None,
                                      "maximumAbsoluteError": max(observed) if observed else None}
    return environments


def post(server, endpoint, data, content_type):
    request = Request(server+endpoint, data=data, headers={"Content-Type": content_type})
    with urlopen(request, timeout=210) as response:
        return json.load(response)


def analyze_clip(server, video, hand, annotations):
    boundary = uuid4().hex
    if video.stat().st_size > 30*1024*1024:
        raise ValueError("Clip exceeds the dashboard's 30 MiB limit.")
    header = f'--{boundary}\r\nContent-Disposition: form-data; name="video"; filename="clip.mp4"\r\n\r\n'.encode()
    imported = post(server, "/api/video", header+video.read_bytes()+f"\r\n--{boundary}--\r\n".encode(),
                    "multipart/form-data; boundary="+boundary)
    track, pose = imported["ball"], imported["pose"]
    # Same input in both slots exercises the production analyzer without injecting the ground truth.
    request = {"poseA": pose, "poseB": pose, "handA": hand, "handB": hand,
               "ballA": track, "filtered": annotations.get("filtered", False)}
    analyzed = post(server, "/api/analyze", json.dumps(request).encode(), "application/json")
    return evaluate(annotations, analyzed["coaching"]["a"], track)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("manifest", type=Path, help="JSON manifest with clips, environments and manual annotations")
    parser.add_argument("--url", default="http://127.0.0.1:5088")
    parser.add_argument("--output", required=True, type=Path)
    args = parser.parse_args()
    url = urlparse(args.url)
    if url.scheme != "http" or url.hostname not in ("localhost", "127.0.0.1") or url.username or url.path not in ("", "/"):
        parser.error("The validation endpoint must be a local dashboard server.")
    manifest = json.loads(args.manifest.read_text(encoding="utf-8-sig"))
    clips = []
    for item in manifest["clips"]:
        clip = {"id": item["id"], "environment": item["environment"], "measurements": []}
        try:
            clip["measurements"] = analyze_clip(args.url.rstrip("/"), args.manifest.parent/item["video"],
                                                item.get("hand", ""), item["annotations"])
        except (OSError, KeyError, ValueError) as error:
            clip["failure"] = str(error)
        clips.append(clip)
    output = {"provenance": manifest.get("provenance", "unspecified"), "clips": clips,
              "environments": summarize(clips),
              "successDefinition": "Automatic measurement available for a manually annotated sample."}
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(output, ensure_ascii=False, indent=2, allow_nan=False), encoding="utf-8")
    return int(not clips or any("failure" in clip for clip in clips))


if __name__ == "__main__":
    raise SystemExit(main())
