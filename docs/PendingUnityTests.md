# 6단계 Unity 검증 대기 목록

현재 PC에는 Unity/Hub가 없으며 설치하지 않았습니다. 아래 항목은 **미실행**입니다. 과거 3~5단계의 Unity 성공 기록은 이번 변경의 검증 결과가 아닙니다.

## 실행 준비

집 PC에 Unity **6000.0.85f2**와 Windows Build Support, .NET 10 SDK를 준비합니다. MediaPipeUnityPlugin은 **0.16.3**을 유지합니다. 이 저장소는 Unity/Hub를 자동 설치하지 않습니다.

```powershell
git switch development/stage6-headless-analysis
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
