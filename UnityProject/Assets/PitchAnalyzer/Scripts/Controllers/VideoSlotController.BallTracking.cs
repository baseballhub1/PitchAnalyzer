using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using PitchAnalyzer.Core.BallTracking;
using UnityEngine;

namespace PitchAnalyzer.Unity
{
    public sealed partial class VideoSlotController
    {
        private BallTrackDocument ballTrack;
        private BallAnalysis ballAnalysis;
        private BallTrackOverlay ballOverlay;
        private BallReleaseOptions ballReleaseOptions = new BallReleaseOptions();
        private bool ballsVisible = true;
        public BallAnalysis BallResult => ballAnalysis;
        public BallTrackDocument BallTrack => ballTrack;
        public event Action BallChanged;
        public int CurrentSourceFrameNumber => lastFrame >= 0 && video != null ? video.Frames[lastFrame].FrameNumber :
            hasFrame && displayed >= 0 ? (int)displayed : -1;

        public void LoadBallTrackingJson(string path)
        {
            if (busy || string.IsNullOrEmpty(SelectedPath)) throw new InvalidOperationException("먼저 MP4를 선택하고 현재 분석을 마치세요.");
            var document = BallTrackJson.Read(File.ReadAllText(path));
            string hash;
            using (var input = new FileStream(SelectedPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var algorithm = SHA256.Create()) hash = BitConverter.ToString(algorithm.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
            if (!string.Equals(hash, document.sourceVideoId, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("공 JSON과 선택한 MP4의 SHA-256이 다릅니다. 같은 원본을 사용하세요.");
            if (video != null && (document.width != video.Metadata.Width || document.height != video.Metadata.Height))
                throw new InvalidDataException("원본 영상 해상도가 일치하지 않습니다.");
            ballTrack = document;
            ballReleaseOptions = new BallReleaseOptions { alignmentConfirmed = true };
            if (!ballOverlay) ballOverlay = Layer<BallTrackOverlay>("Ball Trajectory", overlay.transform.parent);
            ReanalyzeBall();
        }

        public void ApplyBallCalibration(SpeedCalibration calibration, double captureScale, bool timingConfirmed, bool identityVerified)
        {
            if (busy || ballTrack == null) throw new InvalidOperationException("공 추적 JSON을 먼저 불러오세요.");
            if (double.IsNaN(captureScale) || double.IsInfinity(captureScale) || captureScale <= 0) throw new ArgumentException("촬영 시간 배율은 양수여야 합니다.");
            ballTrack.calibration = calibration;
            ballTrack.captureSecondsPerPlaybackSecond = captureScale;
            ballTrack.captureTimingConfirmed = timingConfirmed;
            ballTrack.ballIdentityVerified = identityVerified;
            ReanalyzeBall();
        }

        public void SetManualBallRelease(bool useCurrent)
        {
            if (busy || ballTrack == null) throw new InvalidOperationException("공 분석이 준비되지 않았습니다.");
            if (useCurrent && CurrentSourceFrameNumber < 0) throw new InvalidOperationException("현재 영상 프레임이 없습니다.");
            ballReleaseOptions.manualFrame = useCurrent ? CurrentSourceFrameNumber : (int?)null;
            ReanalyzeBall();
        }

        public bool SeekToBallRelease()
        {
            if (busy || seeking || video == null || ballAnalysis?.Release.frame == null) return false;
            int index = video.Frames.FindIndex(f => f.FrameNumber == ballAnalysis.Release.frame.Value);
            if (index < 0) return false;
            if (player.isPlaying) player.Pause();
            InspectFrame(index);
            return true;
        }
        public void SetBallVisible(bool visible) { ballsVisible = visible; if (ballOverlay) ballOverlay.gameObject.SetActive(visible); }

        private void ReanalyzeBall()
        {
            if (ballTrack == null) return;
            ballAnalysis = new BallAnalyzer().Analyze(ballTrack, video, analysis, ballReleaseOptions);
            UpdateBallOverlay();
            BallChanged?.Invoke();
        }
        private void ClearBallTracking()
        {
            ballTrack = null; ballAnalysis = null; ballReleaseOptions = new BallReleaseOptions();
            if (ballOverlay) ballOverlay.Show(null, -1, 0, false);
            BallChanged?.Invoke();
        }
        private void UpdateBallOverlay()
        {
            if (!ballOverlay) return;
            ballOverlay.gameObject.SetActive(ballsVisible);
            ballOverlay.Show(ballTrack, CurrentSourceFrameNumber, video?.Metadata.ClockwiseRotationToUprightDegrees ?? Rotation, Mirror);
        }
    }
}
