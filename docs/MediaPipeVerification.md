# 3단계 MediaPipe 검증 절차

## 첫 실행

Unity 6 Editor를 준비하고, 프로젝트가 열려 있으면 먼저 닫습니다. 저장소 루트에서 Windows PowerShell로 실행합니다.

```powershell
.\tools\install-mediapipe.ps1
.\tools\validate-mediapipe.ps1 -UnityExe 'C:\Path\To\Unity.exe' -DotNetExe 'C:\Path\To\dotnet.exe'
```

위 검증은 기존 메인 씬을 보존하고 `Assets/PitchAnalyzer/Scenes/MediaPipeTestScene.unity`를 생성합니다. Unity 패키지 해석, 컴파일, Play Mode 및 배치 로그를 확인합니다. 기본 배치 입력은 프로그램이 만든 인물 없는 PNG이며, IMAGE 미검출 처리와 VIDEO 프레임 번호 누락 보존, 타임스탬프 순서, 두 세션, 취소를 검증합니다.

실제 투구 이미지 한 장과 움직임이 있는 두 장 이상의 연속 이미지를 보유한 경우 다음과 같이 전달합니다. 실제 이미지 및 시퀀스 입력은 33개 이미지·월드 관절과 프레임 간 움직임을 확인하는 배치 경로를 활성화합니다.

```powershell
.\tools\validate-mediapipe.ps1 -PoseImage 'C:\my-poses\single.jpg' -PoseSequence 'C:\my-poses\sequence.json'
```

`-PoseSequence`는 이미지 폴더 또는 시간 정보 JSON을 받습니다. 폴더는 대소문자를 무시한 파일명 순으로 읽어 30 FPS 배치 테스트 시간을 붙입니다. 순서를 지키려면 `0001.jpg`처럼 번호 자릿수를 통일합니다. 씬에서는 FPS를 입력할 수 있습니다. 원래 촬영 시간 또는 의도적인 프레임 번호 누락을 사용하려면 다음 형식으로 입력합니다. 프레임 파일은 JSON 파일과 같은 위치를 기준으로 해석합니다.

```json
{
  "frames": [
    {"file": "0001.jpg", "number": 1, "seconds": 0.000},
    {"file": "0003.jpg", "number": 3, "seconds": 0.067}
  ]
}
```

프레임 번호와 초 단위 원본 시간을 그대로 저장합니다. 추론에 넘기는 값만 밀리초로 변환하며, 변환한 값이 중복되거나 역전되면 세션 시작 전에 거부합니다. 해상도가 다른 시퀀스는 오류로 표시합니다.

## 씬과 공식 샘플

1. 테스트 씬에서 IMAGE, CPU, Full을 사용해 본인 이미지를 고르고 분석을 시작합니다. 조명이 좋고 전신이 보이는 이미지를 기준으로 33개 이미지 및 월드 관절, 관절 신뢰도, JSON 출력을 확인합니다.
2. 회전·반전 옵션과 화면 리사이즈를 적용하며 어깨, 골반, 발끝 점이 이미지와 함께 이동하는지 확인합니다. 좌측은 청록색, 우측은 분홍색, 낮거나 제공되지 않은 신뢰도는 황색으로 표시합니다. 화면 밖 값은 JSON에 남기며 화면에는 그리지 않습니다.
3. VIDEO로 넘어가 촬영 시간 JSON이나 폴더를 실행합니다. 폴더에서 생성한 시간은 UI와 JSON에서 테스트 타임스탬프로 표시합니다. 취소 뒤 재시작하고 다른 투구 자료를 실행해 프레임과 추적 상태가 섞이지 않는지 확인합니다. 여러 사람이 겹치면 모델의 단일 인물 선택이 투수를 계속 따라가는지 확인합니다.
4. 동일한 입력을 Lite와 Full에서 각각 반복합니다. 화면의 초기화 ms, 평균 추론 ms, 추론 FPS, Unity 할당 메모리 및 Windows 프로세스 Working Set을 기록합니다. 메모리 증가량은 모델 캐시와 Unity 지연 해제의 영향을 받으므로, 반복 후 Profiler에서 네이티브 리소스와 관리 객체 수를 확인합니다.
5. Unity Package Manager에서 **MediaPipe Unity Plugin → Samples → Official Solutions**를 가져오고 **Pose Landmark Detection** 씬을 엽니다. 업스트림 샘플의 안내에 따라 패키지가 제공하는 입력 소스와 CPU 설정으로 먼저 실행합니다. PitchAnalyzer 검증 씬은 사용자 이미지 파일과 연속 프레임에 초점을 맞춥니다. [공식 Task API 튜토리얼](https://github.com/homuler/MediaPipeUnityPlugin/blob/v0.16.3/docs/Tutorial-Task-API.md)

## 데이터 계약과 4단계 연결 지점

이미지 파일을 Unity 메인 스레드에서 한 개의 재사용 텍스처로 읽습니다. RGBA 바이트는 MediaPipe의 위쪽 행부터 시작하도록 복사하고, 필요한 회전과 반전을 거쳐 작업 스레드에서 순서대로 CPU 추론합니다. 추론 후 이미지 좌표를 원본 정규화 좌표로 되돌리고 방향 메타데이터를 함께 보냅니다. 코어와 화면 표시기는 각자 해당 방향을 한 번 적용합니다. 월드 좌표는 MediaPipe 모델의 별도 좌표계이며 지면 기준 절대 위치로 사용하지 않습니다.

누락된 Presence는 `null`입니다. 코어의 Visibility가 `double`이므로 미제공 Visibility는 `NaN`으로 전달하고 JSON에서는 `null`로 기록합니다. 검출 실패 프레임은 해당 번호와 시간, 빈 관절 목록을 유지합니다. 시퀀스는 `MediaPipePoseProvider`와 기존 `PoseProviderAdapter`를 통해 `PoseVideo`를 만들고 기존 분석 엔진으로 전달합니다. 카메라 투영과 신뢰도 때문에 일부 관절만 유효할 수 있습니다.

4단계에서는 파일 디코더를 `IPoseFrameSource`에 연결하고 원본 PTS, 해상도와 방향을 전달합니다. 영상별로 독립 VIDEO 세션을 사용합니다. 취소는 진행 중인 단일 네이티브 호출이 끝난 뒤 적용되며 결과를 표시하지 않고 세션을 해제합니다.

