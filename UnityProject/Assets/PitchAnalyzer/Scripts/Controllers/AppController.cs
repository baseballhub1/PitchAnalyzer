using System;
using System.Threading;
using System.Threading.Tasks;
using PitchAnalyzer.Core.Models;
using UnityEngine;
using UnityEngine.UI;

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

        private CancellationTokenSource activeAnalysis;
        public AppAnalysisState State { get; private set; }
        public ComparisonResult LastResult { get; private set; }
        public ComparisonTableUI Table => table;
        public Button SampleButton => sampleButton;
        public string ErrorMessage { get; private set; }
        private bool Ready => slotA && slotB && sampleButton && comparisonButton &&
            status && status.IsConfigured && table && table.IsConfigured;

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

        private void Start() => ResetSession();

        public async void RunSamples()
        {
            if (activeAnalysis != null) return;
            if (!Ready) { Fail("화면 참조가 누락되었습니다. MainScene을 확인하세요."); return; }

            var request = new CancellationTokenSource();
            activeAnalysis = request;
            LastResult = null;
            table.Clear();
            SetState(AppAnalysisState.Running, "가상 데이터");
            try
            {
                await Task.Yield();
                request.Token.ThrowIfCancellationRequested();
                var controller = new AnalysisController();
                var provider = new SamplePoseProvider();
                var a = await controller.AnalyzeAsync(provider, SamplePoseProvider.SampleA, "A", Report, request.Token);
                var b = await controller.AnalyzeAsync(provider, SamplePoseProvider.SampleB, "B", Report, request.Token);
                if (activeAnalysis != request || !this) return;
                LastResult = new ComparisonController(table).CompareAndDisplay(a, b);
                SetState(AppAnalysisState.Complete, "가상 데이터");
            }
            catch (OperationCanceledException) when (request.IsCancellationRequested) { }
            catch (Exception ex)
            {
                if (activeAnalysis == request && this) Fail(ex.Message);
            }
            finally
            {
                if (activeAnalysis == request)
                {
                    activeAnalysis = null;
                    if (sampleButton) sampleButton.interactable = Ready;
                }
                request.Dispose();
            }

            void Report(string message)
            {
                if (activeAnalysis == request && this) SetState(AppAnalysisState.Running, message);
            }
        }

        public void ResetSession()
        {
            CancelCurrent();
            LastResult = null;
            if (slotA) slotA.Clear();
            if (slotB) slotB.Clear();
            if (comparisonButton) comparisonButton.interactable = false;
            if (table) table.Clear();
            if (sampleButton) sampleButton.interactable = Ready;
            if (Ready) SetState(AppAnalysisState.Waiting);
            else Fail("화면 참조가 누락되었습니다. MainScene을 확인하세요.");
        }

        private void OnDisable() => CancelCurrent();

        private void CancelCurrent()
        {
            var previous = activeAnalysis;
            activeAnalysis = null;
            previous?.Cancel();
        }

        private void Fail(string message)
        {
            SetState(AppAnalysisState.Failed, message);
            if (!status || !status.IsConfigured) Debug.LogWarning(message, this);
        }

        private void SetState(AppAnalysisState state, string message = null)
        {
            State = state;
            ErrorMessage = state == AppAnalysisState.Failed ? message : null;
            if (sampleButton) sampleButton.interactable = Ready && state != AppAnalysisState.Running && activeAnalysis == null;
            if (status) status.Show(state, message);
        }
    }
}
