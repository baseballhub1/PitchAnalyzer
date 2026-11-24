# MediaPipe 배포 자산

Unity 프로젝트에 **MediaPipeUnityPlugin 0.16.3**을 임베디드 패키지로 배치했습니다. 설치 스크립트는 공식 `.tgz`의 SHA-256을 검증하고 Windows x64 `mediapipe_c.dll`, Google.Protobuf, 라이선스, Pose Landmark Detection 샘플이 포함되었는지 확인합니다. 플러그인의 MIT 라이선스와 제3자 고지는 임베디드 패키지의 `LICENSE.md`와 `Third Party Notices.md`에 있습니다. [공식 릴리스](https://github.com/homuler/MediaPipeUnityPlugin/releases/tag/v0.16.3) · [패키지 메타데이터](https://github.com/homuler/MediaPipeUnityPlugin/blob/v0.16.3/Packages/com.github.homuler.mediapipe/package.json)

- 배포 SHA-256은 `cc3e77a219e0b99618ae3be64c31a566197deedc69c1e136acf52d65d7cf2e79`입니다.
- Windows 바이너리의 PE 가져오기 목록에서 MSVC 런타임과 Windows Media Foundation, Direct3D 등 시스템 의존성을 확인했습니다. Windows 프로세스에서 DLL과 이미지 API를 실제 로드했습니다.
- 패키지는 uGUI와 Unity Test Framework를 선언합니다. 관리 어셈블리와 Unity의 .NET 프로필을 포함한 전체 의존성 해석은 Editor에서 확인해야 합니다.
- 스켈레톤 연결 목록은 Apache-2.0으로 배포된 MediaPipe의 연결 정의를 따릅니다. `Visualization/LICENSE-MediaPipe.txt`를 포함했습니다. [공식 연결 정의](https://github.com/google-ai-edge/mediapipe/blob/v0.10.22/mediapipe/python/solutions/pose_connections.py)

## Pose Landmarker 모델

공식 Google 저장소의 float16 번들 버전 1을 `Assets/StreamingAssets/Models`에 배치했습니다. 응답에 제공된 객체 MD5가 파일과 일치했고 각 번들에서 두 TFLite 구성 요소를 확인했습니다. [Google Pose Landmarker 모델 문서](https://developers.google.com/edge/mediapipe/solutions/vision/pose_landmarker)

| 모델 | 크기(바이트) | SHA-256 |
|---|---:|---|
| Lite | 5,777,746 | `59929e1d1ee95287735ddd833b19cf4ac46d29bc7afddbbf6753c459690d574a` |
| Full | 9,398,198 | `5134a3aad27a58b93da0088d431f366da362b44e3ccfbe3462b3827a839011b1` |
| Heavy | 30,664,242 | `64437af838a65d18e5ba7a0d39b465540069bc8aae8308de3e318aad31fcbc7b` |

다운로드 주소는 `tools/install-mediapipe.ps1`에 고정했습니다. 플러그인·모델 대용량 파일은 설치 스크립트가 복원하며 Git 추적에서 제외했습니다. 앱은 설치된 로컬 모델을 사용합니다.

