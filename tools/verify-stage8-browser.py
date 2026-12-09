"""Orca browser smoke test. Start the C# dashboard server first; no extra packages.
Creates local smoke-test history records. Does not submit videos to the server.
"""
import argparse
import json
from pathlib import Path
import subprocess
import time

parser = argparse.ArgumentParser()
parser.add_argument("--page", required=True, help="Pinned Orca browser page ID")
parser.add_argument("--url", default="http://127.0.0.1:5088")
parser.add_argument("--video-smoke", action="store_true", help="Generate two artificial H.264 clips (requires Stage 7 Python dependencies)")
parser.add_argument("--coaching-smoke", action="store_true", help="Exercise the Stage 10 report and overlay with fixture landmarks")
parser.add_argument("--library-smoke", action="store_true", help="Exercise Stage 11 using a disposable local database")
parser.add_argument("--offline-only", action="store_true", help="Use --url file:///.../preview/dashboard.html")
args = parser.parse_args()
root = Path(__file__).resolve().parents[1]
checks = []


def call(command, *arguments):
    process = subprocess.run(["orca", command, "--page", args.page, *map(str, arguments), "--json"],
                             capture_output=True, encoding="utf-8", timeout=45, check=True)
    result = json.loads(process.stdout)
    if not result.get("ok"):
        raise RuntimeError(result)
    return result["result"]


def evaluate(expression):
    result = call("eval", "--expression", expression)["result"]
    return json.loads(result)


def element(name, role="button", index=0):
    refs = call("snapshot")["refs"]
    matches = [key for key, value in refs.items() if value.get("role") == role and value.get("name") == name]
    matches.sort(key=lambda s: int(s.lstrip("e")))
    if len(matches) <= index:
        raise AssertionError((name, role, refs))
    return matches[index]


def click(name):
    call("click", "--element", element(name))


def check(name, expression):
    actual = evaluate(expression)
    assert actual, (name, actual)
    checks.append(name)


def eventually(expression):
    for _ in range(30):
        if evaluate(expression):
            return
        time.sleep(.1)
    raise AssertionError(expression)


call("goto", "--url", args.url)
if args.offline_only:
    check("offline eight cards and 46 metrics", "window.pitchDashboard.getData().metrics.length===46 && document.querySelectorAll('#cards article').length===8")
    check("offline unsupported actions disabled", "document.querySelector('#analyze').disabled && document.querySelector('#save-history').disabled && document.querySelector('#export-html').disabled")
    check("offline SVG graphs render", "document.querySelectorAll('.chart svg').length>10")
    click("영상 업로드")
    call("upload", "--element", element("C# 대시보드 JSON 불러오기"), "--files", root / "preview/dashboard.json")
    eventually("document.querySelector('#message').textContent.includes('C# 계산 결과')")
    check("offline C# snapshot import", "window.pitchDashboard.getData().metrics.length===46 && window.pitchDashboard.getData().shareOnly")
    check("offline no internet requests", "performance.getEntriesByType('resource').every(r=>!r.name.startsWith('http'))")
    path=root / "BuildLogs/Stage8/browser-offline-checks.json"
    path.write_text(json.dumps({"page":args.page,"checks":checks},ensure_ascii=False,indent=2),encoding="utf-8")
    print(json.dumps({"checks":len(checks),"artifact":str(path)}))
    raise SystemExit(0)
eventually("window.pitchDashboard && !window.pitchDashboard.getData().shareOnly")
check("home has eight cards and 46 C# metrics", "document.querySelectorAll('#cards .card').length===8 && window.pitchDashboard.getData().metrics.length===46")
check("visible A/B/difference confidence", "[...document.querySelectorAll('#cards .card')].every(c=>c.querySelectorAll('.card-quality').length===2 && c.querySelector('.delta small'))")
click("투구 자세")
check("nine joint graphs", "document.querySelectorAll('#joint-charts article').length===9 && !document.querySelector('#joints').classList.contains('hidden')")
click("구속 및 공 궤적")
check("seven ball graphs", "document.querySelectorAll('#ball-charts article').length===7")
click("종합 리포트")
check("46 detail rows", "document.querySelectorAll('#details tr').length===47")
for label, count in [("pose", 31), ("ball", 17), ("all", 47)]:
    # Resolve the actual select by its visible accessibility name.
    refs = call("snapshot")["refs"]
    combo = next(k for k, v in refs.items() if v.get("role") == "combobox")
    call("select", "--element", combo, "--value", label)
    check("detail filter " + str(count-1), f"document.querySelectorAll('#details tr').length==={count}")
