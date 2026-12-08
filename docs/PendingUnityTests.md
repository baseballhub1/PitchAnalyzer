# Unity 검증 대기 목록

## 8단계 대시보드 — Unity 관련 전부 미실행

8단계 브랜치 `development/stage8-analysis-dashboard`를 사용합니다. 7단계 `8089a03`의 변경을 포함합니다. Unity **6000.0.85f2**, MediaPipeUnityPlugin **0.16.3**을 유지합니다. C# 테스트·Python·구문 검사·HTML 브라우저 성공은 Unity 컴파일/화면/Play Mode 성공을 뜻하지 않습니다.

```powershell
git switch development/stage8-analysis-dashboard
git pull --ff-only
powershell -ExecutionPolicy Bypass -File tools/validate-stage8.ps1
# Unity가 설치된 PC에서만 기존 의존성·컴파일·스모크·Windows 검사
powershell -ExecutionPolicy Bypass -File tools/validate-stage6.ps1 -PrepareVideoDependencies -BuildWindows
```

현재 환경에서는 Unity/Hub를 설치하지 않았습니다. `validate-stage8.ps1`은 Unity를 실행하지 않습니다. 기존 6단계 자동 스모크는 대시보드 전체 조작을 검증하지 않으므로 다음 수동 검증을 추가로 수행해야 합니다.

1. Core DLL과 샘플 동기화 후 MainScene을 엽니다. 필요하면 `Pitch Analyzer > Stage 8 > Prepare Dashboard`를 실행하고 씬을 저장합니다. 이 Editor 스크립트는 기존 참조를 유지하고 DashboardUI만 중복 없이 추가합니다. 자동 시작 경로도 같은 컴포넌트를 사용해야 합니다.
2. Core의 embedded HTML 리소스·DataContractJsonSerializer·LINQ·JSON 읽기가 Mono/선택한 Windows backend에서 동작하는지 전체 컴파일합니다. C# 9 구문 검사만 실행했으며 Unity API 해석은 아직 안 했습니다.
3. 홈/업로드/비교/관절/공/리포트/기록/설정 메뉴, 선택 색상, 공 데이터 없을 때 비활성화, 기존 Stage 6/7 설정 재표시, 재진입 시 UI 중복·MissingReference 여부를 확인합니다.
4. 기존 가상 A/B 분석에서 8개 카드/46개 행/6개 이벤트/22개 그래프를 `preview/dashboard.json` 및 C# 출력과 대조합니다. null은 측정 불가, 0은 실제 수치, 근거 점수는 확률이 아니어야 합니다. 단위·상태·실패 이유의 한국어 폰트/줄바꿈/스크롤을 점검합니다.
5. 실제 동일 원본 A/B와 서로 다른 FPS/VFR/슬로모션을 사용해 원본·시작·레그킥·착지·릴리스·진행률 정렬을 확인합니다. 이벤트 누락 모드는 비활성화되어야 합니다. 진행률 B/A 속도비와 실제 시간 모드의 1:1 재생을 구분합니다. 정지 탐색은 기존 FFmpeg 원본 프레임과 대조합니다.
6. 0.25/0.5/1/2배, 개별 재생/동시 재생·정지, 이전/다음 프레임, 이벤트 버튼, 재생 중 드리프트·끝 프레임·버퍼링·배속 미지원 코덱을 검사합니다. 비동기 FFmpeg 검사 중에는 잘못된 플레이어 위치를 재사용하지 않아야 합니다.
7. 스켈레톤/공 현재 위치/공 궤적/현재 각도 독립 토글, 1–3배 확대와 clipping을 확인합니다. 90/180/270도·반전에서 모든 오버레이 정합성을 확인합니다. Unity 확대 가장자리/레이아웃은 미검증입니다.
8. 각도/위치/구속/거리/검출 근거·비교 그래프의 축 라벨/범위/단위, null 구간 단절, 보간 점선/색상, 원본 프레임 provenance를 확인합니다. 긴 영상의 mesh/SVG 점 개수·성능·모바일 터치·해상도 변경은 추가 검증 대상입니다.
9. 좌완/우완 릴리스 산점도와 카메라 미확인 경고를 확인합니다. 충분한 보정 없는 구속 그래프가 비어 있고 픽셀 속도를 km/h로 표시하지 않아야 합니다. 손목–공 거리는 SHA-256·시간·해상도가 확인된 동일 원본만 사용해야 합니다.
10. 이름/메모/설정/보정/수동 수정 기록 저장·재시작 후 열기·재비교·미래 스키마 거부를 확인합니다. 기록을 열었을 때 이전 영상에 임의로 연결하지 않도록 이벤트/동기화 이동이 비활성화되어야 합니다. 원본 재연결은 동일 영상을 새로 분석합니다.
11. Unity에서 HTML/CSV/JSON을 내보내고 일반 브라우저에서 HTML을 엽니다. 생성 날짜·조건·46개 항목·그래프·신뢰도·실패 사유를 대조하고 이름/메모/영상명/카메라 식별자가 공유본에서 제외되는지 확인합니다.
12. Windows x64 빌드를 실제 실행하고 MP4·모델·FFmpeg·JSON·로컬 저장 권한을 검증합니다. Unity 모바일 슬롯 폭/메뉴/타이포그래피도 별도 기기에서 확인합니다.

