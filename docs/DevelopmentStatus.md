# 개발 상태

## 8단계 — 대시보드·시각화·로컬 기록

2026-12-09 KST. `development/stage7-ball-tracking` 최신 **8089a039ef6b9927101bee2028874f206c670b17**에서 `development/stage8-analysis-dashboard`를 생성했습니다. 시작 시 C# 87/Python 22개를 실행해 모두 통과했고 기존 테스트·30+16 항목을 유지했습니다.

| 항목 | 현재 결과 |
|---|---|
| UI 데이터 | Core 공통 DTO, 8개 카드, 46개 A/B 비교, 상태·근거·단위·실패 원인 |
| 그래프 | 관절 9, 공 7, 비교 6개 = 22개 정의; 결측/보간/단절 구분 |
| 재생 | 원본 PTS 기반 6개 동기화 모드, 누락 이벤트 비활성화, 진행률과 실제 시간 구분 |
| 독립 HTML | CDN 없는 다크 테마 8개 메뉴, 반응형 레이아웃, C# 결과 JSON 가져오기 |
| 로컬 서버 | .NET 10 / loopback, 기존 C# 분석, 기록 저장·열기·재비교, HTML/CSV/JSON 내보내기 |
| 기록 | schema 1, 측정 설정·보정·수정·이름·메모 저장. 공유본에서 이름·경로·ID 제거 |
| .NET | restore/build 성공, 경고·오류 0, **112 통과 / 0 실패 / 0 건너뜀** |
| Python | 기존 22 + C# 출력/HTML/CSV 계약 5 = **27 통과 / 0 실패** |
| 기존 인공 MP4 | 12종 추적→C# 분석→JSON 교환·속도 회귀 통과 |
| Unity | 대시보드·메뉴·그래프·타임라인·동기화·오버레이·기록·리포트 코드, 전체 40개 C# 9 구문 오류 0. Unity 의미 검사/화면/빌드 미실행 |
| 실제 투구 영상 | 미검증. 야구공 전용 검출 모델 성능·레이더 대비 구속 정확도 미검증 유지 |

브라우저/API 조작의 최종 결과와 산출물은 [Stage8Report](Stage8Report.md)에 기록합니다. Unity/Hub는 설치하지 않았습니다. 아래 이전 단계 기록은 당시 검증 범위를 나타냅니다.

## 7단계 — 공 후보 추적과 조건부 구속

2026-12-09 KST. 6단계 `5fe7e2f`에서 `development/stage7-ball-tracking`을 만들었습니다. Unity/Hub를 설치하지 않았습니다. 기존 30개 자세 지표·각도·신뢰도·저장과 테스트 60개를 유지했습니다.

| 항목 | 현재 결과 |
|---|---|
| Python 영상 모듈 | MP4 원본 PTS/프레임, 실험적 후보·Kalman 연결·구분된 짧은 보간, JSON·추적 MP4·선택적 PNG 출력 |
| 객체 모델 | 선택적 ONNX Nx6 어댑터 구현. 모델 파일 없음, 실제 모델 추론·야구공 검출 성능 미검증 |
| C# 공 분석 | 분리 구간/자세 폴백/수동 릴리스, 평면/실측 비행거리 보정, 평균·조건부 초기 속도, 별도 16개 공 지표·비교·CSV/JSON |
| .NET | SDK 10.0.404, restore/build 성공·경고/오류 0, **87 통과·0 실패·0 건너뜀** (기존 60 + 신규 27) |
| Python 테스트 | **22 통과·0 실패** |
| 인공 MP4/JSON 교환 | 12개×61프레임, 출력 MP4 시간 확인, 실제 Python 출력→C# reader/분석/저장 통과 |
| 인공 속도 오차 | 사용 구간 평균 최대 0.1364413m/s, 초기 3구간 평균 최대 1.3333333m/s. 실제 투구 성능 아님 |
| Unity 코드 | 공 위치/궤적/토글/동일 원본 해시 확인/거리 입력/릴리스 이동/속도 비교/저장 준비 |
| Unity 검증 | C# 9 구문 36개 오류 0. Editor 컴파일·화면·Play Mode·Windows 빌드 미실행 |
| 실제 투구 검증 | 실제 공 영상·라벨·구속 기준이 없어 미검증 |

