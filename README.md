# PitchAnalyzer

8단계는 7단계 최신 `8089a03`을 기반으로 **다크 테마 대시보드·22개 그래프·6가지 A/B 동기화·로컬 분석 기록·독립 HTML 리포트**를 추가합니다. 기존 자세 30개·공 16개 항목을 유지합니다. Unity/Hub를 설치하지 않고 개발했으며 Unity UI·빌드는 미검증입니다.

- 바로 열기: [가상 데이터 HTML 미리보기](preview/dashboard.html) — 파일을 내려받아 브라우저에서 여세요. 인터넷/CDN이 필요 없습니다.
- [8단계 결과 및 검증](docs/Stage8Report.md), [대시보드 설계](docs/DashboardDesign.md), [그래프·단위·누락 처리](docs/Visualization.md), [기록·리포트 실행](docs/AnalysisReport.md)

```powershell
dotnet run --project tools/PitchAnalyzer.Dashboard -- --port 5088
# 브라우저: http://127.0.0.1:5088
# 영상 업로드 메뉴에서 samples/video_a_landmarks.json과 video_b_landmarks.json 선택
# 선택적 공 JSON: samples/ball_tracking_contract.json (별도 가상 표본)

powershell -ExecutionPolicy Bypass -File tools/validate-stage8.ps1
```

현재 C# **112 통과 / 0 실패**, Python **27 통과 / 0 실패**입니다. 자세한 테스트 범위와 Unity 설치 후 작업은 보고서 및 [검증 대기 목록](docs/PendingUnityTests.md)에 기록합니다. 아래 7단계 실행 방법도 유지합니다.

7단계는 기존 자세 분석 30개 지표에 **공 후보 추적과 조건부 구속 분석**을 추가합니다. Unity 없이 Python MP4→JSON/추적 MP4→C# 분석·A/B 비교를 실행할 수 있습니다. 기본 감지는 실험적 휴리스틱이며 실제 야구공 검출 모델/실제 영상 정확도는 미검증입니다. 거리·카메라·시간 근거가 없으면 실제 구속을 반환하지 않습니다.

- [7단계 결과·테스트·실행](docs/Stage7Report.md)
- [공 추적·JSON·선택적 ONNX 계약](docs/BallTracking.md)
- [구속 산식·보정·제한](docs/SpeedEstimation.md)
- [Unity 설치 후 검증 대기](docs/PendingUnityTests.md)

```powershell
python -m venv .venv-stage7
.venv-stage7/Scripts/python.exe -m pip install -r python/requirements.txt
powershell -ExecutionPolicy Bypass -File tools/validate-stage7.ps1
```

별도 SDK 경로는 `-DotNetExe`, Python은 `-PythonExe`로 전달합니다. Unity/Hub는 설치하지 않습니다. 7단계 완료 당시 기존 .NET 테스트 60개를 유지하며 C# 87개·Python 22개가 통과했습니다. 8단계 최종 결과는 위 보고서를 참고하세요. Unity UI·빌드와 실제 투구 구속 검증은 남아 있습니다.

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


## 9단계 영상 분석 보정

9단계 영상 업로드, A/B 보정 및 재현 가능한 검증 절차는 [9단계 보고서](docs/Stage9Report.md)를 참고하세요. 로컬 대시보드는 기존 관절 JSON과 선택적 MediaPipe 영상 입력을 지원합니다.

## 10단계 투구 자세와 코칭

종합 분석, 투구 자세, 구속 및 공 궤적, A/B 비교와 코칭 리포트를 로컬 대시보드에서 확인할 수 있습니다. 구간별 근거와 실제 영상 검증 방법은 [10단계 보고서](docs/Stage10Report.md)에 있습니다.

## 11단계 선수 데이터베이스와 성장 추적

로컬 대시보드에서 선수 프로필, 훈련 세션과 투구를 SQLite에 저장하고 촬영 조건별로 성장 추세를 비교할 수 있습니다. 저장 위치, 기존 결과 가져오기, 백업과 검증 방법은 [11단계 보고서](docs/Stage11Report.md)를 참고하세요.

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