아래 Stage 6/7 대기 항목도 현재 8단계 checkout에서 계속 수행합니다. 이전 단계로 checkout을 되돌리지 않습니다.

## 7단계 공 추적·구속 추가 검증 — 전부 미실행

7단계는 `development/stage7-ball-tracking`에서 개발했습니다. 현재 Unity/Hub를 설치하지 않았으며 아래 화면·API·빌드 검증은 수행하지 않았습니다. 아래의 6단계 대기 항목도 함께 확인해야 합니다. 과거 3~5단계의 Unity 실행 성공은 7단계 변경의 성공 기록이 아닙니다.

### 준비와 자동 검사

```powershell
git switch development/stage8-analysis-dashboard
git pull --ff-only
python -m venv .venv-stage7
.venv-stage7/Scripts/python.exe -m pip install -r python/requirements.txt
powershell -ExecutionPolicy Bypass -File tools/validate-stage7.ps1

# Unity 6000.0.85f2와 Windows Build Support가 설치된 PC에서만:
powershell -ExecutionPolicy Bypass -File tools/validate-stage6.ps1 -PrepareVideoDependencies -BuildWindows
```

7단계 검증 스크립트는 설치된 Unity도 실행하지 않고 .NET/Python 검증만 합니다. 기존 6단계 스크립트는 현재 checkout의 DLL·Unity 코드를 사용해 패키지 준비·기존 스모크·Windows 빌드를 수행합니다. MediaPipe는 0.16.3을 유지하고 Unity/Hub는 자동 설치하지 않습니다. 7단계 UI의 모든 기능을 검사하는 자동 Play Mode 테스트는 아직 없습니다.

- [ ] Unity에서 DataContractJsonSerializer·SHA256 API를 포함한 Core DLL 가져오기/전체 컴파일. C# 9 구문 36개 통과는 Unity 의미 검사를 대신하지 않습니다.
- [ ] 기존 MainScene/프리팹/6단계 패널이 유지되고 새 공 패널이 한 번만 생성되는지 확인.
- [ ] .NET 87개/Python 22개 및 6단계 회귀 재실행. 인공 영상 12개 재생성·JSON 왕복·구속 오차 요약 대조.
- [ ] 기존 가상 비교/MP4/MediaPipe IMAGE·VIDEO 회귀. 아래 6단계 명령도 참조.
- [ ] Windows x64에서 Core/DCS 역직렬화, MediaPipe DLL·모델, FFmpeg/FFprobe 포함 및 실제 실행. 다른 백엔드/스트리핑 사용 시 반사 직렬화 필드 보존 여부도 확인.

### 동일 원본과 공 표시

1. MP4를 A/B로 선택하고 기존 인체 분석을 먼저 실행합니다. 다음과 같이 같은 원본으로 공 JSON을 생성합니다. 실제 확인하지 않은 시간·정체성·보정 플래그는 지정하지 않습니다.

```powershell
$env:PYTHONPATH = "$PWD/python"
.venv-stage7/Scripts/python.exe -m ball_tracking track D:/videos/A.mp4 `
  BuildLogs/Stage7/A-ball.json --annotated BuildLogs/Stage7/A-tracked.mp4 --seed 320 180
