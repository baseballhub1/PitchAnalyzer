# Unity 연동

## 6단계 — Unity 없는 개발과 추후 검증

현재 PC에서는 Unity/Hub를 설치하거나 실행하지 않았습니다. 아래 과거 단계 기록은 이번 UI 변경의 검증 결과가 아닙니다. 이번 코드의 Editor 컴파일·Play Mode·패키지 복원·Windows 빌드·실제 화면 배치는 모두 대기 상태입니다.

```powershell
# Unity 없는 PC: .NET 검증과 DLL/표본 동기화, 자산 점검만 수행
powershell -ExecutionPolicy Bypass -File tools/validate-stage6.ps1 -DotNetExe '<.NET 10 SDK의 dotnet.exe>'

# Unity가 설치된 PC: 로컬 MediaPipe/모델/FFmpeg 준비와 Windows 빌드까지
powershell -ExecutionPolicy Bypass -File tools/validate-stage6.ps1 -PrepareVideoDependencies -BuildWindows
```

Unity/SDK가 없으면 해당 단계는 SKIP으로 기록하고 계속 진행합니다. Unity/Hub는 이 스크립트가 설치하지 않습니다. `-PrepareVideoDependencies`를 지정했을 때만 기존 자산 설치 스크립트로 MediaPipe **0.16.3**, 모델과 FFmpeg/FFprobe를 받습니다. 프로젝트 Unity **6000.0.85f2**와 다른 Editor는 사용하지 않습니다. 이미 가진 자산은 해시/버전을 확인합니다. `BuildLogs/stage6-validation.json`의 SKIP을 성공으로 해석하면 안 됩니다.

### 새 UI 연결

- 기존 `AppController`, 두 `VideoSlotController`, 비교표의 직렬화 참조와 씬/프리팹은 유지했습니다.
- `AppController.Start()`가 `StageSixReviewUI`를 만들며 기존 비교표 아래에 런타임 패널을 붙입니다. `AngleTimelineGraphic`은 패널 안에 생성합니다. **새 Inspector 연결은 없습니다.** 기존 표 행의 Metric/A/B/Difference 자식 구조와 한글 글꼴을 사용합니다.
- 비교표는 기존 핵심 9행과 팔 각도 행을 보존하고 확장 항목을 추가합니다. 측정 상세 버튼에는 항목별 상태·근거점수·원인·2D 제한을 표시합니다.
- 리뷰 패널의 원본/보정 전환이 표·타임라인·그래프·저장 대상을 함께 바꿉니다. A/B의 각 이벤트 버튼은 프레임 번호를 영상 리스트에서 찾고 기존 FFmpeg 프레임 미리보기로 이동합니다. 가상 입력에는 재생 영상이 없어 타임라인만 표시합니다.
- 그래프는 팔꿈치/앞무릎 네 선입니다. 수직 0~180°, 수평은 각 영상 전체 시간의 정규화 위치이며 이벤트 정렬을 하지 않습니다. 누락 관절·프레임 번호·시간 단절에서는 선을 끊습니다. 다른 각도 시계열은 JSON/공유 모델에서 사용할 수 있습니다.
- 스켈레톤 버튼은 두 영상 오버레이를 동시에 켜고 끕니다.
- 결과 저장은 `Application.persistentDataPath/Reports`에 시간+고유 ID의 CSV/JSON을 생성합니다. 기존 관절 JSON 저장 기능은 유지합니다. 저장 오류는 패널에 표시합니다.

Core의 `ComparisonViewModel`과 `AnalysisExporter`는 Unity API가 없는 공유 코드입니다. 표/패널은 이를 읽는 화면 제어 코드입니다. 동기화한 Core DLL이 없으면 Unity 컴파일이 안 되므로 먼저 `tools/sync-core.ps1`을 실행합니다. 6단계 통합 스크립트가 이를 자동으로 수행합니다.

설치 후 실행 순서, 자동 검사와 수동 UI/실제 영상 확인 목록은 [PendingUnityTests.md](PendingUnityTests.md), 현재 결과는 [Stage6Report.md](Stage6Report.md)에 있습니다. 이번 C# 9 구문 검사는 Unity 타입/API·패키지·렌더링 검증을 포함하지 않습니다.

