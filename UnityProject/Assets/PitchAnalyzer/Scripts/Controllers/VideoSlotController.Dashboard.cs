using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace PitchAnalyzer.Unity
{
    public sealed partial class VideoSlotController
    {
        private bool showAngles;
        private Text angleLabel;
        public bool CanDashboardPlay => !busy && !seeking && player && player.isPrepared && State == VideoSlotState.Ready;
        public bool BallAlignmentConfirmed => ballReleaseOptions.alignmentConfirmed;
        public void DashboardPlay(bool playing, float rate = 1)
        {
            if (!CanDashboardPlay) return;
            if (playing && (!player.canSetPlaybackSpeed || rate <= 0)) return;
            if (player.canSetPlaybackSpeed) player.playbackSpeed = rate;
            if (playing != player.isPlaying) TogglePlayback();
        }
        public bool DashboardSeekFrame(int number)
        {
            if (busy || seeking || video == null || SelectedPath == null) return false;
            int index = video.Frames.FindIndex(f => f.FrameNumber == number);
            if (index < 0) return false;
            player.Pause(); InspectFrame(index); return true;
        }
        public void DashboardStep(int delta) => Step(delta);
        public void SetDashboardZoom(float value)
        {
            // Skeleton and ball layers are children of the same image and scale together.
            if (picture) picture.rectTransform.localScale = Vector3.one * Mathf.Clamp(value, 1, 3);
        }
        public void SetDashboardBallLayers(bool position, bool trail)
        {
            SetBallVisible(position || trail);
            if (ballOverlay) ballOverlay.SetLayers(position, trail);
        }
        public void SetAnglesVisible(bool visible)
        {
            showAngles = visible;
            if (!angleLabel)
            {
                var obj = new GameObject("Current Joint Angles", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text), typeof(LayoutElement));
                obj.transform.SetParent(transform, false); obj.GetComponent<LayoutElement>().preferredHeight = 65;
                angleLabel = obj.GetComponent<Text>(); angleLabel.font = stateLabel.font; angleLabel.fontSize = 22; angleLabel.color = Color.white;
            }
            angleLabel.gameObject.SetActive(visible); UpdateDashboardAngles();
        }
        private void UpdateDashboardAngles()
        {
            if (!showAngles || !angleLabel) return;
            var sample = analysis?.RawAngles.FirstOrDefault(s => s.FrameNumber == CurrentSourceFrameNumber);
            angleLabel.text = sample == null ? "현재 프레임 각도 측정 불가" :
                "팔꿈치 " + (sample.Elbow.Value?.ToString("F1") ?? "측정 불가") + "° · 무릎 " + (sample.Knee.Value?.ToString("F1") ?? "측정 불가") + "°";
        }
    }
}