```

2. 공 패널 A/B에 JSON 전체 경로를 붙여 넣고 불러옵니다. `sourceVideoId`와 선택한 MP4의 SHA-256이 같아야 합니다. 다른 영상·다시 인코딩한 영상·손상 JSON·지원하지 않는 버전/좌표계·해상도는 거부돼야 합니다. 실패 시 기존 결과의 처리와 오류 표시도 확인합니다.
3. 직접 검출은 녹색, 보간은 주황색, Missing은 현재 좌표가 없어야 합니다. 최근 64개 궤적, 결측/프레임 단절, 현재 번호·X/Y·근거 값을 Python JSON/추적 MP4와 대조합니다.
4. 재생/일시정지/원본 프레임 이동/VFR/90·180·270도 회전/반전에서 공·영상·스켈레톤 정합성을 확인합니다. 입력은 회전 전 디코딩 픽셀 좌표입니다. 스켈레톤 토글과 공 토글이 서로 영향을 주지 않아야 합니다.
5. 새 영상/회전·손 설정 변경 시 공 JSON이 무효화되는지, 인체 수동 보정/재계산 때 공 릴리스도 갱신되는지 확인합니다. 취소·재분석·초기화 후 이전 영상 궤적이 남으면 안 됩니다.

### 보정·구속·릴리스 UI

- [ ] 보정 선분 픽셀 길이, 실제 길이(m), 보정 원점 ID, 측정 프로토콜 ID, 촬영초/재생초, 픽셀 불확실성을 입력. UI 입력은 **거리 보정 적용**을 누를 때만 사용하며 JSON의 기존 보정은 그 전까지 유지됩니다.
- [ ] 고정 카메라·렌즈·공 운동 평면·전체 경로 축척 일정·촬영 시간·공 식별 확인 버튼은 기본 미확인입니다. 하나라도 부족하면 물리 단위 평균 구속이 측정 불가인지 확인합니다. 근거 없이 true로 바꾸면 안 됩니다.
- [ ] 경사/원근 영상은 단순 두 점 축척으로 처리하면 안 됩니다. 보정 대응점의 PlanarHomography JSON을 Python 입력에 제공한 뒤 가져오는 경로를 확인합니다. UI의 적용 버튼은 UniformPlaneScale로 새로 적용합니다.
- [ ] 무보정 픽셀 속도와 조건부 평면 m/s·km/h·mph, 사용 구간, 평균/초기 구간 정의와 실패 원인을 대조합니다. 큰 위치 오차·불명확한 배율에서는 물리 값을 표시하면 안 됩니다.
- [ ] 손목과 공의 동시 관측, 좌완/우완, 수동 관절 보정, 가려짐·누락, 점진적 분리, 시각 오프셋 불일치에 대해 BallTrackBasedEstimate/PoseBasedEstimate/Manual/Unavailable 상태와 분리 시간 구간을 확인합니다.
- [ ] 현재 프레임 수동 릴리스 지정/해제와 릴리스 이동 버튼 확인. 자세 분석 프레임이 없거나 해당 프레임이 없을 때는 이동 실패 원인을 표시해야 합니다.
- [ ] A/B 표의 16개 공 항목과 기존 30개 자세 항목이 함께 유지돼야 합니다. 보정 방식·프로토콜·시간 기준·좌표 원점·자동 구간·초기 시간 길이·릴리스 근거가 다르면 해당 차이는 비워야 합니다.
- [ ] `Application.persistentDataPath/Reports/ball-*.json`, `ball-*.csv` 저장 및 재파싱. 기존 자세 CSV/JSON 저장도 그대로 동작해야 합니다. 쓰기 불가 경로의 오류 표시를 확인합니다.
- [ ] 좁은/가로 해상도, 긴 경로·오류 문구·영문 지표, 입력 필드 붙여넣기와 스크롤 배치를 확인합니다. 큰 MP4의 동기 SHA/JSON 읽기·긴 영상 궤적 처리의 UI 지연도 측정합니다.

새 스크립트는 `Controllers/VideoSlotController.BallTracking.cs`, `UI/BallTrackingPanel.cs`, `Visualization/BallTrackOverlay.cs`입니다. 기존 슬롯의 partial을 확장하고 AppController가 패널을 런타임 생성합니다. 추가 Inspector 연결은 없고 씬/프리팹 파일도 변경하지 않았습니다. 원본 프레임·API·화면 연결의 실제 정상 동작은 아직 확인하지 않았습니다.

### 실제 성능 검증 대기

- [ ] 실제 투구 원본, 공 박스/중심·손 분리·포구 프레임 정답, 레이더 또는 다른 독립 속도 기준 확보.
- [ ] 우완/좌완·다양한 구종·카메라 각도·야간/조명 변화·작은 공·강한 블러·가림·포수/관중·흰 방해 물체·화면 이탈·VFR·슬로모션을 포함한 별도 평가셋 구성.
- [ ] 야구공 전용 모델 확보/학습/라이선스·클래스 매핑·ONNX 출력 계약 검증. 현재 제공되는 모델 가중치는 없습니다.
- [ ] seed 없이/seed로 시작했을 때 검출 정밀도·재현율·오추적·분리 프레임 구간 오차·측정 가능률·평균/초기 구속 오차를 분리 평가.
- [ ] 실제 보정 평면과 공 이동 평면 일치, 축척의 위치별 변화, 렌즈/카메라 이동, 비행 거리·시간 불확실성을 독립 검증.

인공 영상의 검출률과 속도 오차는 이 평가를 대체하지 않습니다. 현재 값은 확률로 보정되지 않은 근거점수이고, 조건부 평면 속도는 일반적인 3D/레이더 구속이 아닙니다.

## 6단계 검증 대기 목록

현재 PC에는 Unity/Hub가 없으며 설치하지 않았습니다. 아래 항목은 **미실행**입니다. 과거 3~5단계의 Unity 성공 기록은 이번 변경의 검증 결과가 아닙니다.

## 실행 준비

집 PC에 Unity **6000.0.85f2**와 Windows Build Support, .NET 10 SDK를 준비합니다. MediaPipeUnityPlugin은 **0.16.3**을 유지합니다. 이 저장소는 Unity/Hub를 자동 설치하지 않습니다.

```powershell
git switch development/stage8-analysis-dashboard
git pull --ff-only
dotnet --list-sdks
# 기존 로컬 패키지/모델/FFmpeg가 없다면 검증된 배포 자산도 내려받습니다.
powershell -ExecutionPolicy Bypass -File tools/validate-stage6.ps1 -PrepareVideoDependencies -BuildWindows
```

다른 경로의 Editor/SDK를 사용할 때:

```powershell
powershell -ExecutionPolicy Bypass -File tools/validate-stage6.ps1 `
  -UnityExe 'D:\Unity\6000.0.85f2\Editor\Unity.exe' `
  -DotNetExe 'C:\Program Files\dotnet\dotnet.exe' `
  -PrepareVideoDependencies -BuildWindows
```