click("영상 업로드")
call("upload", "--element", element("관절 JSON", index=0), "--files", root / "samples/video_a_landmarks.json")
call("upload", "--element", element("관절 JSON", index=1), "--files", root / "samples/video_b_landmarks.json")
click("C# 엔진으로 A/B 분석")
eventually("document.querySelector('#message').textContent.includes('C# 분석 완료')")
check("C# analyze completed and missing ball is unavailable", "window.pitchDashboard.getData().metrics.length===46 && window.pitchDashboard.getData().metrics.filter(m=>m.group==='ball').every(m=>m.a.value===null) && document.querySelector('[data-page=ball]').disabled")
if args.coaching_smoke:
    click("영상 업로드")
    evaluate("""(()=>{for(const slot of ['a','b']){
        document.getElementById(slot+'-camera').value='fixture-aligned';
        document.getElementById(slot+'-view').value='Side';
    }document.getElementById('target-b').checked=true;return true})()""")
    click("C# 엔진으로 A/B 분석")
    eventually("window.pitchDashboard.getData().coaching?.overlayAllowed===true")
    click("코칭 리포트")
    check("coaching report has six phases per slot and reference B",
          "document.querySelectorAll('#coaching details').length===12 && window.pitchDashboard.getData().coaching.targetB")
    check("coaching candidates have an evidence bound and count limit",
          "window.pitchDashboard.getData().coaching.candidates.length<=3 && window.pitchDashboard.getData().coaching.candidates.every(f=>f.evidence>=.7)")
    evaluate("(document.querySelector('#coaching article button').click(),true)")
    eventually("!document.querySelector('#compare').classList.contains('hidden') && !document.querySelector('#coaching-visual canvas').hidden")
    check("evidence jump highlights an overlay with live angle values",
          "document.querySelector('#coaching-visual').textContent.includes('앞무릎') && window.pitchDashboard.getData().coaching.largestFrameDifference.frameA>=0")
    if args.video_smoke:
        import sys
        sys.path.insert(0, str(root / "python"))
        import numpy as np
        from ball_tracking.video import encode_images
        directory = root / "BuildLogs/Stage10"
        directory.mkdir(parents=True, exist_ok=True)
        for slot, (width, height, fps, bgr) in enumerate([
            (1280, 800, 20, (225, 40, 5)), (1920, 1080, 30, (10, 40, 225))
        ]):
            output = directory / f"overlay-{slot}.mp4"
            image = np.zeros((height, width, 3), dtype=np.uint8)
            image[:] = bgr
            encode_images(output, ((image, i/fps) for i in range(fps+1)), width, height, fps)
            click("영상 업로드")
            call("upload", "--element", element("로컬 영상", index=slot), "--files", output)
        click("A/B 비교")
        eventually("document.getElementById('va').readyState>=2 && document.getElementById('vb').readyState>=2")
        evaluate("(document.getElementById('video-coaching').checked=true,true)")
        # Sample between the skeleton strokes. Two 46% video layers yield about 180 of 255 alpha.
        mixed="(()=>{const c=document.querySelector('#coaching-visual canvas');const p=c.getContext('2d').getImageData(420,290,1,1).data;return p[0]>55&&p[2]>25&&p[1]<70&&p[3]>160&&p[3]<200})()"
        eventually(mixed)
        check("translucent overlay combines both original video frames",mixed)
        evaluate("""(()=>{const c=document.querySelector('#coaching-visual canvas');
            window.overlayBeforeMirror=c.toDataURL();
            document.getElementById('mirror-coaching').checked=false;return true})()""")
        eventually("document.querySelector('#coaching-visual canvas').toDataURL()!==window.overlayBeforeMirror")
        check("handedness mirror changes the rendered overlay",
              "document.querySelector('#coaching-visual canvas').toDataURL()!==window.overlayBeforeMirror")
    click("영상 업로드")
    evaluate("(document.getElementById('b-view').value='Rear',true)")
    click("C# 엔진으로 A/B 분석")
    eventually("window.pitchDashboard.getData().b.captureQuality.cameraView==='Rear'")
    click("A/B 비교")
    check("camera mismatch blocks the coaching overlay",
          "!window.pitchDashboard.getData().coaching.overlayAllowed && document.querySelector('#coaching-visual canvas').hidden")
