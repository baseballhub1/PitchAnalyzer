"""Local Stage 9 API checks; optional artificial-video upload exercises MediaPipe Tasks."""
import argparse
import csv
import io
import json
from pathlib import Path
from urllib.error import HTTPError
from urllib.request import Request, urlopen

parser = argparse.ArgumentParser()
parser.add_argument("--url", default="http://127.0.0.1:5088")
parser.add_argument("--video", type=Path)
args = parser.parse_args()
root = Path(__file__).resolve().parents[1]
passed = 0


def read(name):
    return json.loads((root/"samples"/name).read_text(encoding="utf-8-sig"))


def post(path, data, content_type="application/json"):
    encoded = json.dumps(data).encode() if content_type == "application/json" else data
    with urlopen(Request(args.url+path, data=encoded, headers={"Content-Type":content_type}), timeout=180) as response:
        return response.read()


def check(condition):
    global passed
    assert condition
    passed += 1


def invalid(edits, message):
    try:
        post("/api/analyze", {**request, "editA":edits})
    except HTTPError as error:
        check(error.code == 400 and message in error.read().decode())
    else:
        raise AssertionError("Invalid data was accepted")


a=read("video_a_landmarks.json")
b=read("video_b_landmarks.json")
ball=read("ball_tracking_contract.json")
initial=ball["frames"][0]
request=dict(poseA=a,poseB=b,ballA=ball,filtered=True,
             editA=dict(view="Side",cameraId="shared",joints=[
                 dict(frame=a["frames"][0]["frameNumber"],joint="RightWrist",x=.45,y=.5)],
                 ball=[dict(frame=initial["frameNumber"],x=40,y=60)],
                 ground=dict(x1=10,y1=10,x2=110,y2=10,meters=4,sameLocalGroundScale=True)),
             editB=dict(view="Front",cameraId="shared"))
result=json.loads(post("/api/analyze",request))
metrics={m["id"]:m for m in result["metrics"]}
check(result["a"]["captureQuality"]["cameraView"] == "Side" and result["b"]["captureQuality"]["cameraView"] == "Front")
check(metrics["RelativeStride"]["difference"]["value"] is None and "camera view" in metrics["RelativeStride"]["difference"]["reason"])
check(metrics["TotalTime"]["difference"]["value"] is not None)
check(len(result["beforeCorrection"]) == 46 and result["a"]["captureQuality"]["groundReferenceMetersPerPixel"] == .04)
check(any(p["state"] == "Manual" for c in result["charts"] if c["id"]=="ball-path" for s in c["series"] for p in s["points"]))
check(any(c["id"]=="elbow-progress" and all(0<=p["x"]<=100 for s in c["series"] for p in s["points"]) for c in result["charts"]))
check(metrics["AverageSpeedKmh"]["b"]["value"] is None)
shared=json.loads(post("/api/export/json",result))
check(shared["shareOnly"] and len(shared["beforeCorrection"]) == 46)
rows=list(csv.DictReader(io.StringIO(post("/api/export/csv",result).decode("utf-8-sig"))))
check(len(rows)==138 and rows[0]["CameraView"]=="Side" and "BeforeValue" in rows[0])
invalid(dict(ground=dict(x1=10,y1=10,x2=10,y2=10,meters=4)),"too close")
invalid(dict(ground=dict(x1=10,y1=10,x2=110,y2=10,meters=-4)),"positive")
invalid(dict(ball=[dict(frame=initial["frameNumber"],x=-1,y=4)]),"inside")
invalid(dict(joints=[dict(frame=-1,joint="RightWrist",x=.5,y=.5)]),"existing frame")

if args.video:
    boundary="PitchAnalyzerStageNineTest"
    content_type=f"multipart/form-data; boundary={boundary}"
    def upload(payload):
        prefix=f'--{boundary}\r\nContent-Disposition: form-data; name="video"; filename="test.mp4"\r\n\r\n'.encode()
        return json.loads(post("/api/video",prefix+payload+f"\r\n--{boundary}--\r\n".encode(),content_type))
    imported=upload(args.video.read_bytes())
    check(len(imported["pose"]["frames"]) == len(imported["ball"]["frames"]) > 0)
    check(imported["ball"]["timingSource"] == "presentation-timestamps" and not imported["ball"]["ballIdentityVerified"])
    unavailable=json.loads(post("/api/analyze",dict(poseA=imported["pose"],poseB=imported["pose"],ballA=imported["ball"])))
    check(all(m["a"]["value"] is None for m in unavailable["metrics"] if m["group"]=="pose"))
    try:
        upload(b"not a video")
    except HTTPError as error:
        check(error.code==400 and b"decode" in error.read())
    else:
        raise AssertionError("Corrupt video was accepted")

print(f"{passed} Stage 9 API checks passed")
