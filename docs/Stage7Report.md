# PitchAnalyzer 7단계 개발 보고

작업일: 2026-12-09 KST. 개발 브랜치: [`development/stage7-ball-tracking`](https://github.com/baseballhub1/PitchAnalyzer/tree/development/stage7-ball-tracking).

## 기반과 환경

6단계 브랜치 `development/stage6-headless-analysis`의 **5fe7e2f**에서 새 브랜치를 만들었습니다. 6단계 변경이 없는 main에서 시작하지 않았습니다. 변경 전 기존 테스트 60개를 실행해 60 통과·0 실패를 확인했습니다. 기존 자세 Metric 30개, 신뢰도, 각도 시계열, CSV/JSON, 씬/프리팹과 테스트는 유지했습니다.

Unity **6000.0.85f2**, MediaPipeUnityPlugin **0.16.3**, Core **.NET Standard 2.1**, 콘솔/테스트 **.NET 10**을 유지합니다. 현재 PC에는 Unity/Hub가 없고 설치하지 않았습니다. SDK는 6단계에서 준비한 임시 경로의 .NET **10.0.404**를 사용했습니다. Python 3.12.10과 로컬 venv를 사용했고 requirements 설치를 실행했습니다: OpenCV 5.1.0, NumPy 2.4.4, PyAV 17.1.0, pytest 9.2.0.

## 구현한 기능

- Unity 독립형 Python 모듈: MP4 입력, 원본 디코딩 번호/PTS/time_base, 선택적 PNG 프레임 추출, 후보 감지, Kalman 연결, 짧은 누락 보간, JSON과 궤적 표시 MP4 출력.
- 기본 감지는 밝고 작은 이동 물체 후보를 만드는 **실험적 휴리스틱**입니다. ONNX 객체 탐지 어댑터를 추가했지만 야구공 전용 모델은 제공하지 않았습니다. 일반 모델만으로 성능이 확보됐다고 가정하지 않았습니다.
- 직접 검출/보간/누락과 Kalman 좌표를 구분합니다. 모호한 후보·긴 추적 손실·화면 밖 위치를 임의로 채우지 않습니다. 다른 대상에 자동 재연결하지 않습니다.
- C# 공 분석: Python JSON 검증, 손목–공 분리 구간 추정, 자세 기반 폴백, 수동 지정, 보정된 평면 릴리스 위치, 픽셀 속도와 물리 단위 추정 분리.
- 거리 보정 세 가지: 일정한 평면 축척, 평면 호모그래피, 외부에서 확인한 실제 릴리스~포구 비행 경로 길이. 부족한 조건에서는 물리 단위 구속을 반환하지 않습니다. 보정 대응점으로 호모그래피 JSON을 만드는 Python 명령도 제공합니다.
- 평균 구속과 조건부 초기 3구간 평균을 분리하고 m/s·km/h·mph를 지원합니다. 원본 PTS와 명시적 슬로모션 배율을 사용합니다. 초기 추정은 정확한 순간 초기 속도나 레이더 측정이 아닙니다.
- 별도 BallMetric **16개**와 A/B/차이 구조, 측정 근거/프로토콜/구간이 다른 차이 차단, 공 전용 CSV/JSON 저장. 기존 자세 출력은 그대로 유지합니다.
- Unity 코드 준비: 동일 원본 SHA-256 확인 후 JSON 가져오기, 현재 공 위치·궤적과 ON/OFF, 보정 길이·시간 배율·확인 조건 UI, 구속/실패 원인, 공 릴리스 수동 지정/해제·이동, A/B 비교와 저장.

## 기존 기능 개선과 보수적인 처리

기존 인체 분석을 다시 구현하지 않고 별도 BallTracking 모듈로 확장했습니다. 보간을 감지 성공으로 세지 않고 공의 직접 관측 검출률과 보간 포함 추적률을 구분했습니다. 영상 일부에서만 유효한 궤적이 있으면 해당 구간의 평균과 사용 프레임을 명시합니다. 평균 구간이 실패해도 보정 위치와 유효한 초기 구간 계산을 막지 않습니다.

분리 추정은 좌완/우완과 수동 관절 보정을 반영하고, 마지막 가까운 손목–공 관측부터 처음 확인된 분리까지 구간을 반환합니다. 중간 거리 단계를 거쳐 서서히 분리되는 경우도 처리합니다. 공이 손에 가려져 가까운 관측이 없으면 자세 기반 추정 또는 측정 불가로 남깁니다.

거리 보정 없는 픽셀 속도를 구속으로 표시하지 않습니다. 전체 경로의 일정 축척을 확인하지 않은 두 점 보정, 불명확한 촬영 배율, 확인하지 않은 공 식별, 다른 카메라 원점과 다른 구간의 차이도 차단합니다. 위치 민감도가 측정 이동의 절반 이상이면 평균 구속은 불가입니다.

## 실제 실행 결과

| 항목 | 결과 |
|---|---|
| 기준 회귀 | 기존 60개 통과·0 실패 |
| dotnet restore/build | 성공, 경고 0·오류 0 |
| C# 테스트 | **87 통과 / 0 실패 / 0 건너뜀**: 기존 60 + 신규 27 |
| Python 테스트 | **22 통과 / 0 실패** |
| 기존 기본 콘솔·6단계 가상 묶음 | 실행 성공, 기존 30개 지표/각도/신뢰도/저장 경로 회귀 |
| 인공 영상 입력/출력 | 12개, 각 61프레임. 추적 MP4 재디코딩·표시 시간 대조 성공 |
| Python→C# JSON 교환 | 인공 영상 12개 실제 출력 파일을 Core의 동일 reader로 읽어 비교/저장 성공 |
| 알려진 좌표 기반 계산 | 일정 속도, VFR, 슬로모션의 40m/s 계산을 C# 테스트에서 9자리 소수 정밀도로 대조 |
| Unity 정적 검사 | C# 9 구문 36개 파일, 오류 0. Unity 타입/API 의미 검사는 포함하지 않음 |
| PowerShell | 도구 스크립트 구문 오류 0, validate-stage7.ps1 실제 실행 성공 |
| Core DLL | Release 빌드·기존 Unity Plugins 복사 및 해시 확인 성공 |
| Unity 컴파일/Play Mode/Windows 빌드 | **미실행 / SKIP** |
| 실제 야구공 영상·구속 정확도 | **미검증** |
| 실제 ONNX 모델 추론 | **미실행**. 모델 부재/출력 계약 검사는 단위 테스트 |

초기 구현에서 C# 지역 변수 초기화 오류를 수정했습니다. 위치 오차가 이동보다 큰 경우를 측정 불가로 강화하면서 테스트 입력의 중간/과도한 오차 조건을 구분해 수정했습니다. 최종 위 테스트는 모두 실제 재실행 결과이며 실패를 성공으로 기록하지 않았습니다.

### 인공 영상 결과

모든 영상은 검은 계열 단순 배경·흰 공 형태의 **가상 영상**이며 seed를 알려준 상태입니다. 시간·보정·식별 확인은 생성 조건으로 알고 있으므로 true로 설정했습니다. 실제 영상이나 모델 성능 검증이 아닙니다. 감지율 100%도 이 통제된 입력에서의 결과입니다. 아래 평균은 C#이 실제 선택한 직접 관측 구간에 대응하는 원본 실수 좌표 경로의 기준 평균과 비교했습니다.

| 상황 | 직접 검출률 | 미검출 수 | 기준 평균 m/s | 계산 평균 m/s | 절대 오차 m/s |
|---|---:|---:|---:|---:|---:|
| 일정 속도 | 100% | 0 | 40.0000 | 40.0000 | 0 |
| 감속 | 100% | 0 | 34.0000 | 34.0000 | <1e-12 |
| 곡선 | 100% | 0 | 40.5692 | 40.7057 | **0.1364** |
| 공 없음 | 0% | 61 | — | 측정 불가 | — |
| 중간 2개 프레임 누락 | 96.72% | 2 | 40.0000 | 40.0000 | 0 |
| 정지·이동 흰 방해 물체 | 100% | 0 | 40.0000 | 40.0000 | 0 |
| 60 FPS | 100% | 0 | 40.0000 | 40.0000 | 0 |
| VFR | 100% | 0 | 40.0000 | 40.0000 | 0 |
| 4배 슬로모션 | 100% | 0 | 40.0000 | 40.0000 | 0 |
| 거리 보정 없음 | 100% | 0 | — | 측정 불가 | — |
| 화면 밖으로 이탈 | 73.77% | 16 | 60.0000 | 60.0000 | <1e-12 |
| 짧은 가로 블러 | 100% | 0 | 40.0000 | 40.0000 | 0 |

중간 누락은 보간 포함 추적률 100%이지만 직접 검출률은 96.72%이며, 구속은 보간을 제외한 17~60번 구간을 선택했습니다. 화면 밖 이탈은 0~44번 관측만 사용하고 나머지 16개는 결측으로 남겼습니다. 전체 비행 평균으로 해석하면 안 됩니다. 곡선 오차는 주로 픽셀 양자화가 표본 경로 길이를 늘리는 영향이며 감지·보정 정확도를 입증하지 않습니다.

최대 평균 절대 오차는 **0.1364413m/s ≈ 0.4912km/h (해당 기준의 약 0.336%)**입니다. 초기 3구간의 최대 절대 오차는 화면 이탈 영상의 **1.3333333m/s = 4.8km/h (약 2.22%)**입니다. 그 영상 초기 기준은 60m/s, 계산은 58.6667m/s입니다. 감속 영상 초기 3구간은 기준 39.7m/s·계산 40.0m/s로 0.3m/s 오차입니다. 짧은 구간의 양자화·표본 한계를 숨기지 않으며 정확한 순간 초기 속도로 보고하지 않습니다. 인공 영상에서 계산된 구속 등급도 후보 근거가 낮아 모두 LowConfidence입니다.

### 결과 파일

- `BuildLogs/Stage7/validation.log`, `Baseline/stage7-baseline.trx`, `TestResults/stage7.trx`, `python-tests.xml`
- `BuildLogs/Stage7/Synthetic/*.{mp4,json}` 및 `*-tracked.mp4`, `*-truth.json`
- `BuildLogs/Stage7/Synthetic/stage7-summary.json`: 검출률·기준/계산 속도·평균/초기 오차·사용 구간
- `BuildLogs/Stage7/Synthetic/csharp/<상황>/ball-comparison.{json,csv}`, `console.txt`
- `BuildLogs/Stage7/Stage6Regression`: 기존 가상 자세 분석 저장 결과

영상/로그/venv/DLL은 .gitignore 대상이며 재현 명령과 정적 회귀 JSON만 커밋합니다.

## 실행과 테스트

```powershell
python -m venv .venv-stage7
.venv-stage7/Scripts/python.exe -m pip install -r python/requirements.txt
$env:PYTHONPATH = "$PWD/python"

dotnet restore
dotnet build
dotnet test
dotnet run --project samples/PitchAnalyzer.Sample
.venv-stage7/Scripts/python.exe -m pytest python/tests -q
.venv-stage7/Scripts/python.exe -m ball_tracking synthetic BuildLogs/Stage7/Synthetic
.venv-stage7/Scripts/python.exe python/verify_stage7.py --dotnet dotnet --output BuildLogs/Stage7/Synthetic

# 전체 검증: 기존 6단계 회귀·Python·실제 JSON 교환·구문 검사·DLL 동기화 포함
powershell -ExecutionPolicy Bypass -File tools/validate-stage7.ps1
```

현재 PC의 기본 dotnet에는 SDK가 없으므로 마지막 명령에는 `-DotNetExe "$env:TEMP/PitchAnalyzer-stage6-sdk/dotnet.exe"`를 전달했습니다. 다른 Python은 `-PythonExe <venv의 python.exe>`로 지정합니다. SDK가 없으면 Python 검증은 진행하고 C# 실행은 SKIP합니다. 의존성은 requirements로 별도 준비하며 스크립트는 Unity/Hub를 설치하지 않습니다.

실제 입력·모델·JSON은 [BallTracking.md](BallTracking.md), 보정 산식·단위·A/B 차이 조건은 [SpeedEstimation.md](SpeedEstimation.md)를 참고하세요.

## Unity와 남은 기술적 문제

Unity 화면은 코드만 작성했습니다. 동일 MP4 해시 검사, JSON/DCS 역직렬화, 회전/반전·프레임/PTS 정합성, 궤적/현재 위치, 거리 입력·확인 버튼, 구속/원인/차이, 손목과의 결합, 파일 저장, Play Mode·Windows 빌드는 모두 미검증입니다. 새 Inspector 연결 없이 AppController가 패널을 생성하고 기존 슬롯을 사용합니다. 확인 절차는 [PendingUnityTests.md](PendingUnityTests.md)에 있습니다.

실제 검출 모델과 실제 투구·구속 정답이 없습니다. 조명/복잡한 배경/공과 비슷한 물체/포수/손 가림/강한 블러/작은 공에서 정확도가 확보되지 않았습니다. 긴 추적 단절 이후 재식별·카메라 움직임 보정·자동 렌즈/3D 보정은 지원하지 않습니다. 투영된 2D 보정을 일반적인 3D 공 속도로 해석하면 안 됩니다. 보정/식별 확인은 사용자의 근거에 의존합니다. 위치 민감도는 카메라·거리·모델 오차를 포괄하는 통계적 오차가 아닙니다.

Python 분석은 스트리밍 디코딩하되 프레임별 JSON 자료를 메모리에 보관하며 표시 MP4는 원본을 다시 읽어 인코딩합니다. 장시간 처리 메모리·코덱 다양성·UI 응답성은 후속 검증 대상입니다. Unity 파일 해시 대조와 JSON 읽기는 현재 동기 코드로 대형 파일에서 멈춤이 있을 수 있습니다. 프레임 누락 뒤 기본 평균 구간이 바뀌면 차이를 차단하지만 명시적 구간의 의미는 프로토콜 ID를 올바르게 관리해야 합니다.

## 변경 파일 목록

- `.gitignore`, `README.md`
- `python/requirements.txt`, `python/verify_stage7.py`
- `python/ball_tracking/{__init__,__main__,detectors,tracker,video,synthetic,calibration}.py`
- `python/tests/test_tracking.py`
- `src/PitchAnalyzer.Core/BallTracking/{BallModels,BallTrackJson,BallReleaseDetector,SpeedEstimator,BallAnalyzer,BallComparisonAnalyzer,BallReportExporter}.cs`
- `samples/PitchAnalyzer.Sample/{Program.cs,BallConsole.cs,PitchAnalyzer.Sample.csproj}`, `samples/ball_tracking_contract.json`
- `tests/PitchAnalyzer.Tests/StageSevenTests.cs`
- `UnityProject/Assets/PitchAnalyzer/Scripts/Controllers/{AppController,VideoSlotController,VideoSlotController.BallTracking}.cs`
- `UnityProject/Assets/PitchAnalyzer/Scripts/UI/BallTrackingPanel.cs`, `Scripts/Visualization/BallTrackOverlay.cs`와 새 스크립트 3개의 `.meta`
- `tools/validate-stage7.ps1`
- `docs/{Stage7Report,BallTracking,SpeedEstimation,DevelopmentStatus,PendingUnityTests}.md`