Editor가 켜져 있다면 프로젝트를 닫고 실행합니다. `BuildLogs/stage6-validation.json`에서 PASS/SKIP/FAIL을 확인합니다. SKIP은 성공이 아닙니다. 잘못된 모델 해시, 버전 불일치, 실행한 빌드/테스트 실패는 FAIL입니다. Editor가 없으면 .NET 검증은 계속 실행하고 Unity 단계만 SKIP합니다. 자산 누락 시에도 Unity 단계가 SKIP되므로 모두 PASS인지 직접 확인해야 합니다.

## 자동 검증 대기

- [ ] Unity 패키지 복원, Core DLL 가져오기 및 Unity API를 포함한 전체 컴파일. C# 구문 검사만으로 이를 대체할 수 없습니다.
- [ ] 기존 `MainScene.unity`와 `MediaPipeTestScene.unity` 연결 보존. 씬 재생성이나 Inspector 추가 연결 없이 열리는지 확인.
- [ ] `validate-unity.ps1`의 기존 가상 비교·취소·재실행과 새 리뷰 패널/그래프/신뢰도 데이터 존재 검사.
- [ ] MediaPipe IMAGE/VIDEO 기존 회귀: `tools/validate-mediapipe.ps1`의 매개변수는 `Get-Help tools/validate-mediapipe.ps1 -Full`로 확인합니다. 기존 샘플 이미지/연속 이미지 입력이 필요합니다.
- [ ] MP4 재생·분석·수동 수정·취소·재실행·JSON 저장 회귀. 실제 투구 원본 두 개를 전달합니다.

```powershell
powershell -ExecutionPolicy Bypass -File tools/validate-stage6.ps1 `
  -ClipA 'D:\PitchVideos\right.mp4' -ClipB 'D:\PitchVideos\left.mp4' -BuildWindows
