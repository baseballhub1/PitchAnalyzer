using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using PitchAnalyzer.Core.Models;
using PitchAnalyzer.Unity.Pose;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace PitchAnalyzer.Unity
{
    public enum VideoSlotState { Empty, Selected, Ready }

    public sealed partial class VideoSlotController : MonoBehaviour
    {
        private static readonly string[] PhaseLabels = { "투구 시작", "최대 레그킥", "앞발 착지", "릴리스 추정", "팔로스루", "동작 종료", "최대 발목 높이", "기준 신장 프레임" };
        [SerializeField] private Text stateLabel;
        private Text timeLabel, previewLabel;
        private Button upload, remove, play, stop, previous, next, hand, rotate, mirror, phase, mark, unmark, export;
        private OrientedVideoImage picture;
        private VideoPoseOverlay overlay;
        private AspectRatioFitter ratio;
        private VideoPlayer player;
        private PoseVideo video;
        private PitchAnalysis analysis;
        private int containerRotation, phaseIndex;
        private bool busy, seeking, saving;
        private readonly Dictionary<PitchingPhase, int> applied = new Dictionary<PitchingPhase, int>();
        private readonly Dictionary<PitchingPhase, int> edits = new Dictionary<PitchingPhase, int>();
        private int lastFrame = -1;
        private bool hasFrame;
        private double frameTime;
        private Texture2D inspectionTexture;
        private CancellationTokenSource inspection;
        private bool inspecting, restartOnPlay, playWhenReady;
        private long displayed = -1, pendingFrame = -1;

        public event Action InputChanged;
        public event Action ManualChanged;
        public string SelectedPath { get; private set; }
        public VideoSlotState State { get; private set; }
        public ThrowingHand Hand { get; private set; } = ThrowingHand.Right;
        public int Rotation { get; private set; }
        public bool Mirror { get; private set; }
        public int CurrentPoseIndex => lastFrame;
        public VideoPlayer Player => player;
        public Texture DisplayedTexture => picture.texture;
        public IReadOnlyDictionary<PitchingPhase, int> ManualFrames => edits;
        public void SetSkeletonVisible(bool visible) { if (overlay) overlay.gameObject.SetActive(visible); }
        public bool SeekToEvent(PitchingPhase selected, bool filtered)
        {
            if (busy || seeking || video == null || analysis == null) return false;
            var events = (filtered ? analysis.Filtered : analysis.Raw).Events;
            if (!events.TryGetValue(selected, out var value) || !value.FrameNumber.HasValue) return false;
            int index = video.Frames.FindIndex(f => f.FrameNumber == value.FrameNumber.Value);
            if (index < 0) return false;
            if (player.isPlaying) player.Pause();
            InspectFrame(index);
            return true;
        }
        public void Configure(Text label) => stateLabel = label;

        private void Awake()
        {
            upload = Bind("Upload", Pick);
            remove = Bind("Remove", Clear);
            play = Bind("Playback/Play", TogglePlayback);
            stop = Bind("Playback/Stop", StopPlayback);
            previous = Bind("Frame Step/Previous Frame", () => Step(-1));
            next = Bind("Frame Step/Next Frame", () => Step(1));
            timeLabel = transform.Find("Time").GetComponent<Text>();
            var surface = transform.Find("16x9 Preview/Preview Surface");
            ratio = surface.GetComponent<AspectRatioFitter>();
            previewLabel = surface.Find("Preview Label").GetComponent<Text>();
            picture = Layer<OrientedVideoImage>("Decoded Video", surface);
            var clip = picture.gameObject.AddComponent<RectMask2D>();
            overlay = Layer<VideoPoseOverlay>("Pose Skeleton", clip.transform);
            player = gameObject.AddComponent<VideoPlayer>();
            player.playOnAwake = false;
            player.renderMode = VideoRenderMode.APIOnly;
            player.source = VideoSource.Url;
            player.audioOutputMode = VideoAudioOutputMode.None;
            player.waitForFirstFrame = true;
            player.sendFrameReadyEvents = true;
            player.prepareCompleted += Prepared;
            player.errorReceived += PlaybackError;
            player.frameReady += (_, frame) => { if (!inspecting && !seeking) pendingFrame = frame; };

            hand = ExtraButton("Hand", "우투수", () =>
            {
                Hand = Hand == ThrowingHand.Right ? ThrowingHand.Left : ThrowingHand.Right;
                OnSettingsChanged();
            });
            rotate = ExtraButton("Rotation", "추가 회전 0°", () => { Rotation = (Rotation + 90) % 360; OnSettingsChanged(); });
            mirror = ExtraButton("Mirror", "좌우 반전 꺼짐", () => { Mirror = !Mirror; OnSettingsChanged(); });
            phase = ExtraButton("Measurement Phase", PhaseLabels[0], () => { phaseIndex = (phaseIndex + 1) % PhaseLabels.Length; Refresh(); });
            mark = ExtraButton("Set Measurement Frame", "현재 프레임 지정", () => SetManualFrame((PitchingPhase)phaseIndex, lastFrame));
            unmark = ExtraButton("Clear Measurement Frame", "자동 프레임 복원", () => SetManualFrame((PitchingPhase)phaseIndex, null));
            export = ExtraButton("Export Landmarks", "관절 JSON 저장", Export);
            SetupCalibration();
            Clear();
        }

        private static T Layer<T>(string name, Transform parent) where T : Graphic
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
            obj.transform.SetParent(parent, false);
            var rect = (RectTransform)obj.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var layer = obj.AddComponent<T>();
            layer.raycastTarget = false;
            return layer;
        }

        private Button Bind(string path, Action action)
        {
            var button = transform.Find(path).GetComponent<Button>();
            button.onClick.AddListener(() => action());
            return button;
        }

        private Button ExtraButton(string name, string label, Action action)
        {
            var button = Instantiate(remove, transform);
            button.name = name;
            button.onClick.RemoveAllListeners();
            button.GetComponentInChildren<Text>().text = label;
            button.onClick.AddListener(() => action());
            return button;
        }

        private void Pick()
        {
            try
            {
                var path = WindowsVideoPicker.Pick();
                if (!string.IsNullOrEmpty(path)) SelectPath(path);
            }
            catch (Exception e) { stateLabel.text = e.Message; }
        }

        public void SelectPath(string path)
        {
            if (busy) return;
            if (string.IsNullOrWhiteSpace(path)) { Clear(); return; }
            path = Path.GetFullPath(path);
            if (!File.Exists(path) || !string.Equals(Path.GetExtension(path), ".mp4", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("존재하는 MP4 파일을 선택하세요.");

            player.Stop();
            ResetAnalysis();
            ResetCalibration();
            SelectedPath = path;
            State = VideoSlotState.Selected;
            stateLabel.text = Path.GetFileName(path) + " · 재생 준비 중";
            player.url = new Uri(path).AbsoluteUri;
            player.Prepare();
            InputChanged?.Invoke();
            Refresh();
        }

        private void Prepared(VideoPlayer sender)
        {
            if (SelectedPath == null) return;
            State = VideoSlotState.Ready;
            stateLabel.text = Path.GetFileName(SelectedPath);
            UpdatePicture();
            Refresh();
        }

        private void PlaybackError(VideoPlayer _, string error)
        {
            // FFmpeg analysis can still run for MP4 codecs unavailable to Windows playback.
            State = VideoSlotState.Selected;
            stateLabel.text = "재생 오류 · " + error;
            hasFrame = false;
            seeking = false;
            overlay.Show(null, 0, false);
            Refresh();
        }

        public void Clear()
        {
            if (!player) return;
            player.Stop();
            player.url = "";
            SelectedPath = null;
            State = VideoSlotState.Empty;
            Hand = ThrowingHand.Right;
            Rotation = phaseIndex = 0;
            Mirror = false;
            ResetCalibration();
            ResetAnalysis();
            stateLabel.text = "MP4 파일을 선택하세요.";
            InputChanged?.Invoke();
            Refresh();
        }

        private void OnSettingsChanged()
        {
            ResetCalibration();
            ResetAnalysis(keepPicture: true);
            InputChanged?.Invoke();
            Refresh();
        }

        private void ResetAnalysis(bool keepPicture = false)
        {
            ClearBallTracking();
            CancelInspection();
            video = null;
            analysis = null;
            containerRotation = 0;
            lastFrame = -1;
            edits.Clear();
            applied.Clear();
            if (!keepPicture)
            {
                picture.texture = null;
                picture.enabled = false;
                previewLabel.gameObject.SetActive(true);
                ratio.aspectRatio = 16f / 9;
                timeLabel.text = "재생 시간 —";
                seeking = hasFrame = restartOnPlay = playWhenReady = false;
                pendingFrame = displayed = -1;
            }
            else if (State == VideoSlotState.Ready) UpdatePicture();
            overlay.Show(null, 0, false);
        }

        public void SetAnalysis(PoseVideo value, PitchAnalysis measurements, int sourceRotation)
        {
            if (value == null) { edits.Clear(); CancelInspection(); }
            applied.Clear();
            foreach (var item in edits) applied.Add(item.Key, item.Value);
            video = value;
            analysis = measurements;
            ReanalyzeBall();
            containerRotation = sourceRotation;
            if (State == VideoSlotState.Ready && !inspecting) UpdatePicture();
            ShowAtTime();
            Refresh();
        }

        public void UndoUnappliedEdits()
        {
            edits.Clear();
            foreach (var item in applied) edits.Add(item.Key, item.Value);
            Refresh();
        }

        private async void Export()
        {
            if (saving || video == null) return;
            var snapshot = video;
            try
            {
                string path = WindowsVideoPicker.Pick(save: true);
                if (string.IsNullOrEmpty(path)) return;
                saving = true;
                Refresh();
                await System.Threading.Tasks.Task.Run(() => PoseDetectionTest.Save(path, snapshot, false));
                if (this && video == snapshot) stateLabel.text = "관절 JSON 저장 완료";
            }
            catch (Exception ex) { if (this) stateLabel.text = "저장 오류 · " + ex.Message; }
            finally
            {
                saving = false;
                if (this) Refresh();
            }
        }

        public void SetBusy(bool value)
        {
            busy = value;
            Refresh();
        }

        public void SetManualFrame(PitchingPhase selectedPhase, int? frame)
        {
            if (!busy && video != null && (!frame.HasValue || frame >= 0 && frame < video.Frames.Count))
            {
                if (selectedPhase == PitchingPhase.StandingReference) top = ground = null;
                if (frame.HasValue) edits[selectedPhase] = video.Frames[frame.Value].FrameNumber;
                else edits.Remove(selectedPhase);
                ManualChanged?.Invoke();
                Refresh();
            }
        }

        private void TogglePlayback()
        {
            if (!player.isPrepared || seeking) return;
            if (player.isPlaying) player.Pause();
            else
            {
                if (inspecting)
                {
                    inspecting = false;
                    hasFrame = false;
                    UpdatePicture();
                    ShowAtTime();
                }
                if (restartOnPlay)
                {
                    restartOnPlay = false;
                    playWhenReady = true;
                    State = VideoSlotState.Selected;
                    player.Stop();
                    player.Prepare();
                }
                else player.Play();
            }
            Refresh();
        }

        private void StopPlayback()
        {
            if (!player.isPrepared || seeking) return;
            if (player.isPlaying) player.Pause();
            restartOnPlay = true;
            if (video != null) InspectFrame(0);
            else
            {
                hasFrame = false;
                displayed = pendingFrame = -1;
                picture.enabled = false;
                previewLabel.gameObject.SetActive(true);
                timeLabel.text = "재생 시간 —";
                Refresh();
            }
        }

        private void Step(int delta)
        {
            if (video == null || seeking) return;
            int target = Mathf.Clamp(lastFrame + delta, 0, video.Frames.Count - 1);
            if (target == lastFrame) return;
            if (player.isPlaying) player.Pause();
            InspectFrame(target);
        }

        private async void InspectFrame(int index)
        {
            var track = video;
            var request = new CancellationTokenSource();
            inspection = request;
            seeking = true;
            Refresh();
            try
            {
                int width = track.Metadata.Width;
                int height = track.Metadata.Height;
                byte[] data = await FfmpegVideoSource.ReadPreviewAsync(SelectedPath, track.Frames[index].FrameNumber,
                    width, height, request.Token);
                if (!this || inspection != request) return;
                if (!inspectionTexture) inspectionTexture = new Texture2D(width, height, TextureFormat.RGBA32, false);
                else if (inspectionTexture.width != width || inspectionTexture.height != height)
                    inspectionTexture.Reinitialize(width, height);
                inspectionTexture.LoadRawTextureData(data);
                inspectionTexture.Apply(false, false);
                inspecting = hasFrame = true;
                displayed = index;
                pendingFrame = -1;
                ConfigurePicture(inspectionTexture, track.Metadata.ClockwiseRotationToUprightDegrees, 1);
            }
            catch (OperationCanceledException) when (request.IsCancellationRequested) { }
            catch (Exception ex)
            {
                if (this && inspection == request) stateLabel.text = "프레임 읽기 오류 · " + ex.Message;
            }
            finally
            {
                if (this && inspection == request)
                {
                    inspection = null;
                    seeking = false;
                    ShowAtTime();
                    Refresh();
                }
                request.Dispose();
            }
        }

        private void CancelInspection()
        {
            var request = inspection;
            inspection = null;
            request?.Cancel();
            seeking = inspecting = false;
            if (inspectionTexture) Destroy(inspectionTexture);
            inspectionTexture = null;
        }

        private void OnDestroy() => CancelInspection();

        private void LateUpdate()
        {
            if (State != VideoSlotState.Ready) return;
            if (playWhenReady)
            {
                playWhenReady = false;
                player.Play();
                Refresh();
            }
            if (pendingFrame < 0 || inspecting || seeking) return;
            bool refresh = !hasFrame;
            displayed = pendingFrame;
            pendingFrame = -1;
            frameTime = player.time;
            hasFrame = true;
            if (picture.texture != player.texture) UpdatePicture();
            ShowAtTime();
            if (refresh) Refresh();
        }

        private void UpdatePicture()
        {
            if (!player.texture) return;
            var metadata = video?.Metadata;
            int clockwise = metadata?.ClockwiseRotationToUprightDegrees ?? Rotation;
            // Some Windows decoders apply the MP4 quarter-turn themselves.
            bool alreadyTurned = (containerRotation == 90 || containerRotation == 270) && metadata != null &&
                metadata.Width != metadata.Height && player.texture.width == metadata.Height && player.texture.height == metadata.Width;
            int textureRotation = (clockwise - (alreadyTurned ? containerRotation : 0) + 360) % 360;
            float pixelAspect = player.pixelAspectRatioDenominator > 0 && player.pixelAspectRatioNumerator > 0
                ? (float)player.pixelAspectRatioNumerator / player.pixelAspectRatioDenominator : 1;
            ConfigurePicture(player.texture, textureRotation, pixelAspect);
        }

        private void ConfigurePicture(Texture texture, int clockwise, float pixelAspect)
        {
            picture.enabled = true;
            picture.texture = texture;
            previewLabel.gameObject.SetActive(false);
            bool swapped = clockwise == 90 || clockwise == 270;
            float aspect = texture.width * pixelAspect / texture.height;
            ratio.aspectRatio = swapped ? 1 / aspect : aspect;
            picture.Rotation = clockwise;
            picture.Mirror = Mirror;
            picture.SetVerticesDirty();
        }
        private void ShowAtTime()
        {
            lastFrame = video != null && hasFrame && !seeking
                ? displayed >= 0 && displayed < video.Frames.Count ? (int)displayed : -1
                : -1;
            var metadata = video?.Metadata;
            overlay.Show(lastFrame >= 0 ? video.Frames[lastFrame] : null, metadata?.ClockwiseRotationToUprightDegrees ?? 0, Mirror);
            UpdateBallOverlay();
            UpdateDashboardAngles();
            if (hasFrame)
            {
                double seconds = lastFrame < 0 ? frameTime :
                    video.Frames[lastFrame].TimestampSeconds.Value - video.Frames[0].TimestampSeconds.Value;
                timeLabel.text = lastFrame < 0 ? $"{seconds:F3}초" : $"{seconds:F3}초 · {video.Frames[lastFrame].FrameNumber}번";
            }
        }

        private void Refresh()
        {
            if (!phase) return;
            RefreshCalibration();
            upload.interactable = !busy;
            remove.interactable = !busy && SelectedPath != null;
            bool playingAvailable = State == VideoSlotState.Ready;
            play.interactable = playingAvailable && !seeking;
            stop.interactable = playingAvailable && !seeking;
            previous.interactable = next.interactable = video != null && !seeking;
            play.GetComponentInChildren<Text>().text = player.isPlaying ? "일시 정지" : inspecting && !restartOnPlay ? "원래 위치 재생" : "재생";
            hand.interactable = rotate.interactable = mirror.interactable = !busy && SelectedPath != null;
            hand.GetComponentInChildren<Text>().text = Hand == ThrowingHand.Left ? "좌투수" : "우투수";
            rotate.GetComponentInChildren<Text>().text = $"추가 회전 {Rotation}°";
            mirror.GetComponentInChildren<Text>().text = Mirror ? "좌우 반전 켜짐" : "좌우 반전 꺼짐";
            var selected = (PitchingPhase)phaseIndex;
            phase.interactable = !busy && video != null;
            export.interactable = phase.interactable && !saving;
            mark.interactable = phase.interactable && lastFrame >= 0;
            unmark.interactable = phase.interactable && edits.ContainsKey(selected);
            string label = PhaseLabels[phaseIndex];
            if (analysis != null && analysis.Raw.Events.TryGetValue(selected, out var result) && result.FrameNumber.HasValue)
                label += result.IsManual ? $" · 지정 {result.FrameNumber}" : $" · {result.FrameNumber}번";
            phase.GetComponentInChildren<Text>().text = label;
        }
    }
}