if args.video_smoke:
    import sys
    sys.path.insert(0, str(root / "python"))
    import numpy as np
    import cv2
    from ball_tracking.video import encode_images
    for slot, fps in [(0, 20), (1, 30)]:
        output = root / f"BuildLogs/Stage8/ui-{fps}fps.mp4"
        def images():
            for index in range(20 * fps):
                image = np.full((240, 640, 3), 24, np.uint8)
                cv2.putText(image, f"SYNTHETIC UI ONLY / {fps} FPS / {index}", (24, 110), cv2.FONT_HERSHEY_SIMPLEX, .7, (100, 230, 190), 2)
                yield image, index / fps
        encode_images(output, images(), 640, 240, fps)
        click("영상 업로드")
        call("upload", "--element", element("로컬 영상", index=slot), "--files", output)
    click("A/B 비교")
    eventually("document.querySelector('#va').readyState>=2 && document.querySelector('#vb').readyState>=2")
    check("different-FPS local H.264 decode", "document.querySelector('#va').videoWidth===640 && document.querySelector('#vb').videoWidth===640")
    click("A 재생/일시 정지")
    eventually("document.querySelector('#va').currentTime>.05")
    click("A 재생/일시 정지")
    check("individual A playback leaves B paused", "document.querySelector('#va').paused && document.querySelector('#vb').paused")
    call("select", "--element", element("재생 속도", "combobox"), "--value", ".25")
    click("A/B 동시 재생")
    eventually("!document.querySelector('#va').paused && !document.querySelector('#vb').paused")
    click("동시 일시 정지")
    check("simultaneous play and pause", "document.querySelector('#va').paused && document.querySelector('#vb').paused")
    # Event selection must seek to the C#-provided source timestamp.
    refs = call("snapshot")["refs"]
    release = next(key for key, value in refs.items() if value.get("role") == "button" and value.get("name", "").startswith("릴리스 추정"))
    call("click", "--element", release)
    eventually("Math.abs(document.querySelector('#va').currentTime-window.pitchDashboard.getData().a.events.find(e=>e.phase==='EstimatedRelease').playbackTime)<.06")
    check("timeline seeks original event PTS", "document.querySelector('#va').paused")
    check("video remains local", "performance.getEntriesByType('resource').filter(r=>r.name.startsWith('http')).every(r=>new URL(r.name).hostname==='127.0.0.1')")