거리·시간·식별·평면/축척 근거가 없으면 물리 단위 구속을 반환하지 않습니다. 픽셀 속도는 별도입니다. 실제 검증이 없는 근거점수를 정확도 확률로 표현하지 않습니다. 자세한 변경 파일·오차·재현은 [Stage7Report.md](Stage7Report.md), 입력/추적은 [BallTracking.md](BallTracking.md), 보정은 [SpeedEstimation.md](SpeedEstimation.md)에 있습니다.

## 6단계 — Unity 없는 환경에서 구현·검증

2026-12-09 KST, `development/stage6-headless-analysis`. Unity/Hub를 설치하지 않고 기존 1~5단계를 확장했습니다. 과거 Unity 검증 기록과 현재 검증은 구분합니다.

| 항목 | 이번 실행 결과 |
|---|---|
| 시작 상태 | 원본 HEAD 별도 추출 후 기존 빌드·콘솔 성공, 테스트 40 통과·0 실패 |
| 환경 | 임시 폴더 .NET SDK 10.0.404, Core .NET Standard 2.1, 테스트 .NET 10. Unity 6000.0.85f2·MediaPipe 0.16.3 유지 |
| 최종 .NET | restore/build/콘솔 성공, 빌드 경고 0·오류 0, 테스트 **60 통과·0 실패·0 건너뜀** |
| 신뢰도·지표 | 30개 항목, 성공/낮은 신뢰도/불가/수동 보정 필요 상태, 근거 구성 요소·제한, 2D 어깨선·골반선·두 선 각도 차이 |
| 가상 검증 | 우완·좌완 포함 12개 상황 실행, CSV/JSON 저장. 실제 영상용 탐색 분기를 사용하되 Synthetic 출처 유지 |
| 정적 검사 | Unity C# 33개 C# 9 구문 오류 0, PowerShell 구문 오류 0. Unity API 의미 검사 미포함 |
| Unity 및 영상 자산 | Editor·로컬 MediaPipe 패키지/모델·FFmpeg/FFprobe 없음. 자동 점검에서 해당 단계 SKIP |
| Unity UI·빌드 | 확장 비교표·타임라인·각도 그래프·이벤트 이동·토글·저장 코드 작성. Unity 컴파일/Play Mode/Windows 빌드 **미검증** |
| 실제 투구 정확도 | 실제 투구 영상·정답 라벨이 없어 **미검증** |

전체 변경 목록, 가상 결과와 실행 기록은 [Stage6Report.md](Stage6Report.md), 설치 후 검증은 [PendingUnityTests.md](PendingUnityTests.md), 신뢰도 산식은 [AnalysisAlgorithm.md](AnalysisAlgorithm.md)를 참고하세요. Core DLL은 기존 동기화 스크립트로 복사했으며 생성 파일은 커밋 대상이 아닙니다.

## 5단계 투구 이벤트와 측정

기존 영상 경로의 첫 프레임 준비 자세, 최대 레그킥, 착지에 묶였던 탐색을 개선했습니다. 화면 영역과 몸통 연속성으로 이상 추적을 거르고, 시작·최대 무릎 높이·착지·릴리스 추정을 독립적인 후보 조건으로 찾습니다. 측정은 항목별 유효 관절과 기준을 사용합니다. 좌표 평활화와 제한 보간, 수동 프레임·정수리·지면·관절 수정, 기준이 다른 A·B 차이 차단, 재생 시간과 배율 보정 시간 구분을 추가했습니다.

