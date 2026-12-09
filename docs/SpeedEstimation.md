# 구속 측정의 조건과 제한

7단계 Core는 영상 평면 속도와 보정된 물리 단위 추정치를 구분합니다. 공이 추적돼도 거리·시간·물체 식별 조건이 없으면 m/s·km/h·mph를 반환하지 않습니다. 보정 정보와 확인 플래그는 입력자의 근거를 기록하는 것이며 소프트웨어가 실제 카메라 조건을 자동 검증한 것은 아닙니다.

## 시간과 단위

`t_capture = timestampSeconds × captureSecondsPerPlaybackSecond`.

4배 슬로모션은 0.25입니다. 120 FPS 촬영본을 30 FPS로 재생한다는 근거가 없다면 0.25로 추정하지 않습니다. FPS 메타데이터 대신 원본 프레임별 PTS를 사용합니다. `captureTimingConfirmed=false`이면 물리 단위 구속은 불가입니다. 원본이 이미 중간 프레임을 합성한 영상인지 자동 판별하지 못합니다.

- m/s = 거리(m) / 경과 촬영 시간(s)
- km/h = m/s × 3.6
- mph = m/s / 0.44704

`ProjectedPixelSpeed`는 원본 픽셀 이동 거리/재생초입니다. 거리 보정 없이도 반환할 수 있지만 구속이 아니며 다른 카메라 영상끼리 차이를 계산하지 않습니다.

## 지원하는 거리 근거

### UniformPlaneScale

`metersPerPixel = 실제 선분 길이(m) / 원본 선분 픽셀 길이`를 사용합니다. **고정 카메라, 무시 가능한/보정된 렌즈 왜곡, 공의 보정 평면 내 이동, 전체 궤적에서 일정한 축척**을 각각 확인해야 합니다. 두 점의 길이만 알고 원근 효과가 있는 영상에 적용하면 충분한 보정이 아닙니다. 이 경우 PlanarHomography 또는 외부 측정이 필요합니다.

```json
{
  "method": "UniformPlaneScale",
  "calibrationId": "camera-A-flight-plane-v1",
  "measurementProtocolId": "same-release-relative-flight-window-v1",
  "captureClockBasis": "confirmed-capture-time",
  "metersPerPixel": 0.01,
  "pixelUncertainty": 1,
  "cameraStaticConfirmed": false,
  "lensDistortionCorrected": false,
  "motionInCalibrationPlaneConfirmed": false,
  "uniformScaleValidConfirmed": false
}
```

위 예시의 false를 측정 근거 없이 true로 바꾸면 안 됩니다. 렌즈 플래그는 이미 왜곡이 보정됐거나 측정 범위에서 무시 가능함을 확인했다는 뜻입니다. 모듈이 렌즈 파라미터를 추정하거나 원본을 자동 보정하지는 않습니다.

### PlanarHomography

3×3 행렬 H로 `(X,Y,1) ∝ H × (x,y,1)`을 계산합니다. 원본 픽셀과 동일한 **공 운동 평면**의 미터 좌표 대응점 4개 이상을 사용합니다. 지면 평면으로 공중의 공을 일반적으로 보정할 수 없습니다. 한 영상만으로 깊이·3D 궤적·실제 축회전을 복원하지 않습니다.

대응점 JSON 예시:

```json
{
  "imagePoints": [[100,100],[500,100],[500,200],[100,200]],
  "planePointsMeters": [[0,0],[4,0],[4,1],[0,1]],
  "calibrationId": "measured-flight-plane-v1",
  "measurementProtocolId": "same-flight-window-v1",
  "pixelUncertainty": 1,
  "cameraStaticConfirmed": false,
  "lensDistortionCorrected": false,
  "motionInCalibrationPlaneConfirmed": false
}
```

```powershell
$env:PYTHONPATH = "$PWD/python"
.venv-stage7/Scripts/python.exe -m ball_tracking calibrate `
  D:/calibration/correspondences.json D:/calibration/plane.json
