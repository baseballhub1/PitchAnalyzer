# PitchAnalyzer 6단계 결과

## 환경과 시작 상태

작업일: 2026-12-09 KST. 개발 브랜치: `development/stage6-headless-analysis`.

기존 README, 개발 상태·알고리즘·Unity 연동 문서와 Core/Tests/UnityProject/samples/tools를 확인했습니다. 5단계에 이벤트 감지, 항목별 실패 처리, 원본/보정 구분, 짧은 누락 보간, 수동 프레임·관절 수정, MP4 경로, A/B 비교가 이미 있어 확장했습니다. 기존 씬과 프리팹은 재작성하지 않았습니다.

Unity/Hub가 없는 PC이며 둘 다 설치하지 않았습니다. 시스템 dotnet 호스트에는 SDK가 없었습니다. Microsoft .NET 10 배포 메타데이터의 SHA-512와 ZIP을 대조한 뒤 **SDK 10.0.404**를 `%TEMP%/PitchAnalyzer-stage6-sdk`에 풀었습니다. 시스템 PATH는 수정하지 않았습니다. Core `netstandard2.1`, 샘플/테스트 `net10.0`, Unity `6000.0.85f2`, MediaPipe `0.16.3`을 유지합니다.

변경 전 HEAD를 임시 폴더에 `git archive`로 추출해 실행했습니다. 기준 빌드 경고 0·오류 0, **기존 40개 테스트 통과 / 실패 0 / 건너뜀 0**, 기존 가상 A/B 콘솔 실행 성공입니다. SDK 압축 해제가 완료되기 전 첫 빌드 시도는 SDK 파일 누락으로 실패했으며, 해제 완료 후 동일 원본으로 재실행한 결과가 위 기준값입니다.

## 구현과 개선

- 항목별 네 가지 상태, 근거점수와 구성 요소·원인·제한을 추가했습니다. 하나의 실패가 다른 측정을 막지 않습니다. A/B 차이는 약한 입력 상태를 계승합니다.
- 30개 지표 전체 비교 옵션, 릴리스 시점 어깨선·골반선의 2D 각도와 두 선의 최소 각도 차이를 추가했습니다. 기존 무릎/팔꿈치/상체 각도, 상대 높이/릴리스 좌우 위치/보폭을 함께 제공합니다. 레그킥 높이는 기존 최대 발목·무릎 높이로 표현해 중복 지표를 만들지 않았습니다.
- 시작 감지에서 준비 자세 없는 잘린 영상과 관절 누락을 구분하고, 수평 발 이동을 사용하는 낮은 레그킥 시작 조건을 추가했습니다. 최고점의 상승 조건을 시간당 속도로 바꿨습니다. 낮은 발 이동에서도 착지 하강 근거를 누적합니다.
- 빠른 실제 이동을 평활화로 과도하게 줄이지 않도록 이웃 가중치를 속도에 따라 낮췄습니다. 이동 중 고립된 관절 이상값도 인접 관절 속도 범위에서 거릅니다. 팔로스루는 누락 프레임/손목 관측을 건너뛰어 만들지 않습니다.
- 릴리스는 기존 후보 점수에 더해 1·2순위 후보의 점수 차이로 근거를 낮춥니다. 착지 없는 릴리스 경로와 보수적인 점수 0.45는 유지했습니다.
- 순수 C# `ComparisonViewModel`, 각도 시계열, 관절별 관측률·평균 신뢰도, CSV/JSON 내보내기를 추가했습니다. JSON은 원본/보정 측정·이벤트·각도·출처·실패 원인을 모두 포함합니다.
- 콘솔 `--production`, `--filtered`, `--export`, `--suite`를 추가했습니다. 기존 JSON 두 개 입력과 라벨 평가기를 유지합니다. 가상 입력으로 실제 영상용 탐색을 실행할 때도 출처는 Synthetic입니다.
- 기존 UI 연결을 활용하는 리뷰 패널, 전체 비교 행, 원본/보정 전환, A/B 이벤트 버튼, 각도 그래프, 스켈레톤 토글과 결과 저장 코드를 추가했습니다. Unity 실행은 미검증입니다.
- `validate-stage6.ps1`은 SDK·패키지/모델 해시·FFmpeg·manifest·Editor를 점검하고 가능한 검증을 진행합니다. 누락한 설치 항목은 SKIP, 실제 실행 실패는 FAIL로 기록합니다. Unity/Hub 자동 설치는 없습니다.

