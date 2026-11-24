# PitchAnalyzer Unity 통합

이 폴더에는 Unity 6용 구현 자산이 있습니다. Editor가 처음 여는 프로젝트 설정과 `MainScene.unity`는 저장소 루트의 `tools/setup-unity.ps1`로 생성합니다. 설정과 에셋을 가져오는 구체적인 절차는 [Unity 연동 문서](../docs/UnityIntegration.md)를 참고하세요.

`Assets/PitchAnalyzer/Plugins`의 DLL과 `Resources/Samples`의 JSON은 `tools/sync-core.ps1`이 원본에서 복사합니다. 분석 알고리즘 수정은 `src/PitchAnalyzer.Core`에서 진행합니다.

