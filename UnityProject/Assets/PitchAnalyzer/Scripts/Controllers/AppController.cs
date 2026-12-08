using System;
using System.Threading;
using System.Threading.Tasks;
using PitchAnalyzer.Core.Models;
using PitchAnalyzer.Unity.Pose;
using UnityEngine;
using UnityEngine.UI;
using Engine = PitchAnalyzer.Core.Analysis.PitchAnalyzer;

namespace PitchAnalyzer.Unity
{
    public sealed class AppController : MonoBehaviour
    {
        [SerializeField] private VideoSlotController slotA;
        [SerializeField] private VideoSlotController slotB;
        [SerializeField] private Button sampleButton;
        [SerializeField] private Button comparisonButton;
        [SerializeField] private AnalysisStatusUI status;
        [SerializeField] private ComparisonTableUI table;

        private readonly MediaPipeModelLoader models = new MediaPipeModelLoader();
        private CancellationTokenSource activeAnalysis;
        private Button modelButton, cancelButton;
        private PoseModel model = PoseModel.Full;
        private PoseVideo clipA, clipB;
        public PoseVideo VideoA => clipA;
        public PoseVideo VideoB => clipB;
        private int rotationA, rotationB;
        public AppAnalysisState State { get; private set; }
        public ComparisonResult LastResult { get; private set; }
        public ComparisonTableUI Table => table;
        public Button SampleButton => sampleButton;
        public string ErrorMessage { get; private set; }
        private bool Ready => slotA && slotB && sampleButton && comparisonButton &&
            status && status.IsConfigured && table && table.IsConfigured;
        private bool BothSelected => slotA.SelectedPath != null && slotB.SelectedPath != null;

        public void Configure(VideoSlotController a, VideoSlotController b, Button sample, Button comparison,
            AnalysisStatusUI analysisStatus, ComparisonTableUI results)
        {
            slotA = a;
            slotB = b;
            sampleButton = sample;
            comparisonButton = comparison;
            status = analysisStatus;
            table = results;
        }

        private void Start()
        {
            if (Ready)
            {
                gameObject.AddComponent<StageSixReviewUI>().Configure(this, slotA, slotB, table.transform);
                gameObject.AddComponent<BallTrackingPanel>().Configure(slotA, slotB, table.transform);
                if (!GetComponent<DashboardUI>()) gameObject.AddComponent<DashboardUI>();
                GetComponent<DashboardUI>().Configure(this, slotA, slotB, table.transform);
                comparisonButton.onClick.AddListener(RunVideos);
                modelButton = ActionButton("Pose Model", "모델 · Full", () =>
                {
                    model = model == PoseModel.Full ? PoseModel.Lite : PoseModel.Full;
                    modelButton.GetComponentInChildren<Text>().text = "모델 · " + model;
                    InputsChanged();
                });
                modelButton.transform.SetSiblingIndex(comparisonButton.transform.parent.GetSiblingIndex());
                cancelButton = ActionButton("Cancel Analysis", "분석 취소", () => activeAnalysis?.Cancel());
                slotA.InputChanged += InputsChanged;
                slotB.InputChanged += InputsChanged;
                slotA.ManualChanged += Recalculate;
                slotB.ManualChanged += Recalculate;
            }
            ResetSession();
        }

        private Button ActionButton(string name, string label, UnityEngine.Events.UnityAction action)
        {
            var button = Instantiate(comparisonButton, comparisonButton.transform.parent.parent);
            button.name = name;
            button.transform.SetSiblingIndex(comparisonButton.transform.parent.GetSiblingIndex() + 1);
            button.onClick.RemoveAllListeners();
            button.GetComponentInChildren<Text>().text = label;
            button.onClick.AddListener(action);
            return button;
        }

        public async void RunSamples()
        {
            await Run(async (report, token) =>
            {
                await Task.Yield();
                token.ThrowIfCancellationRequested();
                var provider = new SamplePoseProvider();
                var va = await provider.LoadAsync(SamplePoseProvider.SampleA, token);
                var vb = await provider.LoadAsync(SamplePoseProvider.SampleB, token);
                var result = await Analyze(va, vb, null, null, token);
                return (result.A, result.B, "가상 데이터", (Action)(() => { clipA = va; clipB = vb; }));
            }, "가상 데이터");
        }

        public async void RunVideos()
        {
            if (!Ready || !BothSelected) return;
            await Run(async (report, token) =>
            {
                var a = await ReadVideo(slotA, "A", report, token);
                var b = await ReadVideo(slotB, "B", report, token);
                slotA.ApplyCalibration(a.Video);
                slotB.ApplyCalibration(b.Video);
                var results = await Analyze(a.Video, b.Video, null, null, token);
                return (results.A, results.B, a.Summary + " · " + b.Summary, (Action)(() =>
                {
                    clipA = a.Video;
                    clipB = b.Video;
                    rotationA = a.Rotation;
                    rotationB = b.Rotation;
                    UpdateSlots(results.A, results.B);
                }));
            }, "실제 MP4 분석");
        }

