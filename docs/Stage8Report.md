# PitchAnalyzer 8단계 개발 보고

작업일: 2026-12-09 KST. 브랜치: [development/stage8-analysis-dashboard](https://github.com/baseballhub1/PitchAnalyzer/tree/development/stage8-analysis-dashboard). [이 브랜치 커밋 목록](https://github.com/baseballhub1/PitchAnalyzer/commits/development/stage8-analysis-dashboard).

## 기반과 보존 사항

원격 7단계 최신 커밋 **8089a039ef6b9927101bee2028874f206c670b17**을 확인하고 그 커밋에서 새 브랜치를 만들었다. main에서 재구현하지 않았다. 개발 전 C# **87 통과**, Python **22 통과**를 실행해 기록했다. 기존 테스트와 자세 30개·공 16개 지표, 기존 CSV/JSON·씬·프리팹을 유지했다.

Unity **6000.0.85f2**, MediaPipeUnityPlugin **0.16.3**, Core **.NET Standard 2.1**, 실행기/테스트 **.NET 10**을 유지했다. 현재 PC에 Unity/Hub를 설치하지 않았다. 기존 임시 경로의 SDK **10.0.404**와 Python 3.12 로컬 venv를 사용했다.

## 구현 결과

1. 홈/영상 업로드/투구 비교/관절 분석/야구공 분석/종합 리포트/분석 기록/설정의 다크 테마 화면. 선택 메뉴 표시, 공 데이터가 없는 메뉴 비활성화, HTML 화면 폭별 배치.
2. 핵심 8개 카드에 A/B/차이·단위·각각의 상태/근거 표시. 측정 불가는 null이며 실제 0과 구분한다. 성능·의학·부상 위험 점수는 만들지 않는다.
3. 기존 비교 엔진 30+16개 결과를 공통 DTO에 변환. 손목/무릎/발목 시계열은 기존 좌표 처리와 높이 측정 함수를 재사용했다. 분석 엔진을 JavaScript에 복제하지 않았다.
4. 원본 PTS 기반 원본 시간/투구 시작/최대 레그킥/앞발 착지/릴리스 추정/전체 진행률 6개 동기화 계획. 이벤트 누락 모드 비활성화, 서로 다른 FPS/VFR 대응, 진행률에서 두 동작 길이에 맞춘 배속비 제공.
5. 이벤트 시간·원본 프레임·근거, 자동/수동/낮은 근거/불가를 구분하는 타임라인과 이벤트 이동. HTML 로컬 영상 개별/동시 재생·정지·배속·프레임 이동·확대.
6. 관절 9개, 공 7개, 비교 6개 총 **22개 그래프 정의**. 선/막대/산점도·궤적, 누락 단절과 관측/보간 표시. 보정·정합성이 부족한 속도와 손목–공 거리는 비워 둔다.
7. 로컬 분석 ID·UTC 날짜·이름·메모·측정 설정·ROI·기준 신장·촬영 시간·공 보정/식별 조건·수동 수정·결과·스키마 버전 저장/열기/기록 간 A/B 재비교. 단위/basis가 다르면 기존 비교 엔진이 차이를 거부한다. 원본과 보정 좌표의 교차 비교도 자세 차이를 반환하지 않는다.
8. 인터넷/CDN 없는 독립 HTML 및 46개 통합 CSV/JSON. 공유본의 영상명·카메라/보정 식별자·이름·메모 제외. 공유본은 재비교에 필요한 원본 설정이 없음을 명시한다.
9. Unity용 화면/메뉴/데이터 바인딩/그래프/타임라인/동기화/각도·스켈레톤·공 위치/궤적 토글/확대/기록/리포트 코드와 Editor 설정 메뉴. 기존 업로드·플레이어·FFmpeg 정밀 프레임 검사·보정 패널을 연결했다. **Unity 작동 검증은 하지 않았다.**

그래프 목록과 단위는 [Visualization](Visualization.md), 화면·동기화 수식은 [DashboardDesign](DashboardDesign.md), 기록 스키마·공유 범위는 [AnalysisReport](AnalysisReport.md)에 상세히 설명한다.

## 실제 실행한 검증

| 검증 | 결과 |
|---|---|
| dotnet restore / build | 성공, 경고 0 / 오류 0. Core Release 빌드·Unity DLL 복사/해시 확인도 성공 |
| C# 단위 테스트 | **112 통과 / 0 실패 / 0 건너뜀**. 기존 87 + 신규 25 케이스 |
| Python 단위 테스트 | **27 통과 / 0 실패**. 기존 22 + C# 생성 HTML/JSON/CSV 교환 계약 5 |
| 기존 샘플 실행 | `dotnet run --project samples/PitchAnalyzer.Sample` 성공, 기존 12종 가상 자세 suite 실행·내보내기 성공 |
| 기존 공 영상 회귀 | 인공 MP4 **12종 × 61프레임**, Python 입력/추적 MP4 출력·원본 PTS·C# JSON 교환·속도 검사 성공 |
| 로컬 API | Python 표준 라이브러리로 **9개 검사 통과**. C# 분석, 설정/수정/기록, 재비교, 익명 HTML/JSON/CSV, 잘못된 스키마 400, 다른 Origin 쓰기 403 |
| 브라우저 조작 | Orca 실제 브라우저 **20개 검사 통과**. 8개 카드/46행/그룹 필터, JSON 업로드→C# 분석, 9+7 그래프, 기록 저장/열기/메모/재비교, 이전 영상 해제, 동기화 모드, 모바일 폭 |
| 영상 브라우저 검사 | 인공 **20/30 FPS H.264** 로컬 클립 디코딩, 개별 재생·동시 재생/정지, 릴리스 원본 PTS 이동. UI 검사용 자막 영상이며 투구 정확도 검증이 아님 |
| 오프라인 HTML | `file:///.../preview/dashboard.html`에서 **5개 검사 통과**. 카드/그래프, 미지원 작업 비활성화, C# 결과 JSON 불러오기, 외부 HTTP 요청 없음 |
| 화면·콘솔 | 데스크톱 1440px와 모바일 390px 스크린샷을 실제 확인. 검사 페이지 JavaScript 콘솔 항목 0 |
| Unity 정적 검사 | C# 9 구문 **40개 파일 / 오류 0**. Unity API 해석·컴파일 검사가 아님 |
| 실제 야구 영상 | **미검증**. 야구공 모델·레이더 대비 구속·릴리스 정확도 주장 없음 |
| Unity 컴파일/Play Mode/Windows x64 | **미실행** |

인공 영상 회귀의 사용 구간 평균 구속 최대 절대 오차는 **0.1364413m/s**, 초기 3구간 평균 최대 오차는 **1.3333333m/s**였다. 보정 없는 영상은 구속이 측정 불가였다. 이 값은 이전 알고리즘의 인공 좌표/영상 회귀 결과이며 실제 야구 영상 정확도가 아니다.

검사 중 발견한 잘못된 스키마의 HTTP 500 응답은 400으로 수정했다. 재생 검사는 너무 짧은 테스트 클립이 조작 전에 끝나는 문제를 긴 UI 전용 클립으로 바꾸고 재실행했다. 최종 통과 수는 수정 후 실제 실행 결과다.

로컬 증거: `BuildLogs/Stage8/Baseline/baseline.trx`, `python-baseline.xml`, `validation.log`(12종 영상 포함), `validation-final.log`, `Tests/stage8.trx`, `python-tests.xml`, `BallRegression/stage7-summary.json`, `api-checks.json`, `browser-checks.json`, `browser-offline-checks.json`, `browser-console.json`. 로그·테스트 영상·개인 기록은 Git에 올리지 않는다. 재생성 가능한 익명 가상 미리보기만 `preview/`에 포함한다.

## 실행과 추후 작업

바로 열기: [preview/dashboard.html](../preview/dashboard.html). 저장소에서 파일을 내려받아 일반 브라우저로 열면 된다.

```powershell
dotnet run --project tools/PitchAnalyzer.Dashboard -- --port 5088
# http://127.0.0.1:5088 / 영상 업로드에서 기존 관절 JSON 선택

powershell -ExecutionPolicy Bypass -File tools/validate-stage8.ps1 -RunStage7VideoSuite
# SDK/Python 경로가 PATH에 없으면 -DotNetExe / -PythonExe 지정
python python/verify_stage8.py  # 로컬 서버 실행 중
python tools/verify-stage8-browser.py --page <Orca-page-ID> --video-smoke
```

Unity가 설치된 PC에서는 이 8단계 브랜치에서 Core 동기화 후 MainScene을 열고, 필요 시 `Pitch Analyzer > Stage 8 > Prepare Dashboard`를 실행한다. 새 필수 Inspector 참조는 없으며 기존 연결을 자동 사용한다. [PendingUnityTests](PendingUnityTests.md)의 컴파일·레이아웃·재생·오버레이·기록·리포트·Windows 빌드 항목을 수행한다. 기존 자동 스모크만으로 8단계 UI 전체를 검증했다고 처리하지 않는다.

남은 문제는 Unity API/실행 환경 호환성, 모바일 Unity 레이아웃·터치·긴 영상 그래프 성능, 디코더별 seek/배속 오차, 실제 카메라 보정과 검출 모델 성능 검증이다. 동기화 슬라이더의 201개 위치는 UI 해상도이며 추가 관측 정밀도가 아니다. HTML 스켈레톤/공/관절 영상 오버레이는 제공하지 않고 Unity 코드에서 준비했다. HTML의 로컬 영상 선택은 원본 해시 검증이 아니며, 관절–공 정합성이 확인되지 않으면 거리 그래프를 만들지 않는다. 미래 기록 버전은 명시적으로 거부하며 자동 마이그레이션은 아직 없다.

## 변경 파일 목록

- `PitchAnalyzer.sln`
- `README.md`
- `UnityProject/Assets/PitchAnalyzer/Editor/DashboardSetup.cs`
- `UnityProject/Assets/PitchAnalyzer/Editor/DashboardSetup.cs.meta`
- `UnityProject/Assets/PitchAnalyzer/Scripts/Controllers/AppController.cs`
- `UnityProject/Assets/PitchAnalyzer/Scripts/Controllers/VideoSlotController.Dashboard.cs`
- `UnityProject/Assets/PitchAnalyzer/Scripts/Controllers/VideoSlotController.Dashboard.cs.meta`
- `UnityProject/Assets/PitchAnalyzer/Scripts/Controllers/VideoSlotController.cs`
- `UnityProject/Assets/PitchAnalyzer/Scripts/UI/DashboardChartGraphic.cs`
- `UnityProject/Assets/PitchAnalyzer/Scripts/UI/DashboardChartGraphic.cs.meta`
- `UnityProject/Assets/PitchAnalyzer/Scripts/UI/DashboardUI.cs`
- `UnityProject/Assets/PitchAnalyzer/Scripts/UI/DashboardUI.cs.meta`
- `UnityProject/Assets/PitchAnalyzer/Scripts/Visualization/BallTrackOverlay.cs`
- `docs/AnalysisReport.md`
- `docs/DashboardDesign.md`
- `docs/DevelopmentStatus.md`
- `docs/PendingUnityTests.md`
- `docs/Stage8Report.md`
- `docs/Visualization.md`
- `preview/dashboard.html`
- `preview/dashboard.json`
- `preview/report.csv`
- `python/tests/test_dashboard_contract.py`
- `python/verify_stage8.py`
- `samples/PitchAnalyzer.Sample/JsonPoseProvider.cs`
- `src/PitchAnalyzer.Core/Analysis/PitchAnalyzer.cs`
- `src/PitchAnalyzer.Core/Analysis/QualityAnalyzer.cs`
- `src/PitchAnalyzer.Core/Dashboard/DashboardBuilder.cs`
- `src/PitchAnalyzer.Core/Dashboard/DashboardGraphs.cs`
- `src/PitchAnalyzer.Core/Dashboard/DashboardInputSettings.cs`
- `src/PitchAnalyzer.Core/Dashboard/DashboardJson.cs`
- `src/PitchAnalyzer.Core/Dashboard/DashboardModels.cs`
- `src/PitchAnalyzer.Core/Dashboard/DashboardReport.cs`
- `src/PitchAnalyzer.Core/Dashboard/VideoSynchronization.cs`
- `src/PitchAnalyzer.Core/Dashboard/Web/dashboard.html`
- `src/PitchAnalyzer.Core/Models/MotionSample.cs`
- `src/PitchAnalyzer.Core/Models/PitchingMetrics.cs`
- `src/PitchAnalyzer.Core/PitchAnalyzer.Core.csproj`
- `tests/PitchAnalyzer.Tests/StageEightTests.cs`
- `tools/PitchAnalyzer.Dashboard/PitchAnalyzer.Dashboard.csproj`
- `tools/PitchAnalyzer.Dashboard/Program.cs`
- `tools/validate-stage8.ps1`
- `tools/verify-stage8-browser.py`