click("분석 기록")
call("fill", "--element", element("사용자 지정 이름", "textbox"), "--value", "Stage8 Browser Smoke")
call("fill", "--element", element("분석 메모", "textbox"), "--value", "Synthetic browser verification")
click("현재 결과 로컬 저장")
eventually("document.querySelector('#history-list').textContent.includes('Stage8 Browser Smoke')")
check("local history appears", "document.querySelector('#history-a').options.length>=1")
refs = call("snapshot")["refs"]
saved = next(key for key, item in refs.items() if item.get("role") == "button" and "Stage8 Browser Smoke" in item.get("name", ""))
call("click", "--element", saved)
eventually("document.querySelector('#message').textContent.includes('저장 기록을 다시')")
check("saved record opens with its notes", "document.querySelector('#pitcher-name').value==='Stage8 Browser Smoke' && document.querySelector('#notes').value==='Synthetic browser verification'")
click("분석 기록")
click("기록 A 슬롯 / 기록 B 슬롯 재비교")
eventually("document.querySelector('#message').textContent.includes('재비교')")
check("history recompare uses C#", "window.pitchDashboard.getData().metrics.length===46 && document.querySelector('#message').textContent.includes('C#')")
check("history result detaches previous local videos", "!document.querySelector('#va').getAttribute('src') && !document.querySelector('#vb').getAttribute('src')")
click("A/B 비교")
check("six synchronization modes and progress warning", "document.querySelector('#sync').options.length===6 && window.pitchDashboard.getData().syncModes.find(p=>p.id==='Progress').unit==='progress'")
click("종합 분석")
if args.library_smoke:
    click("홈")
    eventually("document.querySelector('#club-summary').textContent.includes('등록 선수')")
    click("선수 관리")
    evaluate("""(()=>{document.querySelector('#player-name').value='Stage11 Browser Fixture';
        document.querySelector('#player-synthetic').checked=true;document.querySelector('#player-form').requestSubmit();return true})()""")
    eventually("document.querySelector('#player-list').textContent.includes('Stage11 Browser Fixture')")
    check("player form saves marked synthetic player", "document.querySelector('#player-list').textContent.includes('가상 선수')")
    click("훈련 기록")
    eventually("document.querySelector('#train-player').value!==''")
    evaluate("""(()=>{document.querySelector('#session-title').value='Browser bullpen';
        document.querySelector('#session-form').requestSubmit();return true})()""")
    eventually("document.querySelector('#session-list').textContent.includes('Browser bullpen')")
    click("현재 분석 저장")
    eventually("document.querySelector('#pitch-list').textContent.includes('투구 열기')")
    click("투구 열기")
    eventually("!document.querySelector('#compare').classList.contains('hidden')")
    check("saved pitch reopens existing dashboard", "!document.querySelector('#saved-pitch-viewer').classList.contains('hidden')")
    click("성장 분석")
    eventually("document.querySelector('#growth-content').textContent.includes('전체 1')")
    check("growth panel displays measurements and provenance controls", "document.querySelector('#growth-metric').options.length>5 && document.querySelector('#growth-range').options.length===5")
    if args.video_smoke and args.coaching_smoke:
        click("영상 분석")
        for i in range(2):
            call("upload", "--element", element("MP4 영상 여러 개"), "--files", root / f"BuildLogs/Stage10/overlay-{i}.mp4")
        evaluate("(document.querySelector('#batch-list button').click(),true)")
        check("batch queue supports per-video cancellation",
              "document.querySelector('#batch-list').textContent.includes('취소') && document.querySelector('#batch-list').textContent.includes('대기')")
        click("대기열 실행")
        eventually("document.querySelector('#batch-progress').textContent.includes('1 / 2 완료')")
        check("batch progress and result link reflect completed clip", "document.querySelector('#batch-list').textContent.includes('분석 결과')")
    click("종합 분석")
call("viewport", "--width", 390, "--height", 844, "--scale", 1, "--mobile")
check("mobile layout fits viewport", "document.documentElement.scrollWidth<=window.innerWidth+1")
call("viewport", "--width", 1440, "--height", 1000, "--scale", 1)
shot = call("screenshot")
checks.append({"screenshot": shot})
path = root / ("BuildLogs/Stage11/browser-checks.json" if args.library_smoke else
               "BuildLogs/Stage10/browser-checks.json" if args.coaching_smoke else "BuildLogs/Stage8/browser-checks.json")
path.parent.mkdir(parents=True, exist_ok=True)
path.write_text(json.dumps({"page": args.page, "checks": checks}, ensure_ascii=False, indent=2), encoding="utf-8")
print(json.dumps({"checks": len(checks)-1, "artifact": str(path)}, ensure_ascii=True))