## 실행 결과

| 항목 | 현재 PC 결과 |
|---|---|
| dotnet restore / build | 성공, 경고 0·오류 0 |
| 단위 테스트 | **60 통과 / 0 실패 / 0 건너뜀**: 기존 40 + 신규 20 |
| 기본 콘솔 | 성공, A/B 30개 지표·이벤트·신뢰도·실패 원인 출력 |
| 가상 상황 묶음 | 12개 실행, 각 상황 CSV/JSON 저장 |
| Core Release DLL 동기화 | 빌드/복사 성공, 기존 스크립트로 원본·복사본 해시 대조 |
| Unity C# 9 구문 검사 | 프로젝트 C# 33개, 구문 오류 0. Unity API 타입 검증은 포함하지 않음 |
| PowerShell | tools 스크립트 구문 오류 0, SDK 지정 headless 통합 스크립트 실행 성공. SDK 없는 기본 환경에서도 해당 단계 SKIP 후 정상 종료 확인 |
| Unity 컴파일 / Play Mode / Windows 빌드 | **미실행, SKIP** |
| 실제 투구 영상 정확도 | **미검증**. 원본 투구 영상·정답 라벨 없음 |

검증 도중 새 테스트 3개가 실패했습니다. 낮은 발 하강 속도에서 착지 근거 누락, 움직이는 관절에서 고립 이상값 제외 조건 부족을 수정했습니다. 기존 샘플의 어깨선이 수평이라는 잘못된 테스트 가정은 명시적 수평/45° 입력으로 수정했습니다. 수정 후 전체 60개가 통과했습니다. 콘솔 로그 폴더 생성 및 PowerShell 인자 전달 오류도 실제 통합 스크립트 실행으로 수정했습니다.

### 가상 관절 데이터 결과

실제 검출 모델 성능이나 실제 투구 정확도가 아닙니다. 모두 기존 JSON을 결정적으로 변형한 Synthetic 입력이며 실제 영상용 규칙 분기를 실행했습니다. 성공 지표 수는 값이 존재하는 수이고 신뢰도 등급과 별개입니다.

| 상황 | 주요 이벤트 감지 / 6 | 값이 있는 지표 / 30 | 릴리스 추정 프레임 |
|---|---:|---:|---:|
| 정상 우완 | 6 | 30 | 16 |
| 정상 좌완 | 6 | 30 | 16 |
| 슬라이드 스텝 | 5 | 27 | 16 |
| 손목 누락 | 3 | 10 | 없음 |
| 고립된 무릎 이상값 | 6 | 30 | 16 |
| 낮은 FPS / 번호 건너뜀 | 0 | 0 | 없음 |
| 동일 동작 40 FPS 재표본화 | 6 | 30 | 31 |
| 시작 부분 잘림 | 4 | 14 | 16 |
| 종료 부분 잘림 | 4 | 28 | 16 |
| 신체 일부 잘림 | 2 | 1 | 없음 |
| 정지 인물 / 비투구 | 0 | 0 | 없음 |
| 추적 대상 변경 모사 | 2 | 6 | 없음 |

40 FPS 릴리스 시간은 0.775초, 원래 20 FPS는 0.8초로 한 원본 프레임(0.05초) 이내입니다. 슬라이드 스텝은 확실한 최대 무릎 상승 이벤트를 만들지 않지만 시작·착지·릴리스·팔로스루·종료는 감지했습니다. 신체 잘림에서 남은 한 지표는 최고점의 무릎 각도이며, 상대 높이는 기준이 없어 반환하지 않습니다. 낮은 FPS에서 모두 감지하지 못하는 보수적인 결과는 정상 투구 검출 성능 개선이 남아 있음을 뜻합니다.

