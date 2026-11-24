# Unity 연동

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

공식 0.16.3 임베디드 패키지와 세 가지 Pose Landmarker 모델을 배치했습니다. `Assets/PitchAnalyzer/Scripts/MediaPipe`에는 모델 로더·CPU 서비스·기존 포즈 공급자 연결이 있고, 네이티브 브리지는 패키지 버전 조건을 충족할 때만 컴파일됩니다. 별도 테스트 씬은 Editor 생성기에 포함했습니다. 앱의 메인 비교 화면은 기존 가상 데이터와 연결되어 있습니다.

실행 경로, 공식 샘플, 본인 이미지 및 연속 프레임 테스트는 [MediaPipe 검증](MediaPipeVerification.md)에 있습니다. 플러그인·모델 출처와 검증 해시는 [MediaPipe 배포 자산](MediaPipeAssets.md)을 참고하세요.

## 4단계 연결 지점

- 운영체제 파일 선택 및 프레임 디코더는 `IPoseFrameSource`에 원본 프레임 번호, 재생 PTS, 실제 크기와 방향 메타데이터를 전달합니다. 실제 데이터는 `PoseDataSource.MediaPipe`로 유지합니다.
- A·B 영상 입력과 재생 핸들은 각 `VideoSlotController`에 연결할 수 있습니다. 추론 세션은 영상별로 열고 종료합니다. [Unity VideoPlayer API](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Video.VideoPlayer.html)
- 취소와 진행률은 기존 어댑터를 사용합니다. 플레이어의 실제 표시 사각형에 맞춰 스켈레톤을 배치하고, 필요한 경우 `IPitchAnalyzer.Analyze`에 사용자가 수정한 이벤트 프레임을 전달합니다.
- Android의 StreamingAssets는 `UnityWebRequest`로 읽는 경로를 준비했습니다. Android/iOS 기기 빌드와 GPU 추론 지원은 별도 검증이 필요합니다.
