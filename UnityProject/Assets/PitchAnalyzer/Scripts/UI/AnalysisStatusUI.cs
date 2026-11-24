using UnityEngine;
using UnityEngine.UI;

namespace PitchAnalyzer.Unity
{
    public enum AppAnalysisState { Waiting, Running, Complete, Failed }

    public sealed class AnalysisStatusUI : MonoBehaviour
    {
        [SerializeField] private Text label;
        public bool IsConfigured => label;
        public void Configure(Text target) => label = target;

        public void Show(AppAnalysisState state, string message = null)
        {
            if (!label) return;
            string title = state == AppAnalysisState.Running ? "분석 중" :
                state == AppAnalysisState.Complete ? "분석 완료" :
                state == AppAnalysisState.Failed ? "분석 실패" : "분석 대기";
            label.text = string.IsNullOrEmpty(message) ? title : $"{title} · {message}";
        }
    }
}
