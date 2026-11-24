using System;
using System.Collections.Generic;
using System.Globalization;
using PitchAnalyzer.Core.Models;
using PitchAnalyzer.Unity.Pose;
using UnityEngine;
using UnityEngine.UI;

namespace PitchAnalyzer.Unity
{
    public sealed partial class VideoSlotController
    {
        private enum PointEdit { Region, Stature, Joint }
        private static readonly LandmarkType[] EditableJoints =
        {
            LandmarkType.RightWrist, LandmarkType.LeftWrist, LandmarkType.RightElbow, LandmarkType.LeftElbow,
            LandmarkType.RightShoulder, LandmarkType.LeftShoulder, LandmarkType.RightHip, LandmarkType.LeftHip,
            LandmarkType.RightKnee, LandmarkType.LeftKnee, LandmarkType.RightAnkle, LandmarkType.LeftAnkle,
            LandmarkType.RightHeel, LandmarkType.LeftHeel, LandmarkType.RightFootIndex, LandmarkType.LeftFootIndex
        };
        private readonly Dictionary<(int frame, LandmarkType joint), (double x, double y)> corrections =
            new Dictionary<(int, LandmarkType), (double, double)>();
        private Button advancedButton, editMode, editPoints, jointChoice, clearCalibration, camera, exportCorrections;
        private InputField slowMotion;
        private PointEdit pointEdit;
        private int jointChoiceIndex, editFrame;
        private bool picking, cameraWarning, advanced;
        private Vector2? firstPoint;
        private (double, double, double, double)? region;
        private double? top, ground;
        private double? captureRate;

        private void SetupCalibration()
        {
            advancedButton = ExtraButton("Toggle Measurement Tools", "측정 도구 열기", () =>
            {
                advanced = !advanced;
                if (!advanced) EndPick();
                RefreshCalibration();
            });
            editMode = ExtraButton("Point Edit Mode", "", () =>
            {
                EndPick();
                pointEdit = (PointEdit)(((int)pointEdit + 1) % 3);
                RefreshCalibration();
            });
            jointChoice = ExtraButton("Joint Choice", "", () =>
            {
                jointChoiceIndex = (jointChoiceIndex + 1) % EditableJoints.Length;
                RefreshCalibration();
            });
            editPoints = ExtraButton("Edit Points", "영상에서 점 지정", BeginPick);
            clearCalibration = ExtraButton("Clear Calibration", "기준점·영역·관절 복원", () =>
            {
                EndPick();
                region = null;
                top = ground = null;
                corrections.Clear();
                edits.Remove(PitchingPhase.StandingReference);
                ManualChanged?.Invoke();
            });
            camera = ExtraButton("Camera Movement", "", () =>
            {
                cameraWarning = !cameraWarning;
                RefreshCalibration();
                ManualChanged?.Invoke();
            });
            exportCorrections = ExtraButton("Export Pose Corrections", "보정 좌표 JSON 저장", SaveCorrections);
            var label = remove.GetComponentInChildren<Text>();
            var field = new GameObject("Slow Motion Factor", typeof(RectTransform), typeof(Image), typeof(InputField), typeof(LayoutElement));
            field.transform.SetParent(transform, false);
            field.GetComponent<LayoutElement>().minHeight = 65;
            var text = new GameObject("Value", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(field.transform, false);
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = new Vector2(10, 0);
            text.rectTransform.offsetMax = new Vector2(-10, 0);
            text.font = label.font;
            text.fontSize = 24;
            text.alignment = TextAnchor.MiddleLeft;
            text.color = Color.white;
            text.supportRichText = false;
            var hint = Instantiate(text, field.transform);
            hint.text = "슬로모션 배율";
            hint.color = new Color(.65f, .73f, .83f);
            slowMotion = field.GetComponent<InputField>();
            field.GetComponent<Image>().color = new Color(.12f, .19f, .30f);
            slowMotion.targetGraphic = field.GetComponent<Image>();
            slowMotion.textComponent = text;
            slowMotion.placeholder = hint;
            slowMotion.onEndEdit.AddListener(SetSlowMotion);
            picture.PickPoint = Pick;
        }

        private void SetSlowMotion(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) captureRate = null;
            else if (double.TryParse(value.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out var rate) && rate >= 1 && rate <= 1000) captureRate = rate;
            else
            {
                slowMotion.SetTextWithoutNotify(captureRate?.ToString(CultureInfo.InvariantCulture) ?? "");
                stateLabel.text = "슬로모션 배율은 1~1000입니다. 모르면 비워 두세요.";
                return;
            }
            ManualChanged?.Invoke();
        }

        private void BeginPick()
        {
            if (picking) { EndPick(); RefreshCalibration(); return; }
            if (video == null || lastFrame < 0) return;
            if (player.isPlaying) player.Pause();
            picking = true;
            firstPoint = null;
            editFrame = video.Frames[lastFrame].FrameNumber;
            picture.raycastTarget = true;
            stateLabel.text = pointEdit == PointEdit.Region ? "영상에서 분석 영역의 두 모서리를 찍으세요." :
                pointEdit == PointEdit.Stature ? "정수리, 지면 순서로 영상에 표시하세요." : "영상에서 관절 위치를 찍으세요.";
            RefreshCalibration();
        }

