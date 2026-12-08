# PitchAnalyzer

두 투구의 프레임별 자세 좌표를 독립적으로 분석한 뒤 시간, 높이, 보폭, 각도를 비교하는 Unity 설치 전 C# 프로젝트입니다. 가상 JSON 두 개로 분석 흐름을 확인할 수 있게 구성했습니다.

## 프로젝트 구성

| 경로 | 내용 |
|---|---|
| `PitchAnalyzer.sln` | 코어, 샘플 실행기, 테스트 솔루션 |
| `src/PitchAnalyzer.Core/` | .NET Standard 2.1 분석 엔진, 관절·프레임 모델, 공급자 및 분석 인터페이스 |
| `samples/PitchAnalyzer.Sample/` | JSON 입력과 A·B 비교표를 제공하는 .NET 10 콘솔 실행기 |
| `samples/video_a_landmarks.json`, `samples/video_b_landmarks.json` | 가상 우투수·좌투수 좌표 |
| `tests/PitchAnalyzer.Tests/` | 알고리즘과 실패 경로를 다루는 xUnit 테스트 |
| `docs/` | [구조](docs/Architecture.md), [알고리즘](docs/AnalysisAlgorithm.md), [Unity 연결](docs/UnityIntegration.md), [검증 상태와 가상 비교표](docs/DevelopmentStatus.md) |
| `.gitignore` | 빌드 및 테스트 산출물 제외 |

## 실행 및 테스트

Windows에는 CPU 아키텍처에 맞는 .NET 10 **SDK**가 필요합니다. 2단계에서는 임시 경로의 SDK 10.0.404로 빌드 및 테스트를 확인했습니다. [Microsoft의 Windows 설치 안내](https://learn.microsoft.com/en-us/dotnet/core/install/windows)

```powershell
cd PitchAnalyzer
dotnet --list-sdks
dotnet restore
dotnet build
dotnet test
dotnet run --project samples/PitchAnalyzer.Sample
```

경로를 인자로 두 개 지정하면 동일한 스키마의 다른 JSON 파일을 읽습니다.

```powershell
dotnet run --project samples/PitchAnalyzer.Sample -- samples/video_a_landmarks.json samples/video_b_landmarks.json
```

출력의 릴리스는 자세에서 계산한 추정 시점입니다. 거리와 각도는 영상 평면에 투영된 값이며, 높이와 상대 보폭은 고정된 화면상 신장 대용치에 대한 비율입니다. 값이 없으면 `Unavailable`을 표시하며 비교 차이도 비워 둡니다.


## Unity 통합

6단계는 Unity 없이도 Core·콘솔·가상 데이터 검증을 진행할 수 있습니다. Unity/Hub를 자동 설치하지 않습니다. 현재 검증 결과는 [6단계 보고서](docs/Stage6Report.md), Unity 설치 후 확인할 항목은 [검증 대기 목록](docs/PendingUnityTests.md)에 있습니다.

```powershell
dotnet run --project samples/PitchAnalyzer.Sample -- --suite --export BuildLogs/Stage6/Synthetic
dotnet run --project samples/PitchAnalyzer.Sample -- samples/video_a_landmarks.json samples/video_b_landmarks.json --production --filtered --export BuildLogs/Stage6/Comparison
powershell -ExecutionPolicy Bypass -File tools/validate-stage6.ps1
```

결과에는 30개 지표, 이벤트 번호·시간, 항목별 상태·근거점수·실패 원인이 포함됩니다. 점수는 정확도 확률이 아니며 가상 검증은 실제 투구 정확도 검증과 구분합니다. Unity UI·앱 빌드는 설치 후 별도로 검증해야 합니다.

2단계 Unity 자산은 `UnityProject/`에 있습니다. Unity 6 프로젝트 생성, DLL 동기화, 가상 데이터 버튼 검증은 [Unity 연동 문서](docs/UnityIntegration.md)를 참고하세요.

3단계 MediaPipe의 로컬 패키지와 모델은 [배포 자산](docs/MediaPipeAssets.md), 이미지 및 연속 프레임 실행은 [검증 절차](docs/MediaPipeVerification.md)를 참고하세요.
