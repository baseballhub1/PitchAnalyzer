using System;
using System.Linq;
using PitchAnalyzer.Core.Models;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace PitchAnalyzer.Unity.Editor
{
    [InitializeOnLoad]
    public static class UnitySmokeTest
    {
        private const string Pending = "PitchAnalyzer.SmokeTest.Pending";
        private static AppController app;
        private static double deadline;
        private static int step;
        private static string consoleError;

        static UnitySmokeTest()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            Application.logMessageReceived += CaptureErrors;
        }

        public static void Run()
        {
            try
            {
                if (!Application.isBatchMode) throw new InvalidOperationException("Use validate-unity.ps1 for this smoke test.");
                const string pluginPath = "Assets/PitchAnalyzer/Plugins/PitchAnalyzer.Core.dll";
                if (!System.IO.File.Exists(pluginPath) ||
                    typeof(PoseVideo).Assembly.GetName().Name != "PitchAnalyzer.Core")
                    throw new InvalidOperationException("The synchronized Core DLL is unavailable to the Editor.");
                EditorSceneManager.OpenScene(MainSceneBuilder.ScenePath);
                SessionState.SetBool(Pending, true);
                EditorApplication.EnterPlaymode();
            }
            catch (Exception ex) { Finish(ex); }
        }

        private static void OnPlayMode(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) return;
            step = 0;
            deadline = EditorApplication.timeSinceStartup + 45;
            EditorApplication.update += Check;
        }

        private static void Check()
        {
            try
            {
                if (consoleError != null) throw new InvalidOperationException(consoleError);
                if (EditorApplication.timeSinceStartup > deadline)
                    throw new TimeoutException("The sample comparison did not complete.");

                if (step == 0)
                {
                    app = UnityEngine.Object.FindFirstObjectByType<AppController>();
                    if (!app || app.State != AppAnalysisState.Waiting || !app.SampleButton || !app.SampleButton.interactable) return;
                    app.SampleButton.onClick.Invoke();
                    if (app.State != AppAnalysisState.Running) throw new InvalidOperationException("Sample button is not connected.");
                    app.SampleButton.onClick.Invoke(); // Duplicate requests must not publish separate results.
                    var reset = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Single(b => b.name == "Reset");
                    reset.onClick.Invoke();
                    if (app.State != AppAnalysisState.Waiting || app.LastResult != null)
                        throw new InvalidOperationException("Reset did not cancel the active request.");
                    app.SampleButton.onClick.Invoke();
                    step++;
                    return;
                }

                if (app.State == AppAnalysisState.Failed) throw new InvalidOperationException(app.ErrorMessage);
                if (app.State != AppAnalysisState.Complete) return;
                var result = app.LastResult;
                if (result == null || result.A.Source != PoseDataSource.Synthetic || result.B.Source != PoseDataSource.Synthetic ||
                    result.Rows.Count != 9 || result.Rows.Any(r => !r.A.Success || !r.B.Success || !r.Difference.Success) ||
                    app.Table.DisplayedValue(Metric.TimeToEstimatedRelease, 0) != "0.65초" ||
                    app.Table.DisplayedValue(Metric.TimeToEstimatedRelease, 1) != "0.43초" ||
                    app.Table.DisplayedValue(Metric.MaxAnkleHeight, 2) != "+7.35%p")
                    throw new InvalidOperationException("Sample table values did not match the reference fixtures.");

                Canvas.ForceUpdateCanvases();
                var scaler = app.GetComponent<CanvasScaler>();
                var scroll = app.GetComponentInChildren<ScrollRect>();
                if (!scaler || scaler.referenceResolution != new Vector2(1080, 1920) ||
                    !scroll || !scroll.vertical || scroll.horizontal)
                    throw new InvalidOperationException("Portrait scaling or vertical scrolling is missing.");
                var viewport = scroll.viewport.rect;
                if (viewport.width > 0)
                {
                    var slots = scroll.content.Find("Video Slots");
                    var a = (RectTransform)slots.Find("Video A");
                    var b = (RectTransform)slots.Find("Video B");
                    if (a.rect.width <= 0 || b.rect.width <= 0 ||
                        a.localPosition.x + a.rect.xMax > b.localPosition.x + b.rect.xMin + .1f)
                        throw new InvalidOperationException("Video slots overlap.");
                }
                else Debug.LogWarning("Batch graphics surface unavailable. Verify geometry in Game view.");
                if (!app.GetComponent<StageSixReviewUI>() || !app.GetComponentInChildren<AngleTimelineGraphic>())
                    throw new InvalidOperationException("Stage 6 review panel or angle graph was not created.");
                var review = new PitchAnalyzer.Core.Presentation.ComparisonViewModel(result.A, result.B);
                if (review.Comparison.Rows.Count != Enum.GetValues(typeof(Metric)).Length ||
                    result.A.RawAngles.Count == 0 || result.A.Raw.Values.Any(v => v.Value.Quality == null))
                    throw new InvalidOperationException("Stage 6 measurements, quality or graph data missing.");
                Finish(null);
            }
            catch (Exception ex) { Finish(ex); }
        }

        private static void CaptureErrors(string message, string stack, LogType type)
        {
            if (SessionState.GetBool(Pending, false) &&
                (type == LogType.Error || type == LogType.Exception || type == LogType.Assert))
                consoleError = message;
        }

        private static void Finish(Exception failure)
        {
            EditorApplication.update -= Check;
            SessionState.SetBool(Pending, false);
            if (failure != null) Debug.LogException(failure);
            else Debug.Log("PITCH_ANALYZER_UNITY_SMOKE_OK: sample button, cancellation, comparison, and layout setup.");
            EditorApplication.Exit(failure == null ? 0 : 1);
        }
    }
}
