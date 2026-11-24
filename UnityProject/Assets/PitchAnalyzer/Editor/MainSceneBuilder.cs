using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PitchAnalyzer.Unity.Editor
{
    public static class MainSceneBuilder
    {
        public const string ScenePath = "Assets/PitchAnalyzer/Scenes/MainScene.unity";
        private const string FontPath = "Assets/PitchAnalyzer/Resources/Fonts/NotoSansCJKkr-Regular.otf";

        private static readonly Color Background = new Color32(13, 24, 44, 255);
        private static readonly Color Panel = new Color32(25, 40, 65, 255);
        private static readonly Color RowBackground = new Color32(31, 49, 76, 255);
        private static readonly Color Primary = new Color32(48, 101, 214, 255);
        private static readonly Color Ink = new Color32(242, 247, 255, 255);
        private static readonly Color Muted = new Color32(184, 202, 226, 255);

        [MenuItem("Pitch Analyzer/Create Main Scene")]
        public static void Create()
        {
            if (File.Exists(ScenePath))
            {
                Debug.Log("Pitch Analyzer: MainScene already exists. Existing scene retained.");
                return;
            }
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!File.Exists(FontPath)) throw new InvalidOperationException("Korean font asset is missing: " + FontPath);
            var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            if (!font || !font.HasCharacter('한') || !font.HasCharacter('글'))
                throw new InvalidOperationException("Unity could not import the bundled Korean font.");

            PlayerSettings.productName = "PitchAnalyzer";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.defaultScreenWidth = 540;
            PlayerSettings.defaultScreenHeight = 960;
            foreach (var target in new[] { NamedBuildTarget.Standalone, NamedBuildTarget.Android, NamedBuildTarget.iOS })
                PlayerSettings.SetApiCompatibilityLevel(target, ApiCompatibilityLevel.NET_Standard);
            EditorSettings.defaultBehaviorMode = EditorBehaviorMode.Mode2D;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var canvas = new GameObject("Pitch Analyzer", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0;
            var background = Element("Background", canvas.transform, typeof(Image));
            Stretch(background.GetComponent<RectTransform>());
            background.GetComponent<Image>().color = Background;
            background.GetComponent<Image>().raycastTarget = false;
            var app = canvas.AddComponent<AppController>();

            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            var scrollObject = Element("Main Scroll", canvas.transform, typeof(ScrollRect));
            Stretch(scrollObject.GetComponent<RectTransform>());
            var viewport = Element("Viewport", scrollObject.transform, typeof(Image), typeof(RectMask2D));
            Stretch(viewport.GetComponent<RectTransform>());
            viewport.GetComponent<Image>().color = Color.clear;
            var scroll = scrollObject.GetComponent<ScrollRect>();
            scroll.viewport = viewport.GetComponent<RectTransform>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 55;
            var body = Element("Content", viewport.transform, typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            var content = body.GetComponent<RectTransform>();
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(.5f, 1);
            content.offsetMin = content.offsetMax = Vector2.zero;
            scroll.content = content;
            body.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            Vertical(body, 26, new RectOffset(36, 36, 42, 48));

            var header = Horizontal("Header", body.transform, 18);
            var title = Text("Title", header.transform, "Pitch Analyzer", font, 57, Ink, TextAnchor.MiddleLeft, 96);
            title.fontStyle = FontStyle.Bold;
            var reset = Button("Reset", header.transform, "초기화", font, false, true);
            reset.GetComponent<LayoutElement>().preferredWidth = 220;
            reset.GetComponent<LayoutElement>().flexibleWidth = 0;
            Wire(reset, app.ResetSession);

            var slots = Horizontal("Video Slots", body.transform, 22);
            var a = Slot(slots.transform, "A", font);
            var b = Slot(slots.transform, "B", font);

            var actions = VerticalPanel("Analysis", body.transform, 16);
            Text("Analysis Heading", actions.transform, "비교 분석", font, 36, Ink, TextAnchor.MiddleLeft, 56);
            var buttons = Horizontal("Analysis Buttons", actions.transform, 16);
            var compare = Button("Compare Videos", buttons.transform, "비교 분석 시작", font, false, false);
            var sample = Button("Run Samples", buttons.transform, "가상 데이터 테스트", font, true, true);
            Wire(sample, app.RunSamples);
            var status = actions.AddComponent<AnalysisStatusUI>();
            status.Configure(Text("Status", actions.transform, "분석 대기", font, 30, Muted, TextAnchor.MiddleLeft, 56));

            var result = VerticalPanel("Results", body.transform, 6);
            Text("Results Heading", result.transform, "비교 결과", font, 36, Ink, TextAnchor.MiddleLeft, 58);
            var source = Text("Source", result.transform, "결과 없음", font, 28, Muted, TextAnchor.MiddleLeft, 0);
            var columns = Row(result.transform, font, true, 0);
            columns.metric.text = "측정 항목";
            columns.a.text = "A 영상";
            columns.b.text = "B 영상";
            columns.difference.text = "차이";
            var rows = Enumerable.Range(1, 9).Select(i => Row(result.transform, font, false, i)).ToArray();
            var toggle = Button("Toggle Details", result.transform, "측정 상세 및 실패 이유", font, false, true);
            var details = Text("Details", result.transform, "", font, 28, Muted, TextAnchor.UpperLeft, 0);
            var table = result.AddComponent<ComparisonTableUI>();
            table.Configure(rows, source, details, toggle);
            Wire(toggle, table.ToggleDetails);
            app.Configure(a, b, sample, compare, status, table);

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException("MainScene save failed.");
            if (!EditorBuildSettings.scenes.Any(entry => entry.path == ScenePath))
                EditorBuildSettings.scenes = EditorBuildSettings.scenes.Concat(new[] { new EditorBuildSettingsScene(ScenePath, true) }).ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("PITCH_ANALYZER_SCENE_CREATED: " + ScenePath);
        }

        private static VideoSlotController Slot(Transform parent, string id, Font font)
        {
            var card = VerticalPanel("Video " + id, parent, 12, 16);
            card.AddComponent<LayoutElement>().flexibleWidth = 1;
            Text("Heading", card.transform, id + " 영상", font, 35, Ink, TextAnchor.MiddleLeft, 52);
            Button("Upload", card.transform, "영상 업로드", font, false, false);

            var preview = Element("16x9 Preview", card.transform, typeof(Image), typeof(LayoutElement));
            preview.GetComponent<Image>().color = Background;
            preview.GetComponent<LayoutElement>().minHeight = 276;
            var picture = Element("Preview Surface", preview.transform, typeof(AspectRatioFitter), typeof(Image));
            var ratio = picture.GetComponent<AspectRatioFitter>();
            ratio.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            ratio.aspectRatio = 16f / 9;
            picture.GetComponent<Image>().color = new Color32(17, 31, 55, 255);
            var placeholder = Text("Preview Label", picture.transform, "미리보기 준비 중", font, 25, Muted, TextAnchor.MiddleCenter, 0);
            Stretch(placeholder.rectTransform);

            var playback = Horizontal("Playback", card.transform, 9);
            Button("Play", playback.transform, "재생", font, false, false, 25);
            Button("Stop", playback.transform, "정지", font, false, false, 25);
            var seek = Horizontal("Frame Step", card.transform, 9);
            Button("Previous Frame", seek.transform, "이전 프레임", font, false, false, 22);
            Button("Next Frame", seek.transform, "다음 프레임", font, false, false, 22);
            Text("Time", card.transform, "재생 시간 —", font, 25, Muted, TextAnchor.MiddleLeft, 42);
            Button("Remove", card.transform, "영상 제거", font, false, false);
            var slot = card.AddComponent<VideoSlotController>();
            slot.Configure(Text("Video State", card.transform, "영상 기능 준비 중", font, 25, Muted, TextAnchor.MiddleLeft, 46));
            return slot;
        }

        private static ComparisonTableUI.Row Row(Transform parent, Font font, bool header, int index)
        {
            var row = Horizontal(header ? "Columns" : "Row " + index, parent, 8);
            var image = row.AddComponent<Image>();
            image.color = header ? Background : index % 2 == 0 ? Panel : RowBackground;
            image.raycastTarget = false;
            var layout = row.GetComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(12, 12, 5, 5);
            layout.childForceExpandWidth = false;
            row.AddComponent<LayoutElement>().minHeight = 76;
            Text Cell(string name, float ratio, TextAnchor anchor)
            {
                var cell = Text(name, row.transform, "", font, header ? 27 : 28, header ? Muted : Ink, anchor, 65);
                var width = cell.GetComponent<LayoutElement>();
                width.minWidth = 0;
                width.preferredWidth = 0;
                width.flexibleWidth = ratio;
                if (header) cell.fontStyle = FontStyle.Bold;
                return cell;
            }
            return new ComparisonTableUI.Row
            {
                metric = Cell("Metric", 2.2f, TextAnchor.MiddleLeft),
                a = Cell("A", 1, TextAnchor.MiddleCenter),
                b = Cell("B", 1, TextAnchor.MiddleCenter),
                difference = Cell("Difference", 1, TextAnchor.MiddleCenter)
            };
        }

        private static void Wire(Button button, UnityAction action) => UnityEventTools.AddPersistentListener(button.onClick, action);

        private static Button Button(string name, Transform parent, string label, Font font, bool primary, bool enabled, int size = 29)
        {
            var obj = Element(name, parent, typeof(Image), typeof(Button), typeof(LayoutElement));
            var layout = obj.GetComponent<LayoutElement>();
            layout.minHeight = 65;
            layout.flexibleWidth = 1;
            var image = obj.GetComponent<Image>();
            image.color = primary ? Primary : RowBackground;
            var button = obj.GetComponent<Button>();
            button.targetGraphic = image;
            button.interactable = enabled;
            var text = Text("Label", obj.transform, label, font, size, enabled ? Ink : Muted, TextAnchor.MiddleCenter, 0);
            Stretch(text.rectTransform, 8);
            return button;
        }

        private static Text Text(string name, Transform parent, string label, Font font, int size, Color color,
            TextAnchor alignment, int minimumHeight)
        {
            var obj = Element(name, parent, typeof(Text), typeof(LayoutElement));
            obj.GetComponent<LayoutElement>().minHeight = minimumHeight;
            var text = obj.GetComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.text = label;
            text.color = color;
            text.raycastTarget = false;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }

        private static GameObject VerticalPanel(string name, Transform parent, float gap, int padding = 24)
        {
            var obj = Element(name, parent, typeof(Image), typeof(VerticalLayoutGroup));
            obj.GetComponent<Image>().color = Panel;
            obj.GetComponent<Image>().raycastTarget = false;
            Vertical(obj, gap, new RectOffset(padding, padding, padding, padding));
            return obj;
        }

        private static void Vertical(GameObject obj, float gap, RectOffset padding)
        {
            var group = obj.GetComponent<VerticalLayoutGroup>();
            group.padding = padding;
            group.spacing = gap;
            group.childControlWidth = group.childControlHeight = true;
            group.childForceExpandWidth = true;
            group.childForceExpandHeight = false;
        }

        private static GameObject Horizontal(string name, Transform parent, float gap)
        {
            var obj = Element(name, parent, typeof(HorizontalLayoutGroup));
            var group = obj.GetComponent<HorizontalLayoutGroup>();
            group.spacing = gap;
            group.childControlWidth = group.childControlHeight = true;
            group.childForceExpandWidth = true;
            group.childForceExpandHeight = false;
            group.childAlignment = TextAnchor.MiddleLeft;
            return obj;
        }

        private static GameObject Element(string name, Transform parent, params Type[] components)
        {
            var types = new[] { typeof(RectTransform) }.Concat(components).ToArray();
            var obj = new GameObject(name, types);
            obj.transform.SetParent(parent, false);
            return obj;
        }

        private static void Stretch(RectTransform rect, float inset = 0)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.one * inset;
            rect.offsetMax = -Vector2.one * inset;
        }
    }
}
