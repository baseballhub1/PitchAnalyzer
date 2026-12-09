"""Integration and 10k-record benchmark for a disposable local dashboard database."""
import argparse
import csv
import http.client
import io
import json
import math
from pathlib import Path
import sqlite3
from statistics import median
from time import perf_counter, sleep
from urllib.error import HTTPError
from urllib.parse import urlparse
from urllib.request import Request, urlopen
from uuid import uuid4

parser = argparse.ArgumentParser()
parser.add_argument("--url", default="http://127.0.0.1:5112")
parser.add_argument("--benchmark-db", type=Path)
parser.add_argument("--video", type=Path, action="append", default=[])
args = parser.parse_args()
checks = []


def api(path, obj=None, method=None, raw=None, mime="application/json"):
    body = raw if raw is not None else None if obj is None else json.dumps(obj).encode()
    with urlopen(Request(args.url+path, data=body, method=method, headers={"Content-Type": mime}), timeout=240) as r:
        return r.read()


def call(path, obj=None, method=None):
    return json.loads(api("/api/library"+path, obj, method))


def verify(name, condition):
    assert condition, name
    checks.append(name)


def rejected(path, raw, mime):
    try:
        api("/api/library"+path, raw=raw, mime=mime)
    except HTTPError as error:
        return error.code in (400, 409)
    return False


def player(name):
    return {"name": name, "synthetic": True}


prefix = "Stage11 fixture " + uuid4().hex[:6]
overview = call("/overview")
index = call("/players", player(prefix))["id"]
verify("overview counts new fixture player", call("/overview")["players"] == overview["players"]+1)
name = prefix + " O'Neil"
call(f"/players/{index}", player(name), "PUT")
verify("create, edit and list player with literal apostrophe", any(p["name"] == name for p in call("/players?size=100")["items"]))
session = call("/sessions", {"pitcherId": index, "date": "2026-11-03", "title": "Fixture bullpen"})["id"]
verify("create and list training session", call(f"/players/{index}/sessions")["items"][0]["id"] == session)
demo = json.loads(api("/api/demo"))


def result(speed, day, basis="fixture protocol", status="Measured"):
    snapshot = json.loads(json.dumps(demo))
    snapshot["analysisId"] = uuid4().hex
    snapshot["a"]["ballComparisonBasis"] = basis
    snapshot["a"]["captureQuality"]["cameraView"] = "Side"
    value = next(x["a"] for x in snapshot["metrics"] if x["id"] == "AverageSpeedKmh")
    value.update(value=speed, status=status, confidence=.95 if speed is not None else None, basis=basis)
    request = {"pitcherId": index, "sessionId": session, "date": day, "pitchType": "포심", "slot": "A"}
    return {"pitch": request, "content": json.dumps(snapshot)}


legacy = result(100, "2026-11-01")
first = call("/import/json", legacy)[0]
verify("JSON import stores dashboard and retains 46 legacy metrics", first["inserted"] and
       len(call(f'/pitches/{first["id"]}')["measurements"]) >= 46)
verify("duplicate JSON is idempotent", not call("/import/json", legacy)[0]["inserted"])
for value, day in [(110, "2026-11-02"), (120, "2026-11-03")]:
    call("/import/json", result(value, day))
call("/import/json", result(180, "2026-11-03", "other protocol"))
call("/import/json", result(None, "2026-11-03", status="Unavailable"))
stats = call(f"/players/{index}/stats?session={session}&from=2026-11-01&to=2026-11-03")
summary = stats["groups"][0]["summary"]
verify("separate incompatible speed and omit missing value", stats["total"] == 5 and stats["excluded"] == 1 and
       [g["summary"]["count"] for g in stats["groups"]] == [3, 1])
verify("known means, sample deviation, median and quartiles",
       (summary["mean"], summary["min"], summary["max"], summary["standardDeviation"], summary["median"], summary["q1"], summary["q3"]) ==
       (110, 100, 120, 10, 110, 105, 115))
verify("record drill-down and pagination", call(f"/players/{index}/pitches?page=2&size=2")["total"] == 5 and
       len(call(f"/players/{index}/pitches?page=2&size=2")["items"]) == 2)
