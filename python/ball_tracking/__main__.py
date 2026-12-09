import argparse
import json
import sys
from pathlib import Path
from .video import analyze
from .synthetic import generate, NAMES
from .calibration import fit_plane


def main():
    parser = argparse.ArgumentParser(description="Experimental ball candidates/tracking. Real baseball accuracy is unvalidated.")
    sub = parser.add_subparsers(dest="command", required=True)
    track = sub.add_parser("track")
    track.add_argument("input")
    track.add_argument("output_json")
    track.add_argument("--annotated")
    track.add_argument("--frames-dir")
    track.add_argument("--seed", nargs=2, type=float, metavar=("X", "Y"))
    track.add_argument("--model", help="Optional ONNX with postprocessed Nx6 xyxy/score/class output")
    track.add_argument("--class-id", type=int)
    track.add_argument("--capture-scale", type=float, default=1)
    track.add_argument("--timing-confirmed", action="store_true")
    track.add_argument("--identity-verified", action="store_true", help="Operator has actually verified the tracked object's identity")
    track.add_argument("--calibration", help="JSON calibration object")
    suite = sub.add_parser("synthetic")
    suite.add_argument("directory")
    suite.add_argument("--scenario", choices=NAMES)
    calibration_parser = sub.add_parser("calibrate")
    calibration_parser.add_argument("correspondences_json")
    calibration_parser.add_argument("output_json")
    args = parser.parse_args()
    try:
        if args.command == "calibrate":
            mapping = fit_plane(json.loads(Path(args.correspondences_json).read_text(encoding="utf-8")))
            Path(args.output_json).parent.mkdir(parents=True, exist_ok=True)
            Path(args.output_json).write_text(json.dumps(mapping, indent=2, allow_nan=False), encoding="utf-8")
            print("Plane fit written. Camera, motion-plane and independent calibration validation still required.")
        elif args.command == "synthetic":
            summary = []
            for name in (args.scenario,) if args.scenario else NAMES:
                doc, truth = generate(args.directory, name)
                errors = [((f["x"]-t["x"])**2+(f["y"]-t["y"])**2)**.5 for f, t in zip(doc["frames"], truth)
                          if f["observation"] == "Detected" and t["x"] is not None]
                row = dict(scenario=name, frames=len(doc["frames"]), detectionRate=doc["detectionRate"],
                           trackingSuccessRate=doc["trackingSuccessRate"], missingFrames=doc["missingFrames"],
                           meanPositionErrorPixels=sum(errors)/len(errors) if errors else None,
                           maxPositionErrorPixels=max(errors) if errors else None)
                summary.append(row)
                print(json.dumps(row))
            Path(args.directory, "tracking-summary.json").write_text(json.dumps(summary, indent=2), encoding="utf-8")
        else:
            calibration = json.loads(Path(args.calibration).read_text(encoding="utf-8")) if args.calibration else None
            doc = analyze(args.input, args.output_json, args.annotated, seed=args.seed, model=args.model, class_id=args.class_id,
                          capture_scale=args.capture_scale, timing_confirmed=args.timing_confirmed,
                          identity_verified=args.identity_verified, calibration=calibration, frames_dir=args.frames_dir)
            print(f'Experimental tracking: detection={doc["detectionRate"]:.3f}, supported={doc["trackingSuccessRate"]:.3f}; real baseball validation=False')
        return 0
    except (ValueError, OSError, RuntimeError) as error:
        print(str(error), file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