        private async Task<(PoseVideo Video, int Rotation, string Summary)> ReadVideo(VideoSlotController slot,
            string name, Action<string> report, CancellationToken token)
        {
            report($"{name} · FFprobe로 원본 프레임과 시간 확인 중");
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var config = new MediaPipeConfiguration
            {
                Mode = PoseMode.Video, Model = model, ThrowingHand = slot.Hand, Rotation = slot.Rotation, Mirror = slot.Mirror,
                AnalysisRegion = slot.PitcherRegion
            };
            var source = new FfmpegVideoSource(config, models);
            var adapter = new PoseProviderAdapter(source, new Progress<PoseReadProgress>(value =>
            {
                if (value.FramesRead == 1 || value.FramesRead % 5 == 0 || value.FramesRead == source.SourceFrames)
                    report($"{name} · {value.FramesRead}/{source.SourceFrames} 프레임");
            }));
            var clip = await adapter.LoadAsync(slot.SelectedPath, token);
            string summary = $"{name} {source.DetectedFrames}/{source.AnalyzedFrames} 검출 · {watch.Elapsed.TotalSeconds:F1}초";
            return (clip, source.ContainerRotation, summary);
        }

        private async void Recalculate()
        {
            if (clipA == null || clipB == null) return;
            await Run(async (_, token) =>
            {
                slotA.ApplyCalibration(clipA);
                slotB.ApplyCalibration(clipB);
                var results = await Analyze(clipA, clipB, Snapshot(slotA), Snapshot(slotB), token);
                return (results.A, results.B, "실제 MP4 · 측정 프레임 갱신", (Action)(() => UpdateSlots(results.A, results.B)));
            }, "측정 프레임 다시 계산", keepClips: true, rollback: () =>
            {
                slotA.UndoUnappliedEdits();
                slotB.UndoUnappliedEdits();
            });
        }

        private static System.Collections.Generic.Dictionary<PitchingPhase, int> Snapshot(VideoSlotController slot)
        {
            var copy = new System.Collections.Generic.Dictionary<PitchingPhase, int>();
            foreach (var entry in slot.ManualFrames) copy.Add(entry.Key, entry.Value);
            return copy;
        }

        private static Task<(PitchAnalysis A, PitchAnalysis B)> Analyze(PoseVideo a, PoseVideo b,
            System.Collections.Generic.IReadOnlyDictionary<PitchingPhase, int> framesA,
            System.Collections.Generic.IReadOnlyDictionary<PitchingPhase, int> framesB, CancellationToken token)
        {
            return Task.Run(() =>
            {
                var engine = new Engine();
                var result = engine.Analyze(a, framesA);
                token.ThrowIfCancellationRequested();
                return (result, engine.Analyze(b, framesB));
            }, token);
        }

        private void UpdateSlots(PitchAnalysis a, PitchAnalysis b)
        {
            slotA.SetAnalysis(clipA, a, rotationA);
            slotB.SetAnalysis(clipB, b, rotationB);
        }

        private async Task Run(Func<Action<string>, CancellationToken, Task<(PitchAnalysis A, PitchAnalysis B,
            string Summary, Action Publish)>> work, string message, bool keepClips = false, Action rollback = null)
        {
            if (activeAnalysis != null) return;
            if (!Ready) { SetState(AppAnalysisState.Failed, "메인 씬의 UI 연결을 확인하세요."); return; }

            var request = new CancellationTokenSource();
            activeAnalysis = request;
            if (!keepClips) ClearResults();
            SetState(AppAnalysisState.Running, message);
            Refresh();
            try
            {
                var result = await work(Report, request.Token);
                request.Token.ThrowIfCancellationRequested();
                if (!Current()) return;
                result.Publish?.Invoke();
                LastResult = new ComparisonController(table).CompareAndDisplay(result.A, result.B);
                SetState(AppAnalysisState.Complete, result.Summary);
            }
            catch (OperationCanceledException) when (request.IsCancellationRequested)
            {
                if (Current()) { rollback?.Invoke(); SetState(AppAnalysisState.Waiting, "분석을 취소했습니다."); }
            }
            catch (Exception ex)
            {
                if (Current()) { rollback?.Invoke(); SetState(AppAnalysisState.Failed, ex.Message); }
            }
            finally
            {
                if (Current())
                {
                    activeAnalysis = null;
                    Refresh();
                }
                request.Dispose();
            }

            bool Current() => this && activeAnalysis == request;
            void Report(string value)
            {
                if (Current() && !request.IsCancellationRequested && State == AppAnalysisState.Running)
                    SetState(AppAnalysisState.Running, value);
            }
        }

        private void ClearResults()
        {
            LastResult = null;
            clipA = clipB = null;
            if (slotA) slotA.SetAnalysis(null, null, 0);
            if (slotB) slotB.SetAnalysis(null, null, 0);
            if (table) table.Clear();
        }

        private void InputsChanged()
        {
            ClearResults();
            SetState(AppAnalysisState.Waiting);
            Refresh();
        }

        public void ResetSession()
        {
            CancelCurrent();
            if (slotA) slotA.Clear();
            if (slotB) slotB.Clear();
            InputsChanged();
        }

        private void OnDisable() => CancelCurrent();

        private void CancelCurrent()
        {
            var previous = activeAnalysis;
            activeAnalysis = null;
            previous?.Cancel();
        }

        private void Refresh()
        {
            if (!Ready) return;
            bool busy = activeAnalysis != null;
            sampleButton.interactable = modelButton.interactable = !busy;
            comparisonButton.interactable = !busy && BothSelected;
            cancelButton.interactable = busy;
            slotA.SetBusy(busy);
            slotB.SetBusy(busy);
        }

        private void SetState(AppAnalysisState state, string message = null)
        {
            State = state;
            ErrorMessage = state == AppAnalysisState.Failed ? message : null;
            if (status) status.Show(state, message);
        }
    }
}