goal = {"pitcherId": index, "title": "Synthetic mean goal", "metric": "AverageSpeedKmh",
        "comparisonKey": stats["groups"][0]["key"], "operation": "IncreaseMean", "change": 20, "start": "2026-11-03", "end": "2026-11-30"}
call("/goals", goal)
verify("goal baseline and progress exclude other protocol", call(f"/players/{index}/goals")[0]["progress"] == .75)
legacy_csv = api("/api/export/csv", demo).decode("utf-8-sig")
imp = {"pitch": legacy["pitch"], "content": legacy_csv}
csv_record = call("/import/csv", imp)[0]
verify("legacy CSV imported with 46 metrics and unavailable compatibility", csv_record["inserted"] and
       len(call(f'/pitches/{csv_record["id"]}')["measurements"]) == 46)
export = list(csv.DictReader(io.StringIO(api(f"/api/library/players/{index}/csv").decode("utf-8-sig"))))
verify("player CSV preserves source and metadata", len(export) >= 6*46 and all(x["Source"] == "Synthetic" for x in export))
verify("complete JSON export contains snapshots, calibration and goals",
       {"AnalysisSnapshots", "Measurements", "CalibrationSettings", "PersonalGoals"} <= set(call("/export")))
backup = api("/api/library/backup")
verify("online backup is SQLite format", backup.startswith(b"SQLite format 3\0"))
temporary = call("/players", player(prefix+" temporary"))["id"]
api("/api/library/restore?confirm=replace", raw=backup, mime="application/octet-stream")
verify("restore removes post-backup write and keeps original records", not any(p["id"] == temporary for p in call("/players?size=100")["items"]) and
       call(f"/players/{index}/pitches")["total"] == 6)
verify("invalid backup is rejected without changing live records",
       rejected("/restore?confirm=replace", b"not a database", "application/octet-stream") and call(f"/players/{index}/pitches")["total"] == 6)

if args.benchmark_db:
    migration = args.benchmark_db.with_suffix(".backup-fixture.sqlite")
    migration.write_bytes(backup)
    with sqlite3.connect(migration) as raw:
        for sql in list(raw.execute("SELECT name FROM sqlite_master WHERE type='index' AND name LIKE 'IX_%'")):
            raw.execute("DROP INDEX "+sql[0])
        raw.execute("PRAGMA user_version=1")
    api("/api/library/restore?confirm=replace", raw=migration.read_bytes(), mime="application/octet-stream")
    with sqlite3.connect(args.benchmark_db) as raw:
        verify("v1 migration preserves rows and restores v2 indexes", raw.execute("PRAGMA user_version").fetchone()[0] == 2 and
               raw.execute("SELECT count(*) FROM Pitches WHERE pitcherId=?", (index,)).fetchone()[0] == 6 and
               raw.execute("SELECT count(*) FROM sqlite_master WHERE name='IX_Pitches_PlayerDate'").fetchone()[0] == 1)

if args.video:
    verify("two clips supplied for sequential queue test", len(args.video) >= 2)
    boundary = "PitchAnalyzer" + uuid4().hex
    mime = f"multipart/form-data; boundary={boundary}"

    def multipart(video):
        return (f'--{boundary}\r\nContent-Disposition: form-data; name="video"; filename="fixture.mp4"\r\n\r\n'.encode()+
                video+f"\r\n--{boundary}--\r\n".encode())

    def batch(video):
        return json.loads(api("/api/library/batch", raw=multipart(video), mime=mime))

    one, two = (p.read_bytes() for p in args.video[:2])
    a, b = batch(one), batch(two)
    verify("two videos analyzed sequentially and cache reused", a["key"] != b["key"] and batch(one)["cached"])
    verify("invalid clip rejected", rejected("/batch", multipart(b"not MP4"), mime))
    interrupted = one + uuid4().bytes
    destination = urlparse(args.url)
    connection = http.client.HTTPConnection(destination.hostname, destination.port, timeout=5)
    connection.request("POST", "/api/library/batch", multipart(interrupted), {"Content-Type": mime})
    sleep(.05)
    connection.close()
    verify("aborted analysis leaves no completed cache entry", not batch(interrupted)["cached"])
    refs = [{"pitcherId": index, "date": "2026-11-04", "pitchType": "기타", "cacheKey": r["key"], "synthetic": True} for r in (a,b)]
    saved = call("/pitches", refs)
    verify("batch commits and repeat save is idempotent", all(r["inserted"] for r in saved) and
           all(not r["inserted"] for r in call("/pitches", refs)))
    pitch = saved[0]["id"]
    selected = str(args.video[0].resolve())
    api(f"/api/library/pitches/{pitch}/video", {"path": selected}, "PUT")
    verify("relinked original video streams unchanged", api(f"/api/library/pitches/{pitch}/video") == one)
    verify("reconnected path is persisted", call(f"/pitches/{pitch}")["record"]["filePath"] == selected)
    try:
        api(f"/api/library/pitches/{pitch}/video", {"path": str(args.video[1].resolve())}, "PUT")
    except HTTPError as error:
        verify("different video rejected during reconnect", error.code == 400)
    else:
        raise AssertionError("Mismatching source accepted")

