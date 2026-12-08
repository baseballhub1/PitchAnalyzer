# 야구공 후보 감지·추적 — 7단계

이 모듈은 Unity 없이 MP4를 처리합니다. **야구공 전용 검출 모델은 포함하지 않았고 실제 야구공 검출 성능은 미검증입니다.** 기본 모드는 밝고 작은 이동 물체의 실험적 후보 생성입니다. 범용 모델의 sports-ball 클래스가 실제 투구 공을 정확히 검출한다고 가정하지 않습니다.

## 환경과 실행

```powershell
python -m venv .venv-stage7
.venv-stage7/Scripts/python.exe -m pip install -r python/requirements.txt
$env:PYTHONPATH = "$PWD/python"

# seed는 회전/반전 전 원본 디코딩 이미지의 픽셀 좌표입니다.
.venv-stage7/Scripts/python.exe -m ball_tracking track D:/videos/pitch.mp4 `
  BuildLogs/Stage7/pitch.json --annotated BuildLogs/Stage7/pitch-tracked.mp4 `
  --frames-dir BuildLogs/Stage7/frames --seed 320 180

# 실제 확인한 경우에만 시간/정체성 확인 플래그를 지정합니다.
.venv-stage7/Scripts/python.exe -m ball_tracking track D:/videos/pitch.mp4 `
  BuildLogs/Stage7/pitch.json --seed 320 180 --capture-scale 0.25 `
  --timing-confirmed --identity-verified --calibration D:/calibration.json
```

Python 3.10 이상이 필요합니다. 개발 검증은 Python 3.12.10, NumPy 2.4.4, OpenCV 5.1.0, PyAV 17.1.0, pytest 9.2.0으로 실행했습니다. requirements는 호환 범위를 지정하며 실제 모델 파일을 내려받지 않습니다. Unity와 Hub를 설치하지 않습니다.

`--timing-confirmed`는 원본 촬영 시간과 슬로모션 배율을 알고 있다는 확인입니다. 재생 FPS만 보고 지정하면 안 됩니다. `--identity-verified`는 추적 결과를 직접 확인해 대상이 공임을 확인한 경우에만 사용합니다. 두 플래그는 검출 정확도를 검증했다는 뜻이 아닙니다. 일반 실행의 기본값은 모두 false입니다.

## 영상과 좌표 계약

- PyAV로 첫 번째 영상 스트림을 디코딩합니다. 표시 순서의 번호를 0부터 부여하고 원본 PTS와 time_base를 저장합니다. `timestampSeconds = 원본 표시 시각 − 첫 표시 시각`입니다. 원래 시작 시각은 `timestampOriginSeconds`로 보존합니다.
- 프레임별 PTS가 없거나 중복·역전되면 실패합니다. 평균 FPS로 시간을 만들어 채우지 않습니다. JSON `fps`는 참고 메타데이터이며 구속 계산에는 쓰지 않습니다.
- 좌표계는 `original-decoded-pixels`, 좌상단 원점, X 오른쪽/Y 아래입니다. 회전·반전·카메라 보정 적용 전의 디코딩 이미지 좌표입니다. 입력 영상의 회전 메타데이터를 픽셀에 임의로 적용하지 않습니다.
- 선택하면 원본 디코딩 프레임을 PNG로 저장합니다. 추적 MP4는 상대 표시 시각을 1/90000초 단위로 재인코딩하고 오디오는 포함하지 않습니다. 원본 영상과는 별도 파일이며 JSON 분석 시간의 원본은 입력 MP4입니다.
- `sourceVideoId`는 입력 MP4 전체 바이트의 SHA-256입니다. Unity 가져오기는 선택한 원본의 해시와 일치해야 허용합니다. 다시 인코딩한 파일은 같은 장면이어도 다른 원본입니다.