```

`validate-video.ps1 -Fixture`는 기존 비투구 회귀용 모드입니다. 위 일반 명령에는 지정하지 않습니다. MP4 자동 회귀 통과도 투구 정확도를 검증한 것은 아닙니다.

- [ ] Windows x64 빌드: `BuildLogs/Windows/PitchAnalyzer.exe` 실행, FFmpeg/FFprobe 복사, 네이티브 MediaPipe DLL·모델 포함 및 파일 열기 확인.

## 화면과 상호작용 검증 대기

1. **확장 비교표**: 30개 지표의 값·단위·차이, 수동 여부, 세 가지 새 2D 회전 대용 지표를 확인합니다. 측정 상세 버튼에서 네 가지 상태와 근거점수·원인·카메라 제한을 확인합니다. 기준이 다른 차이는 비워야 합니다.
2. **레이아웃**: 1080×1920, 좁은 세로 화면, 가로 화면에서 한글·긴 실패 문구·추가 행·버튼·그래프가 잘리거나 겹치지 않는지 확인합니다. 실행 전 화면 확인은 하지 못했습니다.
3. **타임라인**: A/B 각 6개 이벤트의 번호와 시간을 원본 영상에 대조합니다. 감지 실패 버튼은 비활성화돼야 합니다. 이벤트 버튼을 누르면 기존 FFmpeg 단일 프레임 경로로 해당 영상 위치를 표시해야 합니다. 누락 번호가 있는 JSON에서도 프레임 번호를 인덱스로 오인하지 않는지 확인합니다.
4. **각도 그래프**: A 팔꿈치/무릎과 B 팔꿈치/무릎의 네 선을 JSON `rawAngles`/`filteredAngles`와 대조합니다. 누락·번호 건너뜀·시간 역전·긴 간격에 선이 이어지지 않아야 합니다. 세로축 0~180°, 가로축은 각 영상 자체의 전체 시간에 대한 정규화 위치입니다. 두 영상을 이벤트 기준으로 정렬한 그래프가 아닙니다. 긴 영상에서 UI 메시 정점 한도·표시 속도도 검증합니다.
5. **원본/보정 전환**: 표·이벤트·그래프·저장이 동일 선택을 사용하고 원본 관절 JSON이 변하지 않아야 합니다. 새 분석/초기화 후 이전 결과가 남지 않아야 합니다.
6. **스켈레톤 ON/OFF**: A/B 동시에 토글, 재생·이벤트 이동·회전·반전·다시 분석에서도 좌표 정합성을 확인합니다.
7. **결과 저장**: `Application.persistentDataPath/Reports`에 UTF-8 CSV와 JSON이 저장되는지, JSON 파싱·결측 null·실패 사유·원본/보정 구분·네 가지 상태를 확인합니다. 쓰기 권한 오류가 UI에 표시돼야 합니다.
8. **상태 전환**: 분석 중 재설정, 취소, 연속 실행, 수동 관절/이벤트 수정 이후 버튼과 패널이 갱신되는지 확인합니다.

새 스크립트 `StageSixReviewUI`, `AngleTimelineGraphic`은 `AppController.Start()`가 런타임에 생성합니다. 추가 Inspector 연결은 없습니다. 기존 `slotA`, `slotB`, `table` 참조와 비교표의 기존 행 구조를 사용합니다. `.meta`를 포함했으며 기존 씬/프리팹 파일은 변경하지 않았습니다.

## 실제 투구 정확도 검증 대기

- [ ] 실제 우완·좌완, 슬라이드 스텝, 오버핸드·스리쿼터·사이드암, 카메라 시점별 원본 확보.
- [ ] 저 FPS, 서로 다른 FPS, 모션 블러, 가림, 잘린 시작/끝/신체, 카메라 흔들림, 여러 사람·대상 교체를 포함.
- [ ] 기존 `--evaluate <manifest> <tune|evaluation>`으로 분리된 수동 정답 라벨과 비교. 이벤트 프레임/시간 오차, 측정 불가율과 오검출을 기록. 평가 스키마는 AnalysisAlgorithm.md 기존 라벨 평가 절차 참고.
- [ ] 새 이상값 제거가 실제 빠른 관절 운동을 지우지 않는지, 보정 필터가 최고점과 릴리스를 이동시키는지 확인.
- [ ] 신뢰도 등급과 실제 오차 관계를 평가. 현재 점수는 규칙 기반 근거점수이며 정확도 확률로 제시하지 않습니다.

실제 구속·절대 높이·해부학적 3D 어깨/골반 회전은 측정하지 않습니다. 보정과 측정 근거가 없는 상태에서 추정값을 추가하면 안 됩니다.
