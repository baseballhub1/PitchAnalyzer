# 아키텍처

`IPoseProvider.LoadAsync`가 입력을 `PoseVideo`로 넘깁니다. `IPitchAnalyzer.Analyze`는 해당 영상과 선택적인 단계별 수동 프레임 번호를 받아 `PitchAnalysis`를 만듭니다. `VideoComparisonAnalyzer.Compare`는 두 결과의 같은 항목에서 B−A를 계산합니다. 기본값은 원본이고, 양쪽 모두 필터 결과를 쓰는 옵션이 있습니다.

```mermaid
flowchart LR
    A[JSON A] --> P[IPoseProvider]
    B[JSON B] --> P
    P --> C[영상별 IPitchAnalyzer]
    C --> D[원본 및 필터 결과]
    D --> E[VideoComparisonAnalyzer]
    E --> F[비교표]
```

## 입력 계약

- `LandmarkType` 번호 0–32는 MediaPipe Pose Landmarker의 순서를 따릅니다. `ImageLandmarks`와 `WorldLandmarks`는 별도 목록입니다. 코어는 이미지 좌표를 사용합니다. [Google Pose Landmarker](https://developers.google.com/edge/mediapipe/solutions/vision/pose_landmarker)
- `TimestampSeconds`는 재생 시작 기준 초입니다. `CaptureSecondsPerPlaybackSecond`에는 실제 촬영 시간과 재생 시간의 비율을 입력합니다. 1초 촬영이 4초 재생되는 경우 0.25를 지정합니다.
- `Width`와 `Height`는 좌표를 생성한 원본 영상의 크기입니다. 원본 픽셀을 똑바로 세우는 시계 방향 회전각과 회전 후 해제할 좌우 반전을 저장합니다. 좌우 관절 번호는 해부학적 기준입니다. 어댑터가 다른 좌우 규칙을 쓰면 입력 전에 맞춥니다.
- `ThrowingHand`는 사용자가 선택합니다. 반대쪽 다리를 리드 레그로 사용합니다. 선택하지 않으면 결과에 실패 이유를 반환합니다.
- `PoseDataSource`는 0 미지정, 1 가상, 2 MediaPipe입니다. 표본 JSON은 `source: 1`과 설명문을 포함합니다. JSON 열거형은 숫자를 사용합니다.
- `StandingReferenceFrame`은 준비 자세에서 바로 선 프레임입니다. 생략하면 첫 프레임을 검사합니다. `CameraSetupId`는 같은 촬영 조건에서 얻은 영상 묶음에만 같은 값을 사용합니다.

## 결과 계약

`PitchingEvent`는 성공 여부, 프레임 번호, 보정된 타임스탬프, 감지 점수, 수동 선택 여부, 자동 감지 실패 이유를 가집니다. 수동 선택의 신뢰도는 비워 둡니다. 릴리스 단계에는 추정 여부가 포함됩니다. `MeasurementResult`는 값, 단위, 가능한 경우 근거 프레임과 신뢰도, 실패 이유를 가집니다. 값이 없으면 `null`입니다. 비교표에는 두 원본 측정 객체와 차이, 비교 결과에는 촬영 조건 경고가 포함됩니다.

## 폴더 구조 결정

요청된 코어 폴더와 파일 이름을 유지하고 `AnalysisSettings.cs`를 추가했습니다. JSON 코덱과 실행기를 `samples/PitchAnalyzer.Sample`에 두어 코어가 직렬화 패키지나 .NET 10 런타임에 의존하는 일을 피했습니다. 테스트는 실행기와 같은 입력 어댑터를 사용합니다.

