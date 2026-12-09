"""Run artificial MP4 -> Python JSON -> production C# reader/analyzer -> error report."""
import argparse
import json
import math
from pathlib import Path
import subprocess
from ball_tracking.synthetic import generate, NAMES


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--dotnet", required=True)
    parser.add_argument("--output", default="BuildLogs/Stage7/Synthetic")
    args = parser.parse_args()
    directory = Path(args.output).resolve()
    summary = []
    for name in NAMES:
        document, truth = generate(directory, name)
        folder = directory/"csharp"/name
        command = [args.dotnet, "run", "--project", "samples/PitchAnalyzer.Sample", "--no-build", "--", "--ball",
                   str(directory/(name+".json")), str(directory/(name+".json")), "--manual-a", "0", "--manual-b", "0", "--export", str(folder)]
        completed = subprocess.run(command, text=True, encoding="utf-8", errors="replace", capture_output=True)
        folder.mkdir(parents=True, exist_ok=True)
        (folder/"console.txt").write_text(completed.stdout+completed.stderr, encoding="utf-8")
        if completed.returncode:
            raise RuntimeError(f"C# compatibility failed for {name}: {completed.stderr}")
        report = json.loads((folder/"ball-comparison.json").read_text(encoding="utf-8"))
        values = {row["metric"]: row["a"] for row in report["rows"]}
        measured = values["AverageSpeedMps"]["value"]
        initial = values["InitialSpeedMps"]["value"]
        expected = None
        if name in ("no-ball", "no-calibration"):
            assert measured is None, (name, "Physical speed must be unavailable")
        else:
            start, end = report["speedStartFrameA"], report["speedEndFrameA"]
            points = [p for p in truth if start <= p["frameNumber"] <= end]
            assert len(points) >= 3 and all(p["x"] is not None for p in points)
            distance = sum(math.hypot(b["x"]-a["x"], b["y"]-a["y"])/15 for a,b in zip(points,points[1:]))
            duration = (points[-1]["timestampSeconds"]-points[0]["timestampSeconds"])*document["captureSecondsPerPlaybackSecond"]
            expected = distance/duration
            assert measured is not None and abs(measured-expected) < .25, (name, measured, expected)
        errors = [math.hypot(f["x"]-t["x"], f["y"]-t["y"]) for f,t in zip(document["frames"],truth)
                  if f["observation"] == "Detected" and t["x"] is not None]
        expected_initial = None
        if initial is not None:
            early = truth[:4]
            expected_initial = sum(math.hypot(b["x"]-a["x"], b["y"]-a["y"])/15 for a,b in zip(early,early[1:])) / (
                (early[-1]["timestampSeconds"]-early[0]["timestampSeconds"])*document["captureSecondsPerPlaybackSecond"])
            assert abs(initial-expected_initial) < 2, (name, "Early-window quantization error", initial, expected_initial)
        row = dict(scenario=name, frames=len(truth), detectionRate=document["detectionRate"],
                   trackingSuccessRate=document["trackingSuccessRate"], missingDetectionFrames=document["missingFrames"],
                   meanPositionErrorPixels=sum(errors)/len(errors) if errors else None,
                   expectedAverageMps=expected, measuredAverageMps=measured,
                   absoluteErrorMps=abs(measured-expected) if measured is not None else None,
                   averageStatus=values["AverageSpeedMps"]["status"], initialWindowMps=initial,
                   expectedInitialWindowMps=expected_initial,
                   initialWindowAbsoluteErrorMps=abs(initial-expected_initial) if initial is not None else None,
                   speedStartFrame=report["speedStartFrameA"], speedEndFrame=report["speedEndFrameA"],
                   provenance="synthetic-video", realBaseballValidated=False)
        summary.append(row)
        print(json.dumps(row))
    (directory/"stage7-summary.json").write_text(json.dumps(summary, indent=2, allow_nan=False), encoding="utf-8")
    print("All 12 artificial-video JSON round trips and speed checks passed. No real baseball accuracy claim.")


if __name__ == "__main__":
    main()
