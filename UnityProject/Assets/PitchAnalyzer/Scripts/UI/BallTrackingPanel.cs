using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using PitchAnalyzer.Core.BallTracking;
using PitchAnalyzer.Core.Models;
using UnityEngine;
using UnityEngine.UI;

namespace PitchAnalyzer.Unity
{
    // Runtime-created controls preserve the existing scene and prefab connections.
    public sealed class BallTrackingPanel : MonoBehaviour
    {
        private VideoSlotController a, b;
        private Font font;
        private Text comparison, notice, positionA, positionB;
        private bool visible = true;
        private float nextPositionRefresh;
        private sealed class Confirmation { public bool value; public Text text; public string label; }

        public void Configure(VideoSlotController slotA, VideoSlotController slotB, Transform parent)
        {
            a = slotA; b = slotB; font = parent.GetComponentInChildren<Text>(true).font;
            var panel = new GameObject("Stage 7 Ball Review", typeof(RectTransform), typeof(VerticalLayoutGroup));
            panel.transform.SetParent(parent, false);
            var layout = panel.GetComponent<VerticalLayoutGroup>(); layout.spacing = 8; layout.childControlHeight = true;
            layout.childControlWidth = true; layout.childForceExpandHeight = false;
            Label(panel.transform, "야구공 추적 · 실제 야구공 검출 성능 미검증 · 보정 조건이 없으면 실제 구속을 표시하지 않습니다.", 100);
            positionA = Slot(panel.transform, "A", a);
            positionB = Slot(panel.transform, "B", b);
            Action(panel.transform, "공 위치·궤적 ON / OFF", () => { visible = !visible; a.SetBallVisible(visible); b.SetBallVisible(visible); });
            Action(panel.transform, "공 분석 CSV · JSON 저장", Save);
            comparison = Label(panel.transform, "A·B 공 분석 대기", -1);
            notice = Label(panel.transform, "MP4 선택 후 인체 분석을 실행하고, 동일 MP4로 생성한 공 JSON을 불러오세요. 녹색은 직접 검출, 주황색은 보간입니다.", 160);
            a.BallChanged += Refresh; b.BallChanged += Refresh;
        }