```

공선/퇴화 행렬은 거부합니다. 대응점 재투영 잔차를 저장하지만 그 점 자체에 맞춘 오차이므로 독립 보정 정확도로 해석하지 않습니다. 실제 거리와 별도 검증점이 필요합니다. 카메라가 이동/줌하거나 공이 평면을 벗어나면 이 보정을 사용하면 안 됩니다.

### MeasuredFlightDistance

사용자가 별도로 측정한 실제 릴리스~포구 **비행 경로 길이**와 검증된 양끝 프레임에 대해 `knownFlightDistanceMeters / elapsed_capture_seconds`를 사용합니다. `startFrame`, `endFrame`, `distanceIsReleaseToCatch`, `endpointsManuallyVerified`, `measuredFlightPathLengthConfirmed`가 모두 필요합니다. 직선 현 길이를 곡선 경로 길이로 잘못 사용하면 평균 경로 속도가 아닙니다.

투수판~홈플레이트의 18.44m를 기본값으로 넣지 않습니다. 실제 릴리스는 투수판 앞이고 포구 위치도 다릅니다. 이 모드의 거리·끝점 불확실성은 정량화하지 못하므로 결과는 낮은 신뢰도로 표시하고 초기 구속을 내지 않습니다. 카메라 원근에 따른 픽셀 변환은 이 모드에서 사용하지 않습니다.

## 평균과 초기 추정

평면 모드의 구간 평균은 `Σ |P[i]−P[i−1]| / (t_last−t_first)`입니다. 원본 직접 검출, confidence≥0.5, 연속 번호, 재생 시간차 0.1초 이하, 상한 6000px/촬영초의 연속 구간을 사용합니다. 기본은 가장 많은 관측이 이어진 구간이며 전체 비행 구간이라고 부르지 않습니다. 사용한 시작/끝 프레임을 결과에 남깁니다.

`startFrame/endFrame`을 보정 JSON에 모두 지정하면 그 구간 전체가 조건을 만족해야 합니다. 보간·누락·시간 단절이 있으면 평균을 반환하지 않습니다. 기본 자동 구간은 누락을 건너뛰어 연결하지 않고 다른 연속 구간을 선택할 수 있습니다. 한 항목이 실패해도 보정된 릴리스 위치·초기 구간 속도 등 독립 항목은 유지합니다.

조건부 초기 속도는 **공 기반 또는 수동 릴리스 프레임부터 연속된 최초 3개 시간 구간의 평균**입니다. 직접 검출 4개, 전체 0.08 촬영초 이내, 계산된 위치 민감도/속도≤0.25가 필요합니다. 정확한 순간 초기 속도·레이더 구속이 아닙니다. 자세 기반 릴리스만 있거나 낮은 시간 해상도면 반환하지 않습니다.

## 위치 오차와 근거점수

pixelUncertainty만큼 X/Y를 각각 변동시킨 평면 변환 거리 중 큰 값에 √2를 곱한 국소 위치 민감도를 사용합니다. 각 프레임의 두 끝점 효과를 누적해 시간으로 나눈 값을 `SpeedUncertaintyMps`에 제공합니다. 이는 보수적인 **국소 픽셀 오차 민감도**이며 통계적 신뢰구간이 아닙니다. 보정 행렬/실제 거리/렌즈/모델/시간·비선형 오차는 포함하지 않습니다.

이 값이 평균 속도의 절반 이상이면 평균 구속을 측정 불가로 만듭니다. 평면 속도 근거점수는 `min(직접 관측의 최소 confidence, max(0,1−민감도/속도))`이며 0.75 미만이면 낮은 신뢰도입니다. 초기 추정 점수는 최대 0.7입니다. 외부 비행거리 방식은 거리 오차를 모르는 상태이므로 최대 0.5입니다. 감지율/추적률과 점수는 **정확도 확률이 아닙니다**. 실제 영상에서 보정된 기준이 아닙니다.

## 기존 지표와 A/B 비교

기존 자세 Metric 30개는 유지하고 별도 BallMetric 16개를 추가했습니다. 릴리스 프레임/시간, 평면 릴리스 X/Y, 평균/조건부 초기 속도의 세 단위, 검출률, 보간 포함 추적률, 미검출 프레임 수, 구속 근거점수, 공−자세 릴리스 시간 차이, 픽셀 속도입니다.

측정 방식·프로토콜·촬영 시간 기준이 같아야 물리 단위 차이를 계산합니다. 평면 릴리스 위치는 같은 `calibrationId`의 좌표 원점이어야 합니다. 자동 선택한 평균 구간은 시작/끝 촬영 시간이 같아야 하며, 초기 구간은 세 구간의 실제 시간 길이가 같아야 합니다. 명시적인 평균 구간을 지정했다면 프로토콜 ID가 동일한 투구 단계 정의를 가리키도록 사용자가 관리해야 합니다.

프레임 번호 차이와 서로 다른 영상의 픽셀 속도 차이는 반환하지 않습니다. 공 기반/수동 릴리스 근거가 다른 시간 차이도 차단합니다. 검출률/추적률/미검출 수는 같은 정의로 비교하지만 영상 길이가 다른 미검출 수는 비율과 함께 해석해야 합니다. 조건이 다르면 A/B 각각의 값은 남기고 차이는 측정 불가와 원인을 표시합니다.

## 재현

```powershell
dotnet run --project samples/PitchAnalyzer.Sample -- --ball `
  BuildLogs/Stage7/Synthetic/constant.json BuildLogs/Stage7/Synthetic/vfr.json `
  --manual-a 0 --manual-b 0 --export BuildLogs/Stage7/Compare

# 동일 원본의 관절 JSON과 결합할 때
dotnet run --project samples/PitchAnalyzer.Sample -- --ball A-ball.json B-ball.json `
  --pose-a A-pose.json --pose-b B-pose.json --alignment-confirmed --export BuildLogs/Stage7/Compare
```

첫 명령의 수동 프레임 0은 인공 영상 계산 기준점입니다. 자동 손 분리 검증으로 보고하지 않습니다. 전체 테스트와 오차는 [Stage7Report.md](Stage7Report.md)를 참고하세요.