원본 시간 처리는 [PyAV 시간 문서](https://pyav.org/docs/stable/api/time.html)의 PTS×time_base 정의를 사용합니다. 필터는 [OpenCV KalmanFilter](https://docs.opencv.org/4.x/dd/d6a/classcv_1_1KalmanFilter.html)를 사용합니다.

## 후보와 추적

기본 후보는 HSV 밝기·채도, 작은 연결 성분의 면적/종횡비, 현재 프레임과 이전 프레임의 명도 차분으로 만듭니다. 차분 마스크의 앞부분만 중심으로 잡지 않고 현재 밝은 물체 전체의 중심을 사용합니다. 짧은 가로 블러를 허용하지만 매우 작은 공·강한 블러·어두운 공을 검출할 수 있다고 보장하지 않습니다.

위치·속도 4상태 Kalman 필터의 전이 행렬을 실제 재생 시간차에 맞춥니다. 예측 위치까지 거리, 이전 관측으로부터 속도, 후보 신뢰도를 사용해 연결합니다. 초기 seed가 있으면 35픽셀 안의 후보를 선택합니다. seed가 없으면 자동 초기화하므로 흰 물체를 잘못 잡을 위험이 더 큽니다. 상위 두 후보의 연결 점수 차가 0.08 미만이면 모호함으로 남깁니다. 추적 누락이 0.075초를 넘으면 자동으로 다른 물체를 붙이지 않고 새 실행/seed를 요구합니다. 카메라 이동 보정과 다중 대상 재식별은 구현하지 않았습니다.

최대 2개 프레임·양옆 관측 시간 간격 0.05초 이하의 누락만 선형 보간합니다. 양끝 직접 검출·연속 번호·속도 상한 6000px/재생초를 확인합니다. 모호한 후보, 장기 추적 손실, 앞/뒤 경계는 보간하지 않습니다. 이 숫자는 실제 야구 영상에서 조정된 파라미터가 아닙니다.

| observation | 좌표와 용도 |
|---|---|
| Detected | 후보에서 직접 측정한 X/Y와 후보 신뢰도. 공이라는 의미는 별도 확인 필요 |
| Interpolated | 양끝 관측으로 계산한 짧은 누락 추정. 직접 검출과 구분해 주황색으로 표시 |
| Missing | x/y=null. 실패 이유 보존. 임의 좌표나 장기 예측값으로 채우지 않음 |

`filteredX/Y`는 검출 프레임의 Kalman 상태이며 원본 `x/y`와 별도입니다. 미래 예측 상태를 Detected로 저장하지 않습니다. **C#의 구속·릴리스는 원본 Detected 좌표만 사용**하고 보간/Kalman 좌표를 측정 근거로 사용하지 않습니다.

추적 MP4는 녹색 직접 검출·주황색 보간과 최근 48개 표본의 궤적을 표시합니다. Unity는 최근 64개 표본을 표시합니다. 결측에는 선을 연결하지 않습니다.

## 선택적 객체 탐지 어댑터

```powershell
.venv-stage7/Scripts/python.exe -m ball_tracking track D:/videos/pitch.mp4 `
  BuildLogs/Stage7/model-track.json --model D:/models/ball.onnx --class-id 0
```

`OnnxCandidates`는 [OpenCV DNN](https://docs.opencv.org/4.x/d6/d0f/group__dnn.html)으로 로컬 ONNX를 읽습니다. 입력은 640×640 RGB/255 NCHW이고 출력은 후처리된 `N×6 [x1,y1,x2,y2,score,class]`입니다. 박스는 640 입력의 픽셀 단위이며 입력은 직접 resize하므로 모델도 이 전처리를 전제로 해야 합니다. Raw YOLO head·letterbox 전제·다른 클래스 매핑은 그대로 사용할 수 없고 내보내기/어댑터 조정이 필요합니다. 모델 경로 누락과 지원하지 않는 출력은 명확히 실패합니다. 모델 SHA-256을 JSON에 남깁니다. 실제 모델 추론·검출 정확도는 테스트하지 않았고 출력 형상/계약 거부만 단위 테스트했습니다.

## C#·Unity JSON

핵심 스키마 예시입니다. 실제 파일에는 후보 수·원본 PTS·모델 정보·진단도 포함됩니다.

```json
{
  "schemaVersion": 1,
  "sourceVideoId": "원본 MP4의 SHA-256",
  "coordinateSpace": "original-decoded-pixels",
  "provenance": "video",
  "detectorMode": "experimental-motion-brightness",
  "realBaseballValidated": false,
  "width": 640,
  "height": 240,
  "timestampOriginSeconds": 0,
  "captureSecondsPerPlaybackSecond": 1,
  "captureTimingConfirmed": false,
  "ballIdentityVerified": false,
  "calibration": null,
  "frames": [
    {"frameNumber": 0, "timestampSeconds": 0, "observation": "Detected", "x": 30, "y": 110, "confidence": 0.6},
    {"frameNumber": 1, "timestampSeconds": 0.008333, "observation": "Missing", "x": null, "y": null, "confidence": 0, "reason": "No supported candidate"}
  ]
}
```

Core의 `BallTrackJson`은 DataContractJsonSerializer로 같은 스키마를 읽습니다. Nullable 좌표를 Unity JsonUtility에 직접 전달하지 않습니다. 중복/역전 번호·시간, 좌표 범위, NaN/Infinity, 지원하지 않는 상태/버전/좌표계를 검사합니다. Python→C# 실제 파일 교환은 12개 인공 영상에서 실행했습니다. `samples/ball_tracking_contract.json`은 인공 영상 출력 중 8개 프레임을 보존한 회귀 표본입니다.

## 손목과 공의 분리 추정

`BallReleaseOptions.alignmentConfirmed`는 동일 원본·동일 원본 번호/좌표계임을 호출자가 확인하는 옵션입니다. Unity는 파일 해시를 대조한 뒤 설정합니다. CLI에서 `--alignment-confirmed`를 지정할 때에도 확인해야 합니다. 해상도·투구 손, 프레임 번호, `공의 원본 시각 + poseTimeOffsetSeconds`와 관절 시각의 차이 0.002초 미만을 검사합니다. 관절의 수동 보정도 반영합니다.

가까운 손목–공 거리(기본 20px)를 마지막으로 관측한 뒤 0.05 촬영초 안에서 거리가 분리 기준(30px)을 넘고 다음 직접 관측에서도 증가하는 후보를 찾습니다. 연속 번호, 최소 공 이동 50px/촬영초, 유효 손목·공 관측이 필요합니다. 좌완/우완 손목을 구분합니다. 손에 가려져 가까운 공을 관측하지 못했다면 분리 추정을 만들지 않습니다.

결과 상태는 `BallTrackBasedEstimate`, `PoseBasedEstimate`, `Manual`, `Unavailable`입니다. 자세 기반 추정은 공 기반 지표를 채우지 않습니다. 공 기반 결과는 마지막 가까운 관측~첫 분리 관측의 **시간 구간**을 보존합니다. 공이 그 사이에 분리될 수 있으므로 정확한 순간을 확인했다는 뜻이 아닙니다. 최초 3구간 구속을 위한 인공 검증에서는 첫 프레임을 **수동 기준점**으로 지정했으며, 인공 영상의 실제 손 분리를 검증한 것이 아닙니다.

보정과 구속 정의는 [SpeedEstimation.md](SpeedEstimation.md), 실행 결과는 [Stage7Report.md](Stage7Report.md), UI 대기 항목은 [PendingUnityTests.md](PendingUnityTests.md)에 있습니다.
