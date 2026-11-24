using UnityEngine;
using UnityEngine.UI;

namespace PitchAnalyzer.Unity
{
    public enum VideoSlotState { Empty, Selected, Ready }

    public sealed class VideoSlotController : MonoBehaviour
    {
        [SerializeField] private Text stateLabel;

        public string SelectedPath { get; private set; }
        public VideoSlotState State { get; private set; }
        public void Configure(Text label) => stateLabel = label;

        public void SelectPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) { Clear(); return; }
            SelectedPath = path;
            State = VideoSlotState.Selected;
            if (stateLabel) stateLabel.text = "영상 선택됨 · 재생 준비 중";
        }

        public void MarkPrepared(string preparedPath)
        {
            if (State != VideoSlotState.Selected || SelectedPath != preparedPath) return;
            State = VideoSlotState.Ready;
            if (stateLabel) stateLabel.text = "영상 준비 완료";
        }

        public void Clear()
        {
            SelectedPath = null;
            State = VideoSlotState.Empty;
            if (stateLabel) stateLabel.text = "영상 기능 준비 중";
        }
    }
}
