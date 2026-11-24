using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using PitchAnalyzer.Core.Models;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Debug = UnityEngine.Debug;

namespace PitchAnalyzer.Unity.Pose
{
    [InitializeOnLoad]
    public static class VideoBatchTest
    {
        private const string Pending = "PitchAnalyzer.Stage4";

        static VideoBatchTest()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Pending, false))
                    EditorApplication.delayCall += Execute;
            };
        }

        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Use validate-video.ps1.");
            EditorSceneManager.OpenScene(PitchAnalyzer.Unity.Editor.MainSceneBuilder.ScenePath);
            EditorWindow.GetWindow(Type.GetType("UnityEditor.GameView,UnityEditor"));
            SessionState.SetBool(Pending, true);
            EditorApplication.EnterPlaymode();
        }

        private static async void Execute()
        {
            int code = 1;
            try
            {
                using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(4));
                var token = deadline.Token;
                string pathA = Required("PITCHANALYZER_VIDEO_A");
                string pathB = Required("PITCHANALYZER_VIDEO_B");
                bool fixture = Environment.GetEnvironmentVariable("PITCHANALYZER_VIDEO_FIXTURE") == "1";
                VerifyProbeValidation();
                var (trackA, sourceA) = await Inspect(pathA, "A", token);
                var (trackB, sourceB) = await Inspect(pathB, "B", token);
                if (fixture)
                {
                    Require(sourceA.SourceFrames == 24 && sourceB.SourceFrames == 20, "Fixture frame count changed.");
                    Require(sourceA.DetectedFrames == 24 && sourceB.DetectedFrames == 0, "Fixture detections leaked across sessions.");
                    double Delta(int i) => trackA.Frames[i].TimestampSeconds.Value - trackA.Frames[i - 1].TimestampSeconds.Value;
                    Require(Math.Abs(Delta(1) - Delta(2)) > .02, "The original VFR deltas were lost.");
                }
                if (fixture)
                {
                    var crop = new FfmpegVideoSource(new MediaPipeConfiguration
                    {
                        Mode = PoseMode.Video, AnalysisRegion = (.12, .08, .96, .97)
                    }, new MediaPipeModelLoader());
                    var cropped = await new PoseProviderAdapter(crop).LoadAsync(pathA, token);
                    Require(cropped.Frames.Count == trackA.Frames.Count && crop.DetectedFrames > 0,
                        "Pitcher crop failed to return source frames and usable pose data.");
                    var before = trackA.Frames[0].ImageLandmarks[0];
                    var after = cropped.Frames.First(frame => frame.ImageLandmarks.Count == 33).ImageLandmarks[0];
                    Require(Math.Abs(before.X - after.X) + Math.Abs(before.Y - after.Y) < .10,
                        "Cropped landmark did not map back to the original image.");
                    Debug.Log("PITCH_ANALYZER_STAGE5_CROP_OK");
                }
                await VerifyCancellation(pathA, token);

                var app = UnityEngine.Object.FindFirstObjectByType<AppController>();
                var a = GameObject.Find("Video A").GetComponent<VideoSlotController>();
                var b = GameObject.Find("Video B").GetComponent<VideoSlotController>();
                a.SelectPath(pathA);
                b.SelectPath(pathB);
                await Until(() => a.State == VideoSlotState.Ready && b.State == VideoSlotState.Ready, token, "VideoPlayer could not prepare both files.");
                Click(app.transform, "Pose Model");
                var model = app.GetComponentsInChildren<Button>().Single(button => button.name == "Pose Model");
                Require(model.GetComponentInChildren<Text>().text.Contains("Lite"), "Lite selector did not update.");
                Click(app.transform, "Pose Model");
                Click(app.transform, "Compare Videos");
                Click(app.transform, "Cancel Analysis");
                await Until(() => app.State == AppAnalysisState.Waiting || app.State == AppAnalysisState.Failed, token,
                    "Cancel button did not stop comparison.");
                Require(app.State == AppAnalysisState.Waiting && app.LastResult == null, "Cancellation published a result.");
                Click(app.transform, "Compare Videos");
                await Until(() => app.State == AppAnalysisState.Complete || app.State == AppAnalysisState.Failed, token, "Comparison timed out.");
                Require(app.State == AppAnalysisState.Complete, app.ErrorMessage);
                Require(app.LastResult.A.Source == PoseDataSource.MediaPipe && app.LastResult.B.Source == PoseDataSource.MediaPipe &&
                    app.LastResult.Rows.Count == 10, "The comparison table did not receive two real sources.");
                if (fixture)
                    Require(app.LastResult.Rows.All(row => !row.B.Success), "A blank clip produced measurements.");
                Click(a.transform, "Play");
                await Until(() => a.CurrentPoseIndex >= 1, token, "VideoPlayer did not deliver a synchronized frame.");
                Click(a.transform, "Play");
                Click(b.transform, "Play");
                await Until(() => b.CurrentPoseIndex >= 0, token, "B did not display a frame.");
                Click(b.transform, "Play");
                int selected = a.CurrentPoseIndex;
                if (fixture) VerifyMarker(a);
                if (selected < trackA.Frames.Count - 1)
                {
                    Click(a.transform, "Next Frame");
                    await Until(() => a.CurrentPoseIndex > selected, token, "Frame stepping did not update the overlay.");
                    if (fixture) VerifyMarker(a);
                    Click(a.transform, "Previous Frame");
                    await Until(() => a.CurrentPoseIndex == selected, token, "Previous Frame did not restore the original frame.");
                    if (fixture) VerifyMarker(a);
                }

                if (trackA.Frames[a.CurrentPoseIndex].ImageLandmarks.Count > 0)
                {
                    int frame = a.CurrentPoseIndex;
                    Click(a.transform, "Set Measurement Frame");
                    await Until(() => app.State == AppAnalysisState.Complete || app.State == AppAnalysisState.Failed, token, "Manual frame calculation timed out.");
                    var start = app.LastResult.A.Raw.Events[PitchingPhase.Start];
                    Require(app.State == AppAnalysisState.Complete && start.IsManual && start.FrameNumber == frame,
                        "Manual event did not reach the existing analysis engine.");
                    Click(a.transform, "Clear Measurement Frame");
                    await Until(() => app.State == AppAnalysisState.Complete, token, "Automatic restore timed out.");
                    Require(!app.LastResult.A.Raw.Events[PitchingPhase.Start].IsManual, "Automatic restore retained manual state.");
                }

                string output = Path.GetFullPath("../BuildLogs/Stage4-Landmarks-A.json");
                PoseDetectionTest.Save(output, trackA, false);
                var saved = JsonUtility.FromJson<Exported>(File.ReadAllText(output));
                Require(saved.frames?.Length == trackA.Frames.Count &&
                    Math.Abs(saved.frames.Last().timestampSeconds - trackA.Frames.Last().TimestampSeconds.Value) < .000001,
                    "Export lost video frames or presentation timestamps.");
                Debug.Log($"PITCH_ANALYZER_STAGE4_COMPARE_OK A={app.LastResult.Rows.Count(r => r.A.Success)} B={app.LastResult.Rows.Count(r => r.B.Success)} diff={app.LastResult.Rows.Count(r => r.Difference.Success)}");
                string screenshot = Path.Combine(Application.temporaryCachePath, "Stage4-" + Guid.NewGuid().ToString("N") + ".png");
                ScreenCapture.CaptureScreenshot(screenshot);
                await Until(() => File.Exists(screenshot) && new FileInfo(screenshot).Length > 0, token, "Playback capture was unavailable.");
                File.Copy(screenshot, Path.GetFullPath("../BuildLogs/Stage4-Playback.png"), true);
                File.Delete(screenshot);
                Debug.Log("PITCH_ANALYZER_STAGE4_VIDEO_OK");
                code = 0;
            }
            catch (Exception ex) { Debug.LogException(ex); }
            finally
            {
                SessionState.SetBool(Pending, false);
                EditorApplication.Exit(code);
            }
        }

        private static async Task<(PoseVideo, FfmpegVideoSource)> Inspect(string path, string label, CancellationToken token)
        {
            var monitor = new PosePerformanceMonitor();
            monitor.Reset();
            var watch = Stopwatch.StartNew();
            var source = new FfmpegVideoSource(new MediaPipeConfiguration { Mode = PoseMode.Video }, new MediaPipeModelLoader());
            var video = await new PoseProviderAdapter(source).LoadAsync(path, token);
            monitor.Finish();
            Require(source.SourceFrames == source.DecodedFrames && source.DecodedFrames == source.AnalyzedFrames &&
                video.Frames.Count == source.AnalyzedFrames, "A video frame was dropped.");
            Require(video.Frames.Select(f => f.FrameNumber).SequenceEqual(Enumerable.Range(0, source.SourceFrames)) &&
                video.Frames.All(f => f.ImageLandmarks.Count == 33 && f.WorldLandmarks.Count == 33 ||
                    f.ImageLandmarks.Count == 0 && f.WorldLandmarks.Count == 0), "Pose record incomplete.");
            const double mib = 1048576;
            Debug.Log(FormattableString.Invariant(
                $"PITCH_ANALYZER_STAGE4_METRICS {label} declared={source.DeclaredFrames} source={source.SourceFrames} decoded={source.DecodedFrames} analyzed={source.AnalyzedFrames} detected={source.DetectedFrames} duplicate_pts={source.DuplicateTimestamps} missing={source.SourceFrames - source.DecodedFrames} seconds={watch.Elapsed.TotalSeconds:F2} working_set_mib={monitor.WorkingSet / mib:F1} delta_mib={monitor.WorkingSetDelta / mib:F1}"));
            return (video, source);
        }

        private static async Task VerifyCancellation(string path, CancellationToken token)
        {
            using var cancel = CancellationTokenSource.CreateLinkedTokenSource(token);
            var source = new FfmpegVideoSource(new MediaPipeConfiguration { Mode = PoseMode.Video }, new MediaPipeModelLoader());
            try
            {
                await new PoseProviderAdapter(source, new CancelAtFirstFrame(cancel)).LoadAsync(path, cancel.Token);
            }
            catch (OperationCanceledException) when (source.AnalyzedFrames == 1)
            {
                Debug.Log("PITCH_ANALYZER_STAGE4_CANCEL_OK");
                return;
            }
            throw new InvalidOperationException("Cancellation did not interrupt the streaming decoder.");
        }

        private static void VerifyMarker(VideoSlotController slot)
        {
            var source = slot.DisplayedTexture;
            var previous = RenderTexture.active;
            var target = RenderTexture.GetTemporary(source.width, source.height, 0);
            var pixel = new Texture2D(1, 1);
            try
            {
                Graphics.Blit(source, target);
                RenderTexture.active = target;
                pixel.ReadPixels(new Rect(20, source.height - 21, 1, 1), 0, 0);
                var color = pixel.GetPixel(0, 0);
                bool correct = slot.CurrentPoseIndex % 2 == 0 ? color.r > color.b + .3f : color.b > color.r + .3f;
                Require(correct, $"The displayed pixel marker does not match pose frame {slot.CurrentPoseIndex} ({color}).");
                Debug.Log($"PITCH_ANALYZER_STAGE4_SYNC frame={slot.CurrentPoseIndex} color={color}");
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.Destroy(pixel);
            }
        }
        private static void VerifyProbeValidation()
        {
            const string sample = "{\"streams\":[{\"width\":2,\"height\":3,\"side_data_list\":[{\"rotation\":90}]}],\"frames\":[{\"width\":2,\"height\":3,\"pts_time\":\"1.25\"},{\"width\":2,\"height\":3,\"pts_time\":\"1.25\"},{\"width\":2,\"height\":3,\"best_effort_timestamp_time\":\"1.43\"}]}";
            var result = FfmpegVideoSource.ParseProbe(sample);
            Require(result.DuplicateTimestamps == 1 && result.ClockwiseRotation == 270 &&
                result.Timestamps.SequenceEqual(new[] { 1.25, 1.25, 1.43 }), "Probe PTS or rotation regression.");
            try { FfmpegVideoSource.ParseProbe(sample.Replace("1.43", "1.24")); }
            catch (InvalidDataException) { return; }
            throw new InvalidOperationException("Backward timestamps were accepted.");
        }

        private static void Click(Transform root, string name)
        {
            var button = root.GetComponentsInChildren<Button>().Single(b => b.name == name);
            Require(button.interactable, $"{name} is unavailable.");
            button.onClick.Invoke();
        }

        private static async Task Until(Func<bool> done, CancellationToken token, string error)
        {
            var watch = Stopwatch.StartNew();
            while (!done())
            {
                token.ThrowIfCancellationRequested();
                if (watch.Elapsed.TotalSeconds > 60) throw new TimeoutException(error);
                await Task.Delay(10, token);
            }
        }

        private static void Require(bool condition, string error)
        {
            if (!condition) throw new InvalidOperationException(error);
        }

        private static string Required(string name) =>
            Environment.GetEnvironmentVariable(name) ?? throw new InvalidOperationException(name + " is missing.");

        private sealed class CancelAtFirstFrame : IProgress<PoseReadProgress>
        {
            private readonly CancellationTokenSource cancel;
            public CancelAtFirstFrame(CancellationTokenSource cancel) => this.cancel = cancel;
            public void Report(PoseReadProgress value) => cancel.Cancel();
        }

#pragma warning disable CS0649 // Unity populates the JSON fields.
        [Serializable] private sealed class Exported { public ExportedFrame[] frames; }
        [Serializable] private sealed class ExportedFrame { public double timestampSeconds; }
#pragma warning restore CS0649
    }
}