api("/api/history", {"dashboard": demo, "pitcherName": "Stage11 synthetic legacy history"})
recompare = json.loads(api("/api/recompare", {"a": demo["analysisId"], "b": demo["analysisId"]}))
saved_history = call("/pitches", [{"pitcherId": index, "date": "2026-11-04", "pitchType": "기타",
                                 "analysisId": recompare["analysisId"], "slot": "A", "synthetic": True}])
verify("a recomparison of saved reports retains slot calibration on library save", saved_history[0]["inserted"] and
       json.loads(call(f'/pitches/{saved_history[0]["id"]}')["record"]["calibration"])["Settings"])
verify("session deletion removes its associated pitches",
       call(f"/sessions/{session}", method="DELETE")["removed"] == 1 and call(f"/players/{index}/sessions")["total"] == 0)
verify("player deletion succeeds", call(f"/players/{index}", method="DELETE")["removed"] == 1)

benchmark = None
if args.benchmark_db:
    athlete = call("/players", player(prefix+" benchmark"))["id"]
    count = 10005
    base = perf_counter()
    with sqlite3.connect(args.benchmark_db) as raw:
        raw.executemany("""INSERT INTO Pitches(pitcherId,date,pitchType,sourceKey,slot,source,engine)
            VALUES(?,'2026-10-01','포심',?,'A','Synthetic','PitchAnalyzer/11')""",
            ((athlete, f"benchmark-{i}") for i in range(count)))
        ids = [r[0] for r in raw.execute("SELECT id FROM Pitches WHERE pitcherId=? ORDER BY id", (athlete,))]
        raw.executemany("INSERT INTO Measurements VALUES (?,?,?,?,?,?,?,?,?,?)", (
            (pitch_id, m["id"], 100+i%5 if m["id"]=="AverageSpeedKmh" else None,
             m["a"]["unit"], "Measured" if m["id"]=="AverageSpeedKmh" else "Unavailable",
             .9 if m["id"]=="AverageSpeedKmh" else None, "SyntheticFixture", "fixture",
             "benchmark-condition" if m["id"]=="AverageSpeedKmh" else None, "")
            for i,pitch_id in enumerate(ids) for m in demo["metrics"]))
    insert_time = perf_counter()-base
    pages, summaries = [], []
    for _ in range(3):
        t = perf_counter()
        page = call(f"/players/{athlete}/pitches?page=100&size=100")
        pages.append(perf_counter()-t)
        t = perf_counter()
        stats = call(f"/players/{athlete}/stats")
        summaries.append(perf_counter()-t)
    s = stats["groups"][0]["summary"]
    verify("10005 pitches and 460230 metrics retain correct stats and page size", page["total"] == count and
           len(page["items"]) == 100 and s["count"] == count and s["mean"] == 102 and s["median"] == 102 and
           math.isclose(s["standardDeviation"], math.sqrt(2*count/(count-1))))
    benchmark = {"syntheticPitches": count, "measurements": count*46, "fixtureWriteSeconds": round(insert_time, 3),
                 "page100MedianSeconds": round(median(pages), 4), "statsMedianSeconds": round(median(summaries), 4)}

print(json.dumps({"passed": len(checks), "checks": checks, "benchmark": benchmark}, ensure_ascii=True))