        private Text Slot(Transform parent, string name, VideoSlotController slot)
        {
            Label(parent, name + " · 원본 MP4와 SHA-256이 일치하는 공 JSON", 55);
            var path = Input(parent, "공 추적 JSON 파일의 전체 경로", "");
            var status = Label(parent, "현재 프레임: —", 60);
            var pixels = Input(parent, "보정 선분의 픽셀 길이", "");
            var meters = Input(parent, "같은 공 운동 평면에서 측정한 실제 길이 (m)", "");
            var id = Input(parent, "보정 좌표계 ID · 릴리스 위치 비교 시 같아야 함", "");
            var protocol = Input(parent, "A/B 측정 구간·영상 시작 기준을 정의한 프로토콜 ID", "");
            var scale = Input(parent, "촬영 초 / 재생 초 · 4배 슬로모션은 0.25", "1");
            var uncertainty = Input(parent, "공 위치 불확실성 (픽셀)", "1");
            var camera = Confirm(parent, "고정 카메라 확인");
            var lens = Confirm(parent, "렌즈 왜곡 보정 또는 무시 가능 확인");
            var plane = Confirm(parent, "공이 보정 평면 안에서 이동함을 확인");
            var uniform = Confirm(parent, "공의 전체 이동 구간에서 픽셀 축척이 일정함을 확인");
            var clock = Confirm(parent, "촬영 시간·슬로모션 배율 확인");
            var identity = Confirm(parent, "추적 대상이 야구공임을 직접 확인");
            Action(parent, name + " 공 JSON 불러오기", () => Guard(() => slot.LoadBallTrackingJson(path.text.Trim())));
            Action(parent, name + " 거리 보정 적용", () => Guard(() =>
            {
                var c = new SpeedCalibration { method = "UniformPlaneScale", metersPerPixel = Number(meters)/Number(pixels),
                    pixelUncertainty = Number(uncertainty, allowZero: true), calibrationId = id.text.Trim(), measurementProtocolId = protocol.text.Trim(),
                    cameraStaticConfirmed = camera.value, lensDistortionCorrected = lens.value, motionInCalibrationPlaneConfirmed = plane.value,
                    uniformScaleValidConfirmed = uniform.value };
                slot.ApplyBallCalibration(c, Number(scale), clock.value, identity.value);
            }));
            Action(parent, name + " 현재 프레임을 수동 릴리스로 지정", () => Guard(() => slot.SetManualBallRelease(true)));
            Action(parent, name + " 수동 릴리스 해제", () => Guard(() => slot.SetManualBallRelease(false)));
            Action(parent, name + " 릴리스 추정 프레임 이동", () => Guard(() =>
            { if (!slot.SeekToBallRelease()) throw new InvalidOperationException("인체 분석 프레임 또는 릴리스 추정값이 없습니다."); }));
            return status;
        }
        private void Refresh()
        {
            if (!comparison) return;
            var text = new StringBuilder("항목 | A | B | B−A\n");
            if (a.BallResult != null && b.BallResult != null)
                foreach (var row in BallComparisonAnalyzer.Compare(a.BallResult, b.BallResult))
                    text.AppendLine(row.Metric + " | " + Format(row.A) + " | " + Format(row.B) + " | " + Format(row.Difference));
            foreach (var item in new[] { ("A", a.BallResult), ("B", b.BallResult) })
            {
                if (item.Item2 == null) continue;
                text.AppendLine(item.Item1 + " 릴리스: " + item.Item2.Release.status + " · " + item.Item2.Release.reason);
                text.AppendLine(item.Item1 + " 평균 구속: " + Format(item.Item2.Values[BallMetric.AverageSpeedKmh]));
                foreach (var reason in item.Item2.Diagnostics) text.AppendLine(reason);
            }
            comparison.text = text.ToString();
        }
        private void Update()
        {
            if (Time.unscaledTime < nextPositionRefresh) return;
            nextPositionRefresh = Time.unscaledTime + .1f;
            Position(a, positionA); Position(b, positionB);
        }
        private static void Position(VideoSlotController slot, Text label)
        {
            if (!slot || !label) return;
            int number = slot.CurrentSourceFrameNumber;
            var point = slot.BallTrack?.frames.FirstOrDefault(f => f.frameNumber == number);
            label.text = point == null ? "현재 공 위치: —" : $"프레임 {number} · {point.observation} · x={point.x:F1}, y={point.y:F1} · 근거 {point.confidence:F2}";
        }
        private void OnDestroy() { if (a) a.BallChanged -= Refresh; if (b) b.BallChanged -= Refresh; }
        private void Guard(System.Action action) { try { action(); notice.text = "공 분석 갱신. 측정 근거와 실패 원인을 확인하세요."; } catch (Exception ex) { notice.text = "공 분석 오류: " + ex.Message; } }
        private void Save() => Guard(() =>
        {
            if (a.BallResult == null || b.BallResult == null) throw new InvalidOperationException("A/B 공 JSON을 모두 불러오세요.");
            string directory = Path.Combine(Application.persistentDataPath, "Reports"); Directory.CreateDirectory(directory);
            string prefix = Path.Combine(directory, "ball-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N"));
            File.WriteAllText(prefix+".json", BallReportExporter.Json(a.BallResult, b.BallResult), new UTF8Encoding(false));
            File.WriteAllText(prefix+".csv", BallReportExporter.Csv(a.BallResult, b.BallResult), new UTF8Encoding(true));
            Debug.Log("Ball comparison saved: " + prefix);
        });
        private static string Format(MeasurementResult v) => v.Success ? $"{v.Value:F2}{v.Unit} [{v.Status}; {v.Quality?.Score:F2}]" : "측정 불가: " + v.FailureReason;
        private static double Number(InputField field, bool allowZero = false)
        {
            if (!double.TryParse(field.text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ||
                double.IsNaN(value) || double.IsInfinity(value) || (allowZero ? value < 0 : value <= 0)) throw new ArgumentException("거리·배율·오차 입력을 확인하세요.");
            return value;
        }
        private Text Label(Transform parent, string value, float height)
        {
            var obj = new GameObject("Ball Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text), typeof(LayoutElement));
            obj.transform.SetParent(parent, false); obj.GetComponent<LayoutElement>().preferredHeight = height;
            var text = obj.GetComponent<Text>(); text.font = font; text.fontSize = 21; text.color = Color.white; text.text = value; text.raycastTarget = false;
            return text;
        }
        private void Action(Transform parent, string label, UnityEngine.Events.UnityAction action)
        {
            var obj = new GameObject(label, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
            obj.transform.SetParent(parent, false); obj.GetComponent<LayoutElement>().preferredHeight = 64;
            obj.GetComponent<Image>().color = new Color(.12f,.2f,.26f);
            var button = obj.GetComponent<Button>(); button.targetGraphic = obj.GetComponent<Image>(); button.onClick.AddListener(action);
            var text = Label(obj.transform, label, 64); text.alignment = TextAnchor.MiddleCenter; Stretch(text.rectTransform);
        }
        private InputField Input(Transform parent, string label, string value)
        {
            Label(parent,label,50);
            var obj = new GameObject(label, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(InputField), typeof(LayoutElement));
            obj.transform.SetParent(parent,false); obj.GetComponent<LayoutElement>().preferredHeight = 60;
            var text = Label(obj.transform,value,60); text.color = Color.black; text.alignment = TextAnchor.MiddleLeft; Stretch(text.rectTransform);
            var input = obj.GetComponent<InputField>(); input.targetGraphic = obj.GetComponent<Image>(); input.textComponent = text; input.text = value;
            return input;
        }
        private Confirmation Confirm(Transform parent, string label)
        {
            var state = new Confirmation { label = label };
            Action(parent,label+" · 미확인", () => { state.value = !state.value; state.text.text = label + (state.value ? " · 확인" : " · 미확인"); });
            state.text = parent.GetChild(parent.childCount-1).GetComponentInChildren<Text>();
            return state;
        }
        private static void Stretch(RectTransform rect) { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero; }
    }
}
