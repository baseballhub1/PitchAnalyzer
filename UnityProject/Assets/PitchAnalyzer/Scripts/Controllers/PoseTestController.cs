using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using PitchAnalyzer.Core.Models;
using UnityEngine;
using Engine = PitchAnalyzer.Core.Analysis.PitchAnalyzer;

namespace PitchAnalyzer.Unity.Pose
{
    public sealed class PoseTestController : MonoBehaviour
    {
        private readonly MediaPipeModelLoader models = new MediaPipeModelLoader();
        private readonly MediaPipeConfiguration settings = new MediaPipeConfiguration();
        private readonly PoseSkeletonRenderer overlay = new PoseSkeletonRenderer();
        private readonly PosePerformanceMonitor performance = new PosePerformanceMonitor();
        private string input = "";
        private string fps = "30";
        private string message = "PNG 또는 JPEG 투구 이미지를 선택하세요.";
        private bool show = true, numbers, showConfidence, hasPreview;
        private Texture2D preview;
        private GUISkin skin;
        private Vector2 scroll;
        private PoseFrame latest;
        private PoseVideo video;
        private CancellationTokenSource pending;

        private void Awake() => preview = new Texture2D(2, 2, TextureFormat.RGBA32, false);

        private void OnDestroy()
        {
            pending?.Cancel();
            overlay.Dispose();
            if (preview) Destroy(preview);
            if (skin) Destroy(skin);
        }

        private void OnGUI()
        {
            if (!skin)
            {
                skin = Instantiate(GUI.skin);
                var font = Resources.Load<Font>("Fonts/NotoSansCJKkr-Regular");
                if (font) skin.font = font;
                skin.label.wordWrap = true;
            }
            var original = GUI.skin;
            GUI.skin = skin;
            GUILayout.BeginArea(new Rect(12, 12, Mathf.Max(1, Screen.width - 24), Mathf.Max(1, Screen.height - 24)), GUI.skin.box);
            float width = Mathf.Max(1, Screen.width - 58);
            bool compact = width < 580;
            scroll = GUILayout.BeginScrollView(scroll, false, true);
            GUILayout.BeginVertical(GUILayout.Width(width));
            GUILayout.Label("Pitch Analyzer · MediaPipe 검증");
            GUILayout.Label("한 사람을 추적합니다. 투수가 여러 사람과 겹치면 입력 구도를 확인하세요.");
            using (new DisabledControls(pending != null))
            {
                if (!compact) GUILayout.BeginHorizontal();
                if (GUILayout.Button("이미지 선택")) Pick(false, false);
                if (GUILayout.Button("연속 이미지 폴더")) Pick(true, false);
                if (GUILayout.Button("시간 정보 JSON")) Pick(true, true);
                if (!compact) GUILayout.EndHorizontal();
                input = GUILayout.TextField(input, GUILayout.MaxWidth(width));
                settings.Mode = (PoseMode)GUILayout.Toolbar((int)settings.Mode, new[] { "IMAGE", "VIDEO" });
                settings.Model = (PoseModel)GUILayout.Toolbar((int)settings.Model, new[] { "Full", "Lite", "Heavy" });
                if (!compact) GUILayout.BeginHorizontal();
                int hand = settings.ThrowingHand == ThrowingHand.Left ? 1 : 0;
                settings.ThrowingHand = GUILayout.Toolbar(hand, new[] { "우투수", "좌투수" }) == 1 ? ThrowingHand.Left : ThrowingHand.Right;
                settings.Rotation = 90 * GUILayout.Toolbar(settings.Rotation / 90, new[] { "0°", "90°", "180°", "270°" });
                settings.Mirror = GUILayout.Toggle(settings.Mirror, "좌우 반전");
                if (!compact) GUILayout.EndHorizontal();
                if (settings.Mode == PoseMode.Video)
                {
                    GUILayout.Label("폴더 입력용 테스트 FPS · JSON의 프레임 시간은 그대로 사용");
                    fps = GUILayout.TextField(fps);
                }
                GUILayout.Label($"관절 신뢰도 기준 {settings.Confidence:F2}");
                settings.Confidence = GUILayout.HorizontalSlider(settings.Confidence, 0, 1);
                if (GUILayout.Button("MediaPipe 분석 시작")) Run();
            }
            using (new DisabledControls(pending == null))
                if (GUILayout.Button("분석 취소")) pending?.Cancel();

            GUILayout.Label(message);
            if (performance.Frames > 0)
            {
                GUILayout.Label($"초기화 {performance.InitializerMs:F1} ms · 평균 {performance.MeanMs:F1} ms · 추론 {performance.InferenceFps:F1} FPS");
                GUILayout.Label($"Unity 메모리 {MiB(performance.UnityMemory):F1} MiB ({MiB(performance.UnityMemoryDelta):+0.0;-0.0;0.0})" +
                    $" · 프로세스 메모리 {MiB(performance.WorkingSet):F1} MiB ({MiB(performance.WorkingSetDelta):+0.0;-0.0;0.0})");
            }

            show = GUILayout.Toggle(show, "스켈레톤 표시");
            numbers = GUILayout.Toggle(numbers, "디버그 관절 번호");
            var area = GUILayoutUtility.GetRect(1, Mathf.Clamp(Screen.height * .52f, 160, 680), GUILayout.ExpandWidth(true));
            if (hasPreview) overlay.Draw(area, preview, latest, settings, show, numbers);
            else GUI.Label(area, "이미지 미리보기");

            showConfidence = GUILayout.Toggle(showConfidence, "관절별 신뢰도");
            if (latest != null)
            {
                GUILayout.Label($"프레임 {latest.FrameNumber} · 이미지 {latest.ImageLandmarks.Count}/33 · 월드 {latest.WorldLandmarks.Count}/33 · 표시 가능 {latest.ImageLandmarks.Count(p => LandmarkRenderer.InImage(p) && !LandmarkRenderer.IsLow(p, settings.Confidence))}개");
                if (showConfidence)
                    foreach (var p in latest.ImageLandmarks)
                        GUILayout.Label($"{p.Number:00} {p.Name} · Visibility {Score(p.Visibility)} · Presence {Score(p.Presence)}" +
                            (!LandmarkRenderer.InImage(p) ? " · 화면 밖" : ""));
            }
            using (new DisabledControls(pending != null || video == null))
                if (GUILayout.Button("JSON 저장")) Save();

            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
            GUI.skin = original;
        }

