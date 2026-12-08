using System;
using System.IO;
using System.Text;
using PitchAnalyzer.Core.Models;
using PitchAnalyzer.Core.Presentation;
using UnityEngine;
using UnityEngine.UI;

namespace PitchAnalyzer.Unity
{
    // Created by AppController so existing scene/prefab references remain valid.
    public sealed class StageSixReviewUI : MonoBehaviour
    {
        private AppController app;
        private VideoSlotController a, b;
        private ComparisonResult shown;
        private Text summary, notice;
        private AngleTimelineGraphic graph;
        private readonly Button[] events = new Button[12];
        private bool filtered, skeleton = true;
        private Font font;

        public void Configure(AppController owner, VideoSlotController slotA, VideoSlotController slotB, Transform parent)
        {
            app = owner; a = slotA; b = slotB;
            font = parent.GetComponentInChildren<Text>(true).font;
            var panel = new GameObject("Stage 6 Review", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            panel.transform.SetParent(parent, false);
            var layout = panel.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 8; layout.childControlHeight = true; layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            summary = Label(panel.transform, "6단계 검토 · 분석 결과 대기", 70);
            AddButton(panel.transform, "원본 / 보정 전환", () => { filtered = !filtered; Publish(); });
            AddButton(panel.transform, "스켈레톤 ON / OFF", () => { skeleton = !skeleton; a.SetSkeletonVisible(skeleton); b.SetSkeletonVisible(skeleton); });
            AddButton(panel.transform, "분석 결과 CSV · JSON 저장", Export);
            Label(panel.transform, "각도 변화 · A 팔꿈치(청록), 무릎(노랑) / B 팔꿈치(파랑), 무릎(주황) · 세로축 0–180° / 가로축 영상별 시간", 90);
            var plot = new GameObject("Angle Graph", typeof(RectTransform), typeof(CanvasRenderer), typeof(LayoutElement), typeof(AngleTimelineGraphic));
            plot.transform.SetParent(panel.transform, false);
            plot.GetComponent<LayoutElement>().preferredHeight = 240;
            graph = plot.GetComponent<AngleTimelineGraphic>();
            graph.raycastTarget = false;
            for (int i = 0; i < events.Length; i++)
            {
                int slot = i / 6; var phase = (PitchingPhase)(i % 6);
                events[i] = AddButton(panel.transform, (slot == 0 ? "A " : "B ") + phase, () =>
                {
                    bool moved = (slot == 0 ? a : b).SeekToEvent(phase, filtered);
                    notice.text = moved ? "이벤트 프레임을 불러옵니다." : "선택한 이벤트의 영상 프레임이 없습니다. 가상 데이터는 타임라인만 확인할 수 있습니다.";
                });
                events[i].interactable = false;
            }
            notice = Label(panel.transform, "근거점수는 정확도 확률이 아닙니다. UI는 Unity에서 추후 검증해야 합니다.", 110);
        }

        private void Update()
        {
            if (shown == app.LastResult) return;
            shown = app.LastResult;
            Publish();
        }

        private void Publish()
        {
            var model = shown == null ? null : new ComparisonViewModel(shown.A, shown.B, filtered);
            summary.text = model == null ? "6단계 검토 · 분석 결과 대기" :
                (filtered ? "보정 좌표" : "원본 좌표") + " · 2D 투영 지표 · 아래 이벤트 버튼으로 프레임 이동";
            graph.SetData(model);
            if (model != null) app.Table.Show(model.Comparison);
            for (int i = 0; i < events.Length; i++)
            {
                PitchingEvent e = null;
                if (model != null) (i < 6 ? model.EventsA : model.EventsB).TryGetValue((PitchingPhase)(i % 6), out e);
                events[i].interactable = e != null && e.Success && app.State == AppAnalysisState.Complete;
                events[i].GetComponentInChildren<Text>().text = (i < 6 ? "A " : "B ") + (PitchingPhase)(i % 6) +
                    (e == null ? " —" : e.Success ? $" · {e.FrameNumber}번 · {e.TimestampSeconds:F3}초" : " · " + e.FailureReason);
            }
        }

        private void Export()
        {
            if (shown == null) { notice.text = "분석 결과가 없습니다."; return; }
            try
            {
                var model = new ComparisonViewModel(shown.A, shown.B, filtered);
                string folder = Path.Combine(Application.persistentDataPath, "Reports");
                Directory.CreateDirectory(folder);
                string prefix = Path.Combine(folder, "pitch-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N"));
                File.WriteAllText(prefix + ".json", AnalysisExporter.Json(model), new UTF8Encoding(false));
                File.WriteAllText(prefix + ".csv", AnalysisExporter.Csv(model), new UTF8Encoding(true));
                notice.text = "분석 결과 저장: " + prefix + " (.json / .csv)";
            }
            catch (Exception ex) { notice.text = "저장 실패: " + ex.Message; }
        }

        private Text Label(Transform parent, string value, float height)
        {
            var obj = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text), typeof(LayoutElement));
            obj.transform.SetParent(parent, false);
            obj.GetComponent<LayoutElement>().preferredHeight = height;
            var text = obj.GetComponent<Text>(); text.font = font; text.fontSize = 22;
            text.color = Color.white; text.text = value; text.raycastTarget = false;
            return text;
        }
        private Button AddButton(Transform parent, string label, UnityEngine.Events.UnityAction action)
        {
            var obj = new GameObject(label, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
            obj.transform.SetParent(parent, false);
            obj.GetComponent<LayoutElement>().preferredHeight = 64;
            obj.GetComponent<Image>().color = new Color(.12f, .18f, .27f);
            var button = obj.GetComponent<Button>(); button.targetGraphic = obj.GetComponent<Image>(); button.onClick.AddListener(action);
            var text = Label(obj.transform, label, 64); text.alignment = TextAnchor.MiddleCenter;
            var rect = text.rectTransform; rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
            return button;
        }
    }
}
