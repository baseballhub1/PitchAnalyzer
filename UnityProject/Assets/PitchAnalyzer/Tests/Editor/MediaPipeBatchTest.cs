using System;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Engine = PitchAnalyzer.Core.Analysis.PitchAnalyzer;

namespace PitchAnalyzer.Unity.Pose
{
    [InitializeOnLoad]
    public static class MediaPipeBatchTest
    {
        private const string Pending = "PitchAnalyzer.MediaPipeTest";

        static MediaPipeBatchTest() => EditorApplication.playModeStateChanged += StateChanged;

        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Run the PowerShell validator.");
            EditorSceneManager.OpenScene(MediaPipeTestSceneBuilder.ScenePath);
            SessionState.SetBool(Pending, true);
            EditorApplication.EnterPlaymode();
        }

        private static void StateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Pending, false))
                EditorApplication.delayCall += Execute;
        }

        private static async void Execute()
        {
            Texture2D blank = null;
            var path = Path.Combine(Application.temporaryCachePath, "pitchanalyzer-blank-" + Guid.NewGuid().ToString("N") + ".png");
            int exit = 1;
            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
                var token = timeout.Token;
                blank = new Texture2D(128, 128, TextureFormat.RGBA32, false);
                blank.SetPixels32(new Color32[128 * 128]);
                blank.Apply();
                File.WriteAllBytes(path, blank.EncodeToPNG());

                var settings = new MediaPipeConfiguration();
                var models = new MediaPipeModelLoader();
                var empty = await new MediaPipePoseProvider(settings, new[] { new PoseImageFile(path, 0, 0) }, models, null)
                    .LoadAsync("blank", token);
                if (empty.Frames.Count != 1 || empty.Frames[0].ImageLandmarks.Count != 0)
                    throw new InvalidOperationException("Blank IMAGE frame unexpectedly produced a pose.");

                VerifyTimingGuard();
                string real = Environment.GetEnvironmentVariable("PITCHANALYZER_TEST_POSE_IMAGE");
                if (!string.IsNullOrEmpty(real))
                {
                    var realVideo = await new MediaPipePoseProvider(settings,
                        new[] { new PoseImageFile(real, 0, 0) }, models, null).LoadAsync("image", token);
                    if (realVideo.Frames[0].ImageLandmarks.Count != 33 || realVideo.Frames[0].WorldLandmarks.Count != 33)
                        throw new InvalidOperationException("Expected 33 image and world landmarks from the supplied image.");
                    var frame = realVideo.Frames[0];
                    if (realVideo.Source != PitchAnalyzer.Core.Models.PoseDataSource.MediaPipe ||
                        !frame.ImageLandmarks.Select(p => p.Number).SequenceEqual(Enumerable.Range(0, 33)) ||
                        !frame.ImageLandmarks.Any(p => p.Visibility >= settings.Confidence) ||
                        !frame.ImageLandmarks.Any(p => p.Presence >= settings.Confidence))
                        throw new InvalidOperationException("IMAGE lost the MediaPipe source, landmark IDs or confidence scores.");
                    _ = new Engine().Analyze(realVideo);
                    Debug.Log($"PITCH_ANALYZER_MEDIAPIPE_LANDMARKS image=33 world=33 visibility={frame.ImageLandmarks[0].Visibility:F3} presence={frame.ImageLandmarks[0].Presence:F3}");
                    Debug.Log("PITCH_ANALYZER_MEDIAPIPE_REAL_IMAGE_OK");
                }

                settings.Mode = PoseMode.Video;
                string sequence = Environment.GetEnvironmentVariable("PITCHANALYZER_TEST_POSE_SEQUENCE");
                var frames = string.IsNullOrEmpty(sequence) ? new[] { new PoseImageFile(path, 0, 0), new PoseImageFile(path, 2, .08) } :
                    PoseDetectionTest.ReadSequence(sequence, 30);
                if (frames.Length < 2) throw new InvalidOperationException("VIDEO test needs at least two frames.");
                var a = await new MediaPipePoseProvider(settings, frames, models, null).LoadAsync("A", token);
                var b = await new MediaPipePoseProvider(settings, new[] { new PoseImageFile(path, 0, 0), new PoseImageFile(path, 1, .04) },
                    models, null).LoadAsync("B", token);
                if (a.Frames.Count != frames.Length || b.Frames.Count != 2 || b.Frames.Any(f => f.ImageLandmarks.Count != 0))
                    throw new InvalidOperationException("VIDEO frame count or tracking session isolation check failed.");
                for (int i = 0; i < frames.Length; i++)
                    if (a.Frames[i].FrameNumber != frames[i].Number || a.Frames[i].TimestampSeconds != frames[i].Seconds)
                        throw new InvalidOperationException("VIDEO lost an input frame number or timestamp.");
                if (!string.IsNullOrEmpty(sequence))
                {
                    var detected = a.Frames.Where(f => f.ImageLandmarks.Count == 33).ToArray();
                    if (detected.Length < 2 || !detected.Skip(1).Any(frame =>
                        frame.ImageLandmarks.Zip(detected[0].ImageLandmarks, (p, first) =>
                            Math.Abs(p.X - first.X) + Math.Abs(p.Y - first.Y)).Any(delta => delta > .002)))
                        throw new InvalidOperationException("Supply at least two distinct frames with detected pose movement.");
                    Debug.Log("PITCH_ANALYZER_MEDIAPIPE_REAL_SEQUENCE_OK");
                    var benchmark = Enumerable.Range(0, 20).Select(i =>
                        new PoseImageFile(frames[i % frames.Length].Path, i, i / 30.0)).ToArray();
                    foreach (var model in new[] { PoseModel.Full, PoseModel.Lite })
                        await MeasureVideo(model, benchmark, models, token);
                }
                _ = new Engine().Analyze(a);
                await CheckCancellation(settings, frames, models);
                Debug.Log("PITCH_ANALYZER_MEDIAPIPE_BATCH_OK");
                exit = 0;
            }
            catch (Exception ex) { Debug.LogException(ex); }
            finally
            {
                if (blank) UnityEngine.Object.Destroy(blank);
                try { File.Delete(path); }
                catch (IOException ex) { Debug.LogWarning(ex.Message); }
                SessionState.SetBool(Pending, false);
                EditorApplication.Exit(exit);
            }
        }

        private static async Task MeasureVideo(PoseModel model, PoseImageFile[] frames,
            MediaPipeModelLoader models, CancellationToken token)
        {
            var performance = new PosePerformanceMonitor();
            performance.Reset();
            var settings = new MediaPipeConfiguration { Mode = PoseMode.Video, Model = model };
            var provider = new MediaPipePoseProvider(settings, frames, models, null,
                detected: (_, startup, inference) => performance.Record(startup, inference));
            var video = await provider.LoadAsync("benchmark", token);
            if (performance.Frames != frames.Length || !video.Frames.Any(f => f.ImageLandmarks.Count == 33))
                throw new InvalidOperationException($"The {model} benchmark lost input frames or failed to detect a pose.");
            performance.Finish();
            const double mib = 1048576;
            Debug.Log(FormattableString.Invariant(
                $"PITCH_ANALYZER_MEDIAPIPE_PERF {model} frames={performance.Frames} init_ms={performance.InitializerMs:F1} mean_ms={performance.MeanMs:F1} fps={performance.InferenceFps:F1} unity_mib={performance.UnityMemory / mib:F1} unity_delta_mib={performance.UnityMemoryDelta / mib:F1} working_set_mib={performance.WorkingSet / mib:F1} working_set_delta_mib={performance.WorkingSetDelta / mib:F1}"));
        }

        private static async Task CheckCancellation(MediaPipeConfiguration settings, PoseImageFile[] frames, MediaPipeModelLoader models)
        {
            using var cts = new CancellationTokenSource();
            var provider = new MediaPipePoseProvider(settings, frames, models, null, detected: (_, __, ___) => cts.Cancel());
            try { await provider.LoadAsync("cancel", cts.Token); }
            catch (OperationCanceledException) when (cts.IsCancellationRequested) { return; }
            throw new InvalidOperationException("VIDEO did not observe cancellation.");
        }

        private static void VerifyTimingGuard()
        {
            foreach (double time in new[] { .02, .01 })
            {
                try
                {
                    PoseFrameConverter.ValidateSequence(new[] { new PoseImageFile("", 0, .02), new PoseImageFile("", 1, time) });
                }
                catch (ArgumentException) { continue; }
                throw new InvalidOperationException("Expected duplicate or backward timestamp rejection.");
            }
        }
    }
}