        private bool syntheticTimestamps;

        private void Pick(bool sequence, bool manifest)
        {
#if UNITY_EDITOR
            var path = manifest ? UnityEditor.EditorUtility.OpenFilePanel("타임스탬프 JSON", "", "json") :
                sequence ? UnityEditor.EditorUtility.OpenFolderPanel("연속 이미지 폴더", "", "") :
                UnityEditor.EditorUtility.OpenFilePanelWithFilters("투구 이미지", "", new[] { "이미지", "png,jpg,jpeg" });
            if (string.IsNullOrEmpty(path)) return;
            input = path;
            settings.Mode = sequence ? PoseMode.Video : PoseMode.Image;
            if (!sequence) PreviewSelection(path);
#else
            message = "위 입력란에 로컬 이미지, 폴더 또는 JSON 경로를 입력하세요.";
#endif
        }

        private async void PreviewSelection(string path)
        {
            var request = new CancellationTokenSource();
            pending = request;
            latest = null;
            video = null;
            hasPreview = false;
            try
            {
                await MediaPipePoseProvider.ReadTextureAsync(preview, path, request.Token);
                if (this) { hasPreview = true; message = "이미지 준비 완료"; }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { if (this) message = "이미지 열기 실패 · " + ex.Message; }
            finally { pending = null; request.Dispose(); }
        }

        private async void Run()
        {
            if (pending != null) return;
            var request = new CancellationTokenSource();
            pending = request;
            latest = null;
            video = null;
            hasPreview = false;
            performance.Reset();
            message = "모델 및 프레임 준비 중";
            try
            {
                PoseImageFile[] frames;
                syntheticTimestamps = settings.Mode == PoseMode.Image || Directory.Exists(input);
                if (settings.Mode == PoseMode.Image)
                {
                    if (!PoseDetectionTest.HasImageExtension(input)) throw new ArgumentException("PNG/JPEG 파일을 선택하세요.");
                    frames = new[] { new PoseImageFile(input, 0, 0) };
                }
                else
                {
                    double.TryParse(fps, NumberStyles.Float, CultureInfo.InvariantCulture, out var rate);
                    frames = PoseDetectionTest.ReadSequence(input, rate);
                }

                var provider = new MediaPipePoseProvider(settings, frames, models, preview, null,
                    (frame, initializer, inference) =>
                    {
                        if (!this) return;
                        latest = frame;
                        hasPreview = true;
                        performance.Record(initializer, inference);
                        message = $"분석 중 {performance.Frames}/{frames.Length}" +
                            (syntheticTimestamps ? " · 테스트 타임스탬프" : "");
                    }, () => latest = null);
                var collected = await provider.LoadAsync(input, request.Token);
                var core = await Task.Run(() => new Engine().Analyze(collected), request.Token);
                request.Token.ThrowIfCancellationRequested();
                if (!this) return;
                video = collected;
                int found = collected.Frames.FindAll(f => f.ImageLandmarks.Count > 0).Count;
                message = $"분석 완료 · 인식 {found}/{frames.Length} 프레임 · 코어 측정 {core.Raw.Values.Values.Count(v => v.Success)}개" +
                    (syntheticTimestamps ? " · 테스트 타임스탬프" : "");
                if (found == 0) message += " · 사람을 검출하지 못했습니다.";
            }
            catch (OperationCanceledException) { if (this) { latest = null; message = "분석 취소"; } }
            catch (Exception ex) { if (this) { latest = null; message = $"분석 실패 · {ex.GetType().Name}: {ex.Message}"; } }
            finally
            {
                if (this) performance.Finish();
                pending = null;
                request.Dispose();
            }
        }

        private void Save()
        {
            try
            {
#if UNITY_EDITOR
                var output = UnityEditor.EditorUtility.SaveFilePanel("랜드마크 JSON 저장", "", "pose-landmarks", "json");
#else
                var output = Path.Combine(Application.persistentDataPath, "pose-landmarks.json");
#endif
                if (string.IsNullOrEmpty(output)) return;
                PoseDetectionTest.Save(output, video, syntheticTimestamps);
                message = "JSON 저장 완료 · " + output;
            }
            catch (Exception ex) { message = "JSON 저장 실패 · " + ex.Message; }
        }

        private static double MiB(long bytes) => bytes / 1048576d;
        private static string Score(double? score) =>
            score.HasValue && !double.IsNaN(score.Value) ? score.Value.ToString("F2", CultureInfo.InvariantCulture) : "미제공";

        private readonly struct DisabledControls : IDisposable
        {
            private readonly bool previous;
            public DisabledControls(bool disabled) { previous = GUI.enabled; GUI.enabled = previous && !disabled; }
            public void Dispose() => GUI.enabled = previous;
        }
    }
}
