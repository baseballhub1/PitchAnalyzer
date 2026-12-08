"""Cross-language checks against the C# generated, checked-in synthetic report.

These check transport/presentation, not real baseball accuracy or a second analyzer.
Regenerate preview using tools/validate-stage8.ps1 before changing the schema.
"""
import csv
from html.parser import HTMLParser
import io
import json
import math
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def document():
    return json.loads((ROOT / "preview/dashboard.json").read_text(encoding="utf-8-sig"))


class EmbeddedData(HTMLParser):
    def __init__(self):
        super().__init__()
        self.capture = False
        self.chunks = []
        self.external = []

    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        if tag == "script" and attrs.get("type") == "application/json":
            self.capture = True
        for key in ("src", "href"):
            if attrs.get(key, "").startswith(("https://", "http://")):
                self.external.append(attrs[key])

    def handle_endtag(self, tag):
        if tag == "script":
            self.capture = False

    def handle_data(self, data):
        if self.capture:
            self.chunks.append(data)


def test_dotnet_html_contains_same_json_and_no_external_dependencies():
    parser = EmbeddedData()
    parser.feed((ROOT / "preview/dashboard.html").read_text(encoding="utf-8-sig"))
    embedded = json.loads("".join(parser.chunks))
    assert embedded == document()
    assert not parser.external


def test_public_export_excludes_private_metadata_and_preserves_missing_speed():
    d = document()
    assert d["shareOnly"] and d["synthetic"] and d["schemaVersion"] == 1
    assert d["a"]["videoFileName"] == "Video A" and d["b"]["cameraId"] == ""
    assert not {"pitcherName", "notes", "settingsJson"}.intersection(d)
    assert next(m for m in d["metrics"] if m["id"] == "InitialSpeedKmh")["a"]["value"] is None


def test_46_metric_contract_and_graph_missing_values_are_json_null():
    d = document()
    assert len({m["id"] for m in d["metrics"]}) == 46
    assert sum(m["group"] == "pose" for m in d["metrics"]) == 30
    assert sum(m["group"] == "ball" for m in d["metrics"]) == 16
    points = [p for c in d["charts"] for s in c["series"] for p in s["points"]]
    assert any(p["state"] == "Missing" and p["y"] is None for p in points)
    assert all(math.isfinite(p["x"]) and (p["y"] is None or math.isfinite(p["y"])) for p in points)


def test_sync_contract_uses_distinct_original_fps_and_progress_rates():
    d = document()
    plans = {p["id"]: p for p in d["syncModes"]}
    assert len(plans) == 6
    p = plans["Progress"]
    assert p["enabled"] and p["unit"] == "progress" and p["rateMultiplierB"] != 1
    middle = plans["Original"]["samples"][100]
    assert middle["frameA"] != middle["frameB"]


def test_csv_is_parseable_and_contains_all_three_slots_for_every_metric():
    rows = list(csv.DictReader(io.StringIO((ROOT / "preview/report.csv").read_text(encoding="utf-8-sig"))))
    assert len(rows) == 46 * 3
    assert {row["Slot"] for row in rows} == {"A", "B", "B-A"}
    assert len({row["Metric"] for row in rows}) == 46
    missing = next(r for r in rows if r["Metric"] == "InitialSpeedKmh" and r["Slot"] == "A")
    assert missing["Value"] == "" and missing["FailureReason"]