| 항목 | 검증 결과 |
|---|---|
| .NET | 기존 28개와 신규 12개, 통과 40개, 실패 0개. Unity에서 쓰는 실제 영상 분석 분기를 가상 관절로 별도 검증했습니다. |
| MP4 Play Mode | 기존 VFR 인물 사진 클립·빈 영상에서 코어 연동, ROI 입력 후 원본 좌표 복원, A·B 비교표, 스켈레톤, 수동 프레임 지정과 자동 복원, 취소와 재실행을 통과했습니다. 두 비투구 클립의 투구 측정 성공 항목은 0개였습니다. |
| Unity | Unity 6000.0.85f2 컴파일과 Windows x64 빌드가 통과했습니다. 기존 가상 비교와 3단계 IMAGE·VIDEO 회귀가 각각 통과했습니다. MediaPipe 패키지 및 모델은 기존 파일을 사용했습니다. |
| 실제 투구 정확도 | 작업 폴더에서 실제 투구 원본을 찾지 못했습니다. 자동–수동 프레임 오차, 시간 오차, 항목별 측정 오차 및 실제 A·B는 미검증입니다. |
| 기준 평가 도구 | 라벨 평가기의 `tune`·`evaluation` 분리 및 비투구 테스트를 실행했습니다. 비투구 인물 사진 영상에서 확인한 6개 이벤트의 오검출은 0개였습니다. 양성 라벨은 없으므로 성공률·MAE를 산출할 수 없습니다. |

### 변경 파일

- Core `Analysis`의 `AnalysisSettings.cs`, `PitchAnalyzer.cs`, `PitchingEventDetector.cs`, `MediaPipeEventSearch.cs`, `ReleasePointAnalyzer.cs`, `LegLiftAnalyzer.cs`, `TimingAnalyzer.cs`, `StrideAnalyzer.cs`, `AngleAnalyzer.cs`.
- Core `Utilities`의 `CoordinateNormalizer.cs`, `PoseContinuity.cs`, `LandmarkSmoother.cs`. Core `Models`의 `VideoMetadata.cs`, `PitchingEvent.cs`, `PitchingMetrics.cs`, `MeasurementResult.cs`, `ComparisonResult.cs`와 `Comparison/VideoComparisonAnalyzer.cs`.
- Unity의 `AppController.cs`, `VideoSlotController.cs`, `VideoSlotController.Calibration.cs`, `ComparisonTableUI.cs`, `VideoPoseOverlay.cs`, `FfmpegVideoSource.cs`, `MediaPipeConfiguration.cs`, `PoseFrameConverter.cs`, `VideoBatchTest.cs`.
- 라벨 평가 도구 `samples/PitchAnalyzer.Sample/GroundTruthEvaluation.cs`, `Program.cs`, `JsonPoseProvider.cs`, 테스트 `StageFiveTests.cs`, 기존 이벤트 열거 회귀 검사 `AnalysisTests.cs`, 개발 문서 세 파일.

6단계 이전에 실제 우투수·좌투수 영상, 슬라이드 스텝, 블러·가림·잘린 영상과 분리된 기준 라벨로 평가할 수 있습니다. 현재 단일 인물 모델과 규칙 기반 연속성 검사는 모든 피사체 교체를 확정할 수 없으며, 카메라 변화는 수동 경고로 기록합니다. 평가 명령과 기준 좌표는 [AnalysisAlgorithm.md](AnalysisAlgorithm.md), UI 사용법은 [UnityIntegration.md](UnityIntegration.md)에 있습니다.

## 4단계 Windows MP4 비교