## 2단계 실행

Unity 6 Editor와 Windows용 .NET 10 SDK를 준비합니다. 활성 Unity 라이선스와 초기 uGUI 패키지 가져오기가 필요할 수 있습니다. 프로젝트가 열려 있으면 닫고, 저장소 루트에서 실행합니다.

```powershell
.\tools\setup-unity.ps1
.\tools\validate-unity.ps1
```

설치 경로 자동 검색에 실패하면 `-UnityExe`에 `Unity.exe`, `-DotNetExe`에 `dotnet.exe` 절대 경로를 전달합니다. PowerShell 기본 정책에서 로컬 스크립트가 차단되면 설정을 영구 변경하지 않고 `powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\tools\setup-unity.ps1` 형식으로 현재 실행에만 적용할 수 있습니다.

첫 실행 때는 임시 프로젝트에서 Unity가 기본 설정을 생성합니다. 빈 항목만 대상 폴더에 가져오고, uGUI 등의 필요 패키지 항목이 빠져 있으면 패키지 매니페스트에 추가합니다. 초기 씬 생성기는 Unity API로 제품명, 2D 기본 모드, 세로 화면, .NET Standard API 프로필을 설정합니다. 이미 저장된 `MainScene.unity`는 유지합니다. Unity 프로그램을 중복 실행하지 않도록 프로젝트 잠금과 실행 중인 프로세스의 프로젝트 경로를 확인합니다. 배치 로그는 `BuildLogs/`에 저장합니다. [Unity Editor 명령줄 인자](https://docs.unity3d.com/6000.0/Documentation/Manual/EditorCommandLineArguments.html)

1. Unity Hub에서 `UnityProject`를 추가해 열고 `Assets/PitchAnalyzer/Scenes/MainScene.unity`를 엽니다.
2. Game 뷰에서 세로 비율로 Play를 실행하고 **가상 데이터 테스트**를 누릅니다. 분석 상태, 가상 데이터 표기, 비교 결과 9행을 확인합니다. 영상 업로드·재생·정지·프레임 이동·제거와 실제 비교 시작은 준비 상태로 비활성화되어 있습니다.
3. 좁은 세로 해상도에서 두 영상 카드, 표 글자 줄바꿈, 스크롤, 한국어 글꼴을 확인합니다. 배치 검증은 가상 데이터 버튼, 중복 호출, 실행 중 초기화, 재실행, 결과표와 Canvas 설정을 확인합니다. 그래픽 표면이 없는 배치 환경의 레이아웃은 Game 뷰 확인이 필요합니다.
4. 코어를 수정하면 `.\tools\sync-core.ps1`로 Release DLL과 두 표본을 다시 복사합니다. Unity 폴더에는 DLL만 가져오며 코어 C# 소스는 원래 솔루션에 둡니다. DLL이 없으면 Unity에 스크립트 컴파일 오류가 표시되므로 먼저 동기화를 실행합니다.

## 2단계 코드 연결

- `SamplePoseProvider`는 `Resources/Samples`에서 가상 JSON을 읽습니다. Unity의 `JsonUtility`가 직렬화할 수 있는 필드형 DTO를 사용하고 기존 속성 기반 코어 모델로 변환합니다. 누락된 선택 시간·Presence는 nullable로 옮깁니다. 신뢰도가 낮거나 누락된 관절은 정상 데이터와 함께 코어로 전달해 항목별 분석을 유지합니다. [JsonUtility API](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/JsonUtility.FromJson.html)
- `AppController`는 A·B 분석을 순서대로 요청하고 `ComparisonController`로 표를 그립니다. 취소 토큰과 요청 인스턴스로 초기화 이전의 응답을 차단합니다. 코어 분석은 동기 API이므로 이미 시작한 개별 계산은 마친 뒤 취소됩니다. UI는 새 요청과 이전 요청을 구분합니다.
- UI에는 오프라인에서 표시할 수 있도록 Noto Sans CJK KR OTF와 OFL 라이선스를 포함했습니다. 1080 × 1920 기준 Canvas, 세로 스크롤, 16:9 미리보기, A·B·차이 열을 사용합니다. 항목별 실패와 단계별 진단은 표 하단의 상세 버튼에서 확인합니다. [Noto Sans CJK 원본](https://github.com/notofonts/noto-cjk/tree/Sans2.004)

## 3단계 MediaPipe 통합

Unity 6 `6000.0.85f2`에서 프로젝트를 열어 컴파일하고, 0.16.3 임베디드 패키지와 Lite·Full·Heavy 모델을 설치했습니다. Windows x64 빌드와 Editor 테스트를 실행했습니다. 설치 파일은 필요한 경우 스크립트에서 다시 복원할 수 있습니다.

```powershell
.\tools\validate-mediapipe.ps1 -BuildWindows
.\tools\validate-mediapipe.ps1 -PoseImage 'C:\my-poses\single.jpg' -PoseSequence 'C:\my-poses\sequence.json'
```

- Unity에서 `Assets/PitchAnalyzer/Scenes/MediaPipeTestScene.unity`를 열고 Play를 누릅니다. 파일 선택, 모델 선택, 분석 시작, 관절 신뢰도 표시와 JSON 저장을 사용할 수 있습니다. VIDEO는 번호를 맞춘 이미지 폴더나 프레임 번호와 초 단위 시간을 담은 JSON을 받습니다.
- CPU·Full·IMAGE·1명·마스크 해제가 기본입니다. 이미지와 월드 좌표는 별도 목록에 저장하며, 추론 후 돌려놓은 원본 이미지 좌표와 방향 메타데이터를 코어에 전달합니다. 표시 단계는 같은 방향 변환을 이미지와 관절에 적용하고 종횡비를 보존합니다.
- `-BuildWindows` 출력은 `BuildLogs/Windows/PitchAnalyzer.exe`입니다. 실행 진입점은 기존 메인 비교 씬입니다. 별도 MediaPipe 검증 씬은 Editor에서 엽니다.
- 공식 플러그인 샘플은 Package Manager의 **Official Solutions**에서 가져옵니다. Windows에서 경로 기반 로딩이 한글 폴더에서 실패하면 테스트용 샘플 설정에서 모델을 관리 코드로 읽어 `BaseOptions.modelAssetBuffer`에 전달합니다. 현재 작업 폴더에서는 이 방식으로 공식 씬의 33개 관절 표시를 확인했습니다.

테스트 입력 형식은 [MediaPipe 검증](MediaPipeVerification.md), 실측과 미검증 항목은 [개발 상태](DevelopmentStatus.md), 다운로드와 라이선스는 [MediaPipe 배포 자산](MediaPipeAssets.md)에 있습니다.

## 4단계 Windows MP4 비교

Windows x64 빌드를 실행하거나 Unity에서 `Assets/PitchAnalyzer/Scenes/MainScene.unity`를 열어 Play를 누릅니다. MediaPipe 0.16.3과 기존 Lite·Full 모델을 그대로 사용합니다.

1. A·B 카드의 **영상 업로드**에서 각각 로컬 MP4를 고릅니다. 카드별로 투구 손, 추가 회전, 좌우 반전을 선택할 수 있습니다.
2. **모델 · Full** 버튼으로 Lite와 전환합니다. **비교 분석 시작**을 누르면 A의 프레임 처리 후 B를 처리합니다. 진행률은 처리 프레임 수로 표시되며, **분석 취소**로 디코더와 추론 세션을 종료할 수 있습니다.
3. **재생** 중 VideoPlayer가 표시하는 프레임 번호에 대응하는 관절을 그립니다. 분석 후 **이전 프레임 / 다음 프레임**은 FFmpeg로 선택한 번호의 원본 이미지 한 장을 직접 읽습니다. 검토를 끝내면 **원래 위치 재생**이 일시 정지한 VideoPlayer 위치에서 이어집니다.
4. 카드의 측정 단계 버튼으로 투구 시작·최대 레그킥·앞발 착지·릴리스 추정·팔로스루·동작 종료를 선택합니다. **현재 프레임 지정** 또는 **자동 프레임 복원**을 누르면 저장된 포즈로 기존 비교표를 다시 계산합니다.
5. **관절 JSON 저장**은 해당 영상의 모든 분석 프레임과 원본 표시 타임스탬프, 이미지·월드 관절 목록을 저장합니다.

FFprobe가 첫 영상 스트림의 표시 순서와 타임스탬프를 읽습니다. FFmpeg는 같은 스트림에서 프레임 보간과 삭제 없이 RGBA를 파이프로 전송합니다. MediaPipe에 전달할 밀리초만 단조 증가로 조정하며, `PoseFrame`과 JSON에는 원래 초 단위 값을 보존합니다. 빈 관절 목록도 프레임 번호와 시간은 유지합니다. 원본 MP4의 회전 메타데이터와 추가 회전을 적용하고, 좌우 반전은 옵션을 따릅니다. 릴리스는 기존 엔진의 추정값입니다. [FFmpeg 옵션 문서](https://ffmpeg.org/ffmpeg.html) · [VideoPlayer 프레임 API](https://docs.unity.com/en-us/engine/6000.0/script-reference/unityengine/video/videoplayer/frame)

### Windows 도구 설치 및 검증

```powershell
.\tools\install-ffmpeg.ps1
.\tools\validate-video.ps1 -ClipA 'C:\videos\A.mp4' -ClipB 'C:\videos\B.mp4' -BuildWindows
dotnet test .\PitchAnalyzer.sln
```

설치 스크립트는 FFmpeg가 안내하는 Gyan Windows Essentials 9.1의 해시를 검증합니다. `UnityProject/FFmpeg`와 로컬 Windows 빌드의 `FFmpeg` 폴더에 FFmpeg·FFprobe와 배포 라이선스를 둡니다. 이미 설치된 실행 파일을 쓰려면 `PITCHANALYZER_FFMPEG_DIR` 또는 `PATH`를 사용할 수 있습니다. 모델과 플러그인의 로컬 설치는 이 검증에서 다시 내려받지 않습니다. [FFmpeg Windows 배포 안내](https://ffmpeg.org/download.html) · [Gyan 9.1 배포 및 라이선스](https://github.com/GyanD/codexffmpeg/releases/tag/9.1)

Windows 실행 파일은 `BuildLogs/Windows/PitchAnalyzer.exe`에 생성됩니다. [개발 상태 및 실측](DevelopmentStatus.md)


## 5단계 투구 측정과 보정

- 영상별로 투구 손을 설정합니다. 슬로모션·영역·기준점·관절 보정은 **측정 도구 열기**에서 표시합니다. **슬로모션 배율**에는 알고 있는 배율만 넣습니다. 비어 있으면 영상 재생 시간으로 표시합니다. 카메라가 이동하거나 기울고 줌이 바뀌면 해당 카드의 경고를 켤 수 있습니다.
- 비교를 한 번 실행한 뒤 프레임을 정지하거나 검토합니다. **점 도구 · 투수 영역**에서 모서리 두 점을 찍으면 현재 포즈를 다시 평가합니다. 해당 영역을 MediaPipe 입력으로 잘라 투수를 다시 선택하려면 **비교 분석 시작**을 누릅니다. 회전·반전 이후 보이는 영상에서 지정한 영역입니다.
- **점 도구 · 기준 신장**은 현재 프레임에서 정수리와 지면을 차례로 클릭합니다. **점 도구 · 관절 수정**은 목록에서 관절을 골라 해당 프레임에서 유효 위치를 직접 찍습니다. 프레임 지정·자동값 복원 및 이 보정 작업은 저장된 관절로 비교표를 재계산합니다.
- 비교표에 릴리스 추정 팔 각도를 추가했습니다. **측정 상세 및 실패 이유**에서 시간·정규화 기준, 자동·수동 프레임 및 주요 측정의 필터 전후 값을 확인합니다.
- **보정 좌표 JSON 저장**은 보간·수동 관절을 별도 파일로 저장합니다. 기존 파일을 선택하면 저장을 거부합니다. **관절 JSON 저장**에는 원본 관절과 원본 PTS가 남습니다.

실제 투구 기준 라벨과 분리 평가 방법은 [AnalysisAlgorithm.md](AnalysisAlgorithm.md)에 있습니다.