로컬 산출물은 `BuildLogs/Stage6/Comparison`, `BuildLogs/Stage6/Synthetic`, `BuildLogs/Stage6/TestResults/stage6.trx`, `BuildLogs/stage6-validation.json`, `BuildLogs/Stage6-validation.log`입니다. BuildLogs와 DLL/모델 등 생성물은 기존 .gitignore에 따라 커밋하지 않습니다. 테스트와 생성기로 재현할 수 있습니다.

## 변경 파일

- Core 분석: `src/PitchAnalyzer.Core/Analysis/{AnalysisSettings,AngleAnalyzer,MediaPipeEventSearch,PitchAnalyzer,PitchingEventDetector,QualityAnalyzer}.cs`
- Core 모델: `src/PitchAnalyzer.Core/Models/{MeasurementResult,MeasurementQuality,PitchingMetrics,ComparisonResult}.cs`
- Core 비교·보정: `src/PitchAnalyzer.Core/Comparison/VideoComparisonAnalyzer.cs`, `src/PitchAnalyzer.Core/Utilities/{LandmarkSmoother,PoseContinuity}.cs`
- 공유 출력 모델: `src/PitchAnalyzer.Core/Presentation/{ComparisonViewModel,AnalysisExporter}.cs`
- 콘솔: `samples/PitchAnalyzer.Sample/{Program,SyntheticScenarios}.cs`
- 테스트: `tests/PitchAnalyzer.Tests/StageSixTests.cs` (기존 테스트는 유지)
- Unity: `UnityProject/Assets/PitchAnalyzer/Scripts/Controllers/{AppController,VideoSlotController}.cs`, `Scripts/UI/{ComparisonTableUI,StageSixReviewUI,AngleTimelineGraphic}.cs`와 새 파일의 `.meta`, `Editor/UnitySmokeTest.cs`
- 도구: `tools/validate-stage6.ps1`, `tools/PitchAnalyzer.StaticChecks/{Program.cs,PitchAnalyzer.StaticChecks.csproj}`
- 문서: `README.md`, `docs/{DevelopmentStatus,AnalysisAlgorithm,UnityIntegration,Stage6Report,PendingUnityTests}.md`

## 재현 방법과 남은 문제

```powershell
dotnet restore
dotnet build
dotnet test
dotnet run --project samples/PitchAnalyzer.Sample
dotnet run --project samples/PitchAnalyzer.Sample -- --suite --export BuildLogs/Stage6/Synthetic
dotnet run --project samples/PitchAnalyzer.Sample -- samples/video_a_landmarks.json samples/video_b_landmarks.json --production --filtered --export BuildLogs/Stage6/Comparison
dotnet run --project tools/PitchAnalyzer.StaticChecks -- UnityProject/Assets/PitchAnalyzer
```

현재 PC에서는 `dotnet` 대신 `%TEMP%/PitchAnalyzer-stage6-sdk/dotnet.exe`를 사용했습니다. 통합 명령은 `tools/validate-stage6.ps1 -DotNetExe <실행파일>`입니다. 이후 Unity 설치 PC의 명령·수동 확인 목록은 [PendingUnityTests.md](PendingUnityTests.md)에 있습니다.

규칙 기반 탐색은 다양한 투구폼·카메라 시점에 대한 일반화가 입증되지 않았습니다. 단일 인물 추적 오류를 전부 검출할 수 없고, 저 FPS에서 유효한 이벤트를 놓칠 수 있습니다. 실제 라벨에 의한 파라미터 조정·분리 평가가 필요합니다. 신뢰도 임계값은 경험적 규칙으로 아직 보정되지 않았습니다. 2D 투영으로 축회전·실제 보폭·절대 높이·구속을 계산할 수 없습니다. 긴 영상의 각도 시계열은 메모리와 Unity 그래프 정점 수에 제한이 있으므로 성능 검증이 남아 있습니다.

Unity API 컴파일, 패키지 복원, 실제 화면 배치·이벤트 이동·파일 저장·스켈레톤 표시, MP4 회귀와 Windows 실행 파일 검증은 전부 대기 상태입니다. 자동 스모크에는 새 데이터/패널 존재 검사만 추가됐으며 화면의 모든 상호작용을 검증하는 자동 UI 테스트는 아닙니다.
