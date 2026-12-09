"""Exercise the live C# dashboard API from Python using only the standard library."""
import argparse
import csv
import io
import json
from pathlib import Path
from urllib.error import HTTPError
from urllib.request import Request, urlopen

parser = argparse.ArgumentParser()
parser.add_argument("--url", default="http://127.0.0.1:5088")
args = parser.parse_args()
root = Path(__file__).resolve().parents[1]
checks = []


def api(path, payload=None, headers=None):
    request = Request(args.url + path, data=json.dumps(payload).encode() if payload is not None else None,
                      headers={"Content-Type": "application/json", **(headers or {})})
    with urlopen(request, timeout=30) as response:
        return response.read()


def rejected(path, payload, headers=None):
    try:
        api(path, payload, headers)
    except HTTPError as error:
        assert error.code in (400, 403), error.code
        return
    raise AssertionError("Invalid request accepted: " + path)


demo = json.loads(api("/api/demo"))
assert len(demo["metrics"]) == 46 and not demo["shareOnly"]
assert demo["synthetic"]
checks.append("C# demo JSON readable in Python")
pose_a = json.loads((root / "samples/video_a_landmarks.json").read_text(encoding="utf-8-sig"))
pose_b = json.loads((root / "samples/video_b_landmarks.json").read_text(encoding="utf-8-sig"))
result = json.loads(api("/api/analyze", {"poseA": pose_a, "poseB": pose_b, "filtered": True,
                                      "fileA": "C:/private/person-a.json", "fileB": "person-b.json"}))
assert result["a"]["videoFileName"] == "person-a.json"
assert all(m["a"]["value"] is None for m in result["metrics"] if m["group"] == "ball")
checks.append("raw A/B JSON executes existing C# analyzer; absent ball remains unavailable")
for document in [demo, result]:
    api("/api/history", {"dashboard": document, "pitcherName": "Stage8 API Smoke Private Name", "notes": "local-only smoke"})
loaded = json.loads(api("/api/history/" + result["analysisId"]))
assert loaded["dashboard"]["filtered"] and loaded["settingsJson"] and loaded["manualCorrectionsJson"]
settings = json.loads(loaded["settingsJson"])
assert settings["filtered"] and settings["a"]["width"] == pose_a["metadata"]["width"]
assert loaded["pitcherName"] == "Stage8 API Smoke Private Name"
checks.append("history preserves result, settings and manual metadata")
compared = json.loads(api("/api/recompare", {"a": demo["analysisId"], "b": result["analysisId"]}))
assert len(compared["metrics"]) == 46 and compared["analysisId"] != result["analysisId"]
assert compared["a"]["coordinateMode"] == "raw" and compared["b"]["coordinateMode"] == "filtered"
assert all(m["difference"]["value"] is None for m in compared["metrics"] if m["group"] == "pose")
checks.append("history recompare invokes C# and yields new ID")
for fmt in ("html", "json", "csv"):
    content = api("/api/export/" + fmt, result).decode("utf-8-sig")
    assert "person-a.json" not in content and "Stage8 API Smoke Private Name" not in content
    if fmt == "html":
        assert "<!doctype html>" in content and "__DASHBOARD_DATA__" not in content
    elif fmt == "json":
        assert json.loads(content)["shareOnly"]
    else:
        assert len(list(csv.reader(io.StringIO(content)))) == 139
    checks.append("anonymous " + fmt + " export")
rejected("/api/export/json", {**result, "schemaVersion": 2})
rejected("/api/export/html", {**result, "a": None})
checks.append("unsupported schema and malformed payload reject with HTTP 400")
rejected("/api/history", {"dashboard": result}, {"Origin": "https://example.invalid"})
checks.append("cross-origin write rejected")
output = root / "BuildLogs/Stage8/api-checks.json"
output.write_text(json.dumps({"passed": len(checks), "checks": checks}, indent=2), encoding="utf-8")
print(json.dumps({"passed": len(checks), "artifact": str(output)}))