Unity 6 `6000.0.85f2`에서 Windows용 MP4 선택·재생·포즈 분석·비교를 실제 메인 씬에 연결했습니다. MediaPipeUnityPlugin 0.16.3과 기존 모델 파일을 그대로 사용했습니다. FFmpeg·FFprobe는 Gyan Essentials 9.1의 SHA-256을 검증해 로컬에 설치했습니다. [FFmpeg Windows 배포 안내](https://ffmpeg.org/download.html)

- **입력과 처리** — A·B가 각각 MP4를 선택하고 Unity VideoPlayer로 재생합니다. FFprobe가 영상 스트림의 원래 표본 시간과 표시 순서를 읽고, FFmpeg가 같은 영상의 RGBA 프레임을 스트리밍합니다. `IPoseFrameSource`와 기존 `PoseProviderAdapter`가 각 프레임을 기존 `PoseFrame`에 저장합니다. A 처리 종료 후 B의 독립 세션을 시작합니다.
- **비교와 검토** — Full·Lite, 진행률, 취소, 선택한 프레임의 현재 스켈레톤, 단계별 프레임 지정·자동 복원과 관절 JSON 저장을 추가했습니다. 수동 변경은 저장된 포즈로 C# 엔진을 재호출합니다. 추정 릴리스 표기를 유지했습니다.
- **재생 오류 수정** — 이 PC의 Unity VideoPlayer가 일시 정지 뒤 프레임 탐색 호출에서 멈추는 현상을 재현했습니다. 이전·다음 프레임은 FFmpeg의 원본 프레임 번호로 한 장을 읽습니다. **원래 위치 재생**은 VideoPlayer를 일시 정지한 위치에서 이어집니다. 재생 중 포즈는 VideoPlayer가 보고한 표시 프레임의 번호로 선택합니다.

### 검증 결과

작업 폴더에는 실제 투구 영상이 없었습니다. A는 공식 샘플 사진에 번갈아 표시되는 색상 표식을 넣고 0.041667초·0.083333초 간격으로 인코딩한 H.264 VFR MP4입니다. B는 사람이 없는 H.264 MP4입니다. 수치는 Full 모델과 Unity Editor의 프로세스 Working Set입니다. 시간에는 FFprobe·디코딩·모델 초기화·MediaPipe 추론이 포함됩니다. [Google 샘플 이미지 출처](https://github.com/google-ai-edge/mediapipe-samples/blob/main/examples/pose_landmarker/android/app/src/main/assets/sample_pose.jpg)

| 지표 | A 테스트 영상 | B 테스트 영상 |
|---|---:|---:|
| 원본 / 디코딩 / 분석 프레임 | 24 / 24 / 24 | 20 / 20 / 20 |
| 33개 관절 검출 | 24/24 (100%) | 0/20 (0%) |
| 누락 / 중복 PTS | 0 / 0 | 0 / 0 |
| 분석 시간 | 1.25초 | 0.86초 |
| 프로세스 메모리 / 증가 | 652.7 / +25.2 MiB | 660.3 / +7.6 MiB |

- **Play Mode 통과** — A·B 재생 준비와 재생, 실제 A·B 비교표 9행, 취소 후 재실행, 격리된 추론 세션, 수동 시작 프레임, JSON 저장 및 VFR 시간 보존을 확인했습니다. 색상 표식으로 A의 재생 1번, 검토 2번과 1번을 대조했고 캡처로 이미지와 스켈레톤의 위치를 확인했습니다. 테스트 클립에서 성공 판정을 받은 투구 측정값은 A·B·차이 모두 0개였습니다.
- **빌드 및 회귀 통과** — Unity 컴파일과 Windows x64 빌드에 성공했습니다. 기존 가상 데이터 씬과 3단계 단일 이미지·연속 이미지 검증에 성공했습니다. 기존 .NET 테스트 25개와 파이프 경계·잘린 프레임·취소를 검증하는 신규 테스트 3개가 모두 통과했습니다. 실패 0개입니다.
- **미검증** — 실제 투구에서의 이벤트 추정·비교 정확도, 장시간 입력의 메모리와 다양한 Windows 코덱의 재생을 확인할 수 있는 사용자 원본 영상은 없었습니다. 자동 Play Mode 검증은 파일 선택 대화상자 이후와 같은 경로로 테스트 MP4 경로를 전달했습니다.

### 변경 파일

- `Scripts/MediaPipe/FfmpegVideoSource.cs`, `RawVideoFrameReader.cs`, `MediaPipePoseService.cs`에 실제 영상 입력과 VIDEO 타임스탬프 경로를 연결했습니다.
- `Scripts/Controllers/AppController.cs`, `VideoSlotController.cs`, `Scripts/Services/WindowsVideoPicker.cs`, `Scripts/Visualization/VideoPoseOverlay.cs`, `Scripts/Diagnostics/PoseDetectionTest.cs`에 비교, 재생, 포즈 검토, 수동 수정, JSON 내보내기를 연결했습니다. 경로는 `UnityProject/Assets/PitchAnalyzer` 기준입니다.
- `Tests/Editor/VideoBatchTest.cs`, `tests/PitchAnalyzer.Tests/VideoFrameReaderTests.cs`, 테스트 프로젝트 파일, `tools/install-ffmpeg.ps1`, `tools/validate-video.ps1`, `tools/unity-common.ps1`, `.gitignore`와 문서를 갱신했습니다.
- 실행 파일은 `BuildLogs/Windows/PitchAnalyzer.exe`, 테스트 결과는 `BuildLogs/video-play-20261124-050352-845.log`, 캡처는 `BuildLogs/Stage4-Playback.png`입니다.

사용 방법과 재현 명령은 [Unity 연동](UnityIntegration.md)에 있습니다.

## 3단계 MediaPipe

| 검증 항목 | 2026-11-24 결과 |
|---|---|
| 환경 | Windows x64, Unity 6 `6000.0.85f2`, .NET SDK `10.0.401`, Intel Core i5-12400, GeForce GT 1030. MediaPipe는 CPU delegate로 실행했습니다. |
| 배포 패키지 및 모델 | MediaPipeUnityPlugin **0.16.3** 공식 배포 패키지(MIT)를 임베드했습니다. Windows x64 네이티브 DLL과 Protobuf를 포함합니다. Google Pose Landmarker Lite·Full·Heavy 모델의 SHA-256을 검증했습니다. 기본값은 Full, 1명, IMAGE, 마스크 해제입니다. |
| Unity 및 기존 기능 | Editor 컴파일, Windows x64 빌드, 기존 메인 씬 가상 A·B 비교·취소·재실행 스모크 테스트가 통과했습니다. 기존 분석 엔진과 메인 UI를 유지했습니다. |
| 실제 이미지 | Google의 Apache-2.0 샘플 사진에서 이미지 33개와 월드 33개를 반환했습니다. 관절 ID 0–32, Visibility·Presence 값, `PoseVideo.Source` 및 코어 호출을 확인했습니다. 빈 PNG는 관절 0개를 반환했습니다. |
| 공식 씬 | 공식 Pose Landmark Detection 씬에서 CPU·Full·IMAGE로 33개 관절을 확인했습니다. 한글 경로에서 네이티브 모델 파일 열기가 실패해 검증용 샘플 설정에 모델 바이트 버퍼를 사용했습니다. 공식 패키지 파일은 그대로입니다. |
| 스켈레톤 | 세로 Game 뷰 캡처에서 원본과 90° 회전·좌우 반전 표시를 확인했습니다. 미리보기와 관절의 좌표가 어긋나는 문제를 수정했습니다. |
| VIDEO | 동일 사진과 가로 이동본을 30 FPS 테스트 타임스탬프로 입력했습니다. 좌표 변화, 원본 번호·시간 보존, 중복·역전 거부, 번호 건너뜀, 취소 및 A/B 추적 세션 분리를 확인했습니다. |
| .NET 단위 테스트 | 통과 25개, 실패 0개, 건너뜀 0개. |
| 미검증 | 실제 투구 이미지·연속 촬영 이미지, 여러 사람·가림·모션 블러 상황의 검출 품질, Heavy 추론 성능, 장시간 반복 메모리 누수, Android 실행·GPU. |

### CPU 성능

공식 샘플과 가로 이동본을 반복해 모델당 20프레임을 처리했습니다. 추론 시간은 파일 디코딩과 화면 렌더링을 제외한 서비스 호출 시간입니다. 초기화 시간은 모델 바이트를 확보한 뒤 네이티브 세션을 여는 시간입니다. 프로세스 메모리는 Editor 전체 Working Set이며, 증가는 해당 측정 시작 대비입니다. 20프레임 결과로 장기 누수를 판정할 수 없습니다. [검증용 샘플 사진](https://github.com/google-ai-edge/mediapipe-samples/blob/main/examples/pose_landmarker/android/app/src/main/assets/sample_pose.jpg) · [Apache-2.0 라이선스](https://github.com/google-ai-edge/mediapipe-samples/blob/main/LICENSE)

| 모델 | 세션 초기화 | 평균/프레임 | 추론 FPS | Unity 메모리 / 증가 | 프로세스 메모리 / 증가 |
|---|---:|---:|---:|---:|---:|
| Full | 177.5 ms | 23.7 ms | 42.2 | 92.0 / +2.3 MiB | 478.6 / +1.4 MiB |
| Lite | 152.9 ms | 16.1 ms | 62.1 | 92.0 / +0.0 MiB | 480.1 / +1.5 MiB |

### 변경 파일

- Unity에서 생성한 `UnityProject/ProjectSettings/*`, `UnityProject/Packages/manifest.json`, `packages-lock.json`, 에셋 `.meta`, `Assets/PitchAnalyzer/Scenes/MainScene.unity`, `MediaPipeTestScene.unity`.
- 코드 `Editor/UnitySmokeTest.cs`, `Editor/MediaPipeTestSceneBuilder.cs`, `Scripts/Controllers/PoseTestController.cs`, `Scripts/MediaPipe/MediaPipePoseProvider.cs`, `Scripts/Diagnostics/PosePerformanceMonitor.cs`, `Scripts/Visualization/PoseSkeletonRenderer.cs`, `Resources/PosePreview.shader`, `Tests/Editor/MediaPipeBatchTest.cs` (모두 `Assets/PitchAnalyzer` 기준).
- 실행 스크립트 `tools/validate-mediapipe.ps1`와 연동 문서. 임베디드 패키지, 모델, 동기화한 Core DLL 및 가상 JSON, 배치 로그와 Windows 빌드는 로컬 파일입니다.

### 오류 및 4단계 준비

- 기존 비교 스모크가 관리 DLL에 `PluginImporter`를 강제했습니다. DLL 파일과 실제 연결된 Core 타입을 확인하도록 고쳤습니다.
- 한글 경로를 네이티브 API에 직접 전달한 공식 샘플에서 모델 열기가 실패했습니다. PitchAnalyzer의 모델 로더는 관리 코드로 로컬 파일/Android 에셋을 읽고 네이티브에는 모델 바이트를 전달합니다.
- Unity Mono에서 프로세스 Working Set이 0으로 보고되어, Windows 메모리 측정에 `GetProcessMemoryInfo`를 사용합니다.
- `IPoseFrameSource`와 영상별 VIDEO 세션으로 후속 디코더를 연결할 수 있습니다. MP4 디코딩과 자동 프레임 추출 개발은 시작하지 않았습니다.

재현 절차는 [UnityIntegration.md](UnityIntegration.md)와 [MediaPipeVerification.md](MediaPipeVerification.md), 공식 모델 주소와 해시는 [MediaPipeAssets.md](MediaPipeAssets.md)에 있습니다.

## 2단계 기록

- Unity 6 `6000.0.24f1`의 설치 기록은 `C:\Program Files\Unity\Hub\Editor\6000.0.24f1\modules.json`에 남아 있습니다. 기본 경로의 `Editor\Unity.exe`와 Unity Hub 실행 파일은 검색되지 않았습니다. 실행 가능한 Editor 및 Android Playback Engine을 확인할 수 없었습니다.
- 작업 시작 시 시스템에서 `dotnet`을 찾지 못했습니다. Microsoft 배포 ZIP의 SHA-512를 확인한 뒤 .NET SDK **10.0.404**를 `%TEMP%\PitchAnalyzer-dotnet-sdk`에 풀어 검증했습니다. 시스템 PATH는 유지했습니다.

## 검증 결과

| 항목 | 결과 |
|---|---|
| 기존 파일과 원본 JSON | 코어, 테스트, 샘플, 문서를 확인했습니다. A·B 모두 Synthetic 출처, 각 27프레임입니다. |
| 솔루션 복원 및 빌드 | 성공, 빌드 경고 0개·오류 0개 |
| xUnit | 통과 17개, 실패 0개, 건너뜀 0개 |
| Core DLL | Release `netstandard2.1` 빌드와 `Plugins/PitchAnalyzer.Core.dll` 복사 성공, 원본과 복사본 해시 일치 |
| Unity 공급자 어댑터 | Unity 없이 실행한 .NET 점검에서 27개 진행 보고, 릴리스 추정 프레임 16, 프레임 수집 취소 확인 |
| Unity 대상 C# | Roslyn C# 9 구문 검사 10개 파일, 구문 오류 0개 |
| Unity Editor | 검증 스크립트가 실행 파일 탐색 단계에서 중단됐습니다. DLL 가져오기, Unity API를 포함한 컴파일, `MainScene.unity` 저장, Play Mode, 한국어 렌더링과 화면 배치, Unity Console 검사는 미검증입니다. |

기존 엔진에 수정이 필요한 오류는 위 검증에서 발견되지 않았으며 1단계 코어와 기존 테스트 코드는 보존했습니다. Unity의 `JsonUtility`가 사용하는 필드형 DTO를 추가해 속성 기반 원본 코어 모델에 매핑합니다. 이 역직렬화 경로와 UI는 Unity 편집기에서 추가 검증해야 합니다. PowerShell 스크립트 구문 확인과 실제 DLL·JSON 동기화는 완료했습니다.

## 가상 A·B 콘솔 실행 결과

A는 20 FPS, 1280×800 우투수입니다. B는 30 FPS, 1920×1080이며 좌우 반전 정보가 있는 좌투수입니다. 원본 기준 프레임 순서는 A에서 3·6·12·16·17·22, B에서 3·6·12·16·17·23입니다. 영상별 6개 이벤트 프레임은 xUnit에서도 확인했습니다.

| 측정 항목 | A 영상 | B 영상 | 차이 B−A |
|---|---:|---:|---:|
| 투구 시작 → 릴리스 추정 | 0.65초 | 0.43초 | -0.22초 |
| 전체 투구 동작 시간 | 0.95초 | 0.67초 | -0.28초 |
| 최대 레그킥 도달 시간 | 0.15초 | 0.10초 | -0.05초 |
| 최대 발목 높이 | 52.94% | 60.29% | +7.35%p |
| 최대 무릎 높이 | 64.71% | 69.85% | +5.15%p |
| 릴리스 추정 높이 | 83.82% | 87.50% | +3.68%p |
| 상대 보폭 | 64.41% | 74.71% | +10.29%p |
| 릴리스 추정 프레임 팔꿈치 각도 | 157.43° | 159.12° | +1.69° |
| 릴리스 추정 프레임 상체 기울기 | 0.00° | 0.00° | 0.00° |

## 2단계 당시 남은 작업

1. 실행 가능한 Unity 6 Editor 환경에서 [Unity 연동 절차](UnityIntegration.md)로 프로젝트와 씬을 생성하고, DLL 가져오기와 Play Mode 검증을 마칩니다. Game 뷰에서 좁은 세로 해상도의 스크롤, 한국어 글꼴과 표 배치를 확인합니다.
2. MediaPipe, 실제 영상 파일 선택·재생·프레임 추출, 야구공 추적, 실제 구속·높이 측정, 모바일 빌드는 후속 범위입니다. 3단계 연결 지점은 `IPoseFrameSource`와 `PoseProviderAdapter`입니다.
3. 실제 투구에서는 감지 프레임과 육안 기준 사이의 오차, 착지와 릴리스 추정, 카메라 각도에 따른 상대 높이·보폭 차이, 필터에 따른 최고점 감쇠와 감지 프레임 이동을 검증해야 합니다.