        private void Pick(Vector2 point)
        {
            if (!picking || video == null || busy) return;
            if (pointEdit != PointEdit.Joint && !firstPoint.HasValue) { firstPoint = point; return; }
            if (pointEdit == PointEdit.Region)
            {
                var a = firstPoint.Value;
                if (Mathf.Abs(a.x - point.x) < .04f || Mathf.Abs(a.y - point.y) < .04f)
                { stateLabel.text = "분석 영역이 너무 작습니다."; EndPick(); RefreshCalibration(); return; }
                region = (Mathf.Min(a.x, point.x), Mathf.Min(a.y, point.y), Mathf.Max(a.x, point.x), Mathf.Max(a.y, point.y));
            }
            else if (pointEdit == PointEdit.Stature)
            {
                if (point.y <= firstPoint.Value.y)
                { stateLabel.text = "지면은 정수리 아래에 표시하세요."; EndPick(); RefreshCalibration(); return; }
                top = firstPoint.Value.y;
                ground = point.y;
                edits[PitchingPhase.StandingReference] = editFrame;
            }
            else
            {
                var meta = video.Metadata;
                if (meta.HorizontallyMirroredAfterRotation) point.x = 1 - point.x;
                var raw = PoseSkeletonRenderer.Orient(point.x, point.y, (360 - meta.ClockwiseRotationToUprightDegrees) % 360, false);
                corrections[(editFrame, EditableJoints[jointChoiceIndex])] = (raw.x, raw.y);
            }
            EndPick();
            stateLabel.text = "측정 기준을 갱신했습니다.";
            ManualChanged?.Invoke();
            RefreshCalibration();
        }

        private void EndPick()
        {
            picking = false;
            firstPoint = null;
            if (picture) picture.raycastTarget = false;
        }

        private void ResetCalibration()
        {
            EndPick();
            region = null;
            top = ground = captureRate = null;
            cameraWarning = false;
            corrections.Clear();
            if (slowMotion) slowMotion.SetTextWithoutNotify("");
        }

        private void RefreshCalibration()
        {
            if (!editMode) return;
            editMode.GetComponentInChildren<Text>().text = pointEdit == PointEdit.Region ? "점 도구 · 투수 영역" :
                pointEdit == PointEdit.Stature ? "점 도구 · 기준 신장" : "점 도구 · 관절 수정";
            editPoints.GetComponentInChildren<Text>().text = picking ? "점 지정 취소" : "영상에서 점 지정";
            jointChoice.GetComponentInChildren<Text>().text = EditableJoints[jointChoiceIndex].ToString();
            advancedButton.GetComponentInChildren<Text>().text = advanced ? "측정 도구 접기" : "측정 도구 열기";
            advancedButton.interactable = SelectedPath != null && !busy;
            editMode.gameObject.SetActive(advanced);
            editPoints.gameObject.SetActive(advanced);
            clearCalibration.gameObject.SetActive(advanced);
            camera.gameObject.SetActive(advanced);
            exportCorrections.gameObject.SetActive(advanced);
            slowMotion.gameObject.SetActive(advanced);
            jointChoice.gameObject.SetActive(advanced && pointEdit == PointEdit.Joint);
            camera.GetComponentInChildren<Text>().text = cameraWarning ? "카메라 이동·기울기 있음" : "카메라 변화 경고 설정";
            bool selected = !busy && SelectedPath != null;
            editMode.interactable = clearCalibration.interactable = selected && video != null;
            editPoints.interactable = selected && lastFrame >= 0;
            camera.interactable = slowMotion.interactable = selected;
            exportCorrections.interactable = selected && analysis != null && analysis.Corrections.Count > 0;
        }

        private void SaveCorrections()
        {
            if (analysis == null || analysis.Corrections.Count == 0) return;
            try
            {
                var path = WindowsVideoPicker.Pick(save: true);
                if (string.IsNullOrWhiteSpace(path)) return;
                // CreateNew protects all existing files, including raw MediaPipe JSON.
                using var stream = new System.IO.FileStream(path, System.IO.FileMode.CreateNew);
                using var writer = new System.IO.StreamWriter(stream);
                writer.WriteLine("{\"coordinates\":\"upright normalized\",\"corrections\":[");
                for (int i = 0; i < analysis.Corrections.Count; i++)
                {
                    var point = analysis.Corrections[i];
                    if (i > 0) writer.WriteLine(",");
                    writer.Write(FormattableString.Invariant(
                        $"{{\"frame\":{point.FrameNumber},\"joint\":{(int)point.Joint},\"x\":{point.X:R},\"y\":{point.Y:R},\"interpolated\":{(point.IsInterpolated ? "true" : "false")}}}"));
                }
                writer.WriteLine("]}");
                stateLabel.text = "보정 좌표 JSON 저장 완료";
            }
            catch (Exception ex) { stateLabel.text = "보정 JSON 저장 오류 · " + ex.Message; }
        }

        public (double left, double top, double right, double bottom)? PitcherRegion => region;

        public void ApplyCalibration(PoseVideo value)
        {
            var data = value.Metadata;
            data.CameraMotionOrTilt = cameraWarning;
            data.CaptureSpeedKnown = captureRate.HasValue;
            data.CaptureSecondsPerPlaybackSecond = 1 / (captureRate ?? 1);
            data.PitcherRegion = region;
            data.ReferenceTopY = top;
            data.ReferenceGroundY = ground;
            if (edits.TryGetValue(PitchingPhase.StandingReference, out int frame)) data.StandingReferenceFrame = frame;
            else data.StandingReferenceFrame = null;
            data.JointCorrections.Clear();
            foreach (var pair in corrections) data.JointCorrections.Add(pair.Key, pair.Value);
        }
    }
}
