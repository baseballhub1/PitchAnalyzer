# 로컬 기록과 독립 HTML 리포트

## 실행

```powershell
dotnet run --project tools/PitchAnalyzer.Dashboard -- --port 5088
# http://127.0.0.1:5088

# 서버 없이 가상 결과 생성
dotnet run --project tools/PitchAnalyzer.Dashboard -- --export-only
# BuildLogs/Stage8/dashboard.html을 브라우저에서 열기
```

저장소의 `preview/dashboard.html`도 일반 브라우저에서 직접 열 수 있다. 이 파일과 `preview/dashboard.json`, `preview/report.csv`는 C#으로 생성한 **가상 표본**이다. 관절 A/B와 공 표본은 동일 투구가 아니며 서로의 손목–공 거리를 계산하지 않는다. 표시된 144km/h는 알려진 인공 좌표의 보정 구간 계산 결과로 실제 투구 성능이 아니다.

서버에서 영상 업로드 메뉴의 A/B 관절 JSON을 선택하고 선택적으로 공 JSON을 지정한 뒤 C# 분석 버튼을 누른다. `samples/video_a_landmarks.json`, `samples/video_b_landmarks.json`, `samples/ball_tracking_contract.json`으로 검토할 수 있다. 원본 관절 JSON은 오프라인 JavaScript에서 분석하지 않는다. C#에서 저장한 `DashboardDocument` JSON은 오프라인 HTML에서도 불러올 수 있다.

## 공유 내보내기

종합 리포트에서 HTML/JSON/CSV를 내보낸다. HTML은 그래프 코드·스타일·계산 결과를 한 파일에 포함하며 CDN·인터넷이 필요 없다. 생성 날짜, A/B 손·시간 기준, 8개 요약, 전체 46개 항목, 차이·단위·신뢰도·실패 원인, 이벤트 프레임/시간, 22개 그래프 정의가 포함된다. 입력이 없는 항목은 측정 불가로 남는다. 진단·부상 위험 확률·좋고 나쁨의 종합 점수는 생성하지 않는다.

공유본은 이름·메모·설정 원문을 포함하지 않고 영상명은 Video A/B로 바꾸며 카메라 ID·비교 basis 식별자를 제거한다. 보정 부족/카메라 비교 제한 경고는 유지한다. 따라서 공유본에는 `shareOnly=true`가 있으며 재비교는 원본 로컬 기록을 사용해야 한다. JSON 삽입은 `<`, `>`, `&` 등을 이스케이프하고 화면에 문자열을 `textContent`로 표시한다. 자동 분석 사유가 아닌 사용자 추가 문자열에 스스로 개인정보를 넣었다면 공유 전에 검토한다.

HTML의 오프라인 모드에서는 그래프·표·메뉴·JSON 가져오기·로컬 영상 재생을 사용할 수 있다. 새로운 C# 분석, 로컬 기록 저장, 새 리포트 생성은 로컬 서버에서 사용하며 오프라인 버튼은 비활성화된다. 기존 CSV/JSON 내보내기 코드·형식은 유지하고 Stage 8의 46개 통합 내보내기를 추가했다.

## 기록 형식

`AnalysisRecord` schemaVersion=1은 분석 ID/UTC 날짜/사용자 이름/메모/측정 설정/양쪽 보정 정보/수동 수정 정보와 전체 대시보드를 저장한다. .NET 서버 기록은 `BuildLogs/Stage8/History/<ID>.json`, Unity는 `Application.persistentDataPath/AnalysisHistory`에 저장한다. 파일 ID는 GUID N 형식만 허용하며 임시 파일 작성 후 원자적 교체한다. 원본 동영상은 포함하지 않는다.

동일 스키마의 추가 필드는 무시하므로 선택적 확장을 수용한다. 미래 주 버전은 명시적으로 거부한다. 스키마 0이나 기존 관절/공 원본 JSON을 기록으로 오인해서 열지 않는다. 원본은 C# 분석 화면으로 불러온다. 현재 별도 구버전 마이그레이션은 없다.

기록 A 슬롯/기록 B 슬롯의 재비교는 보존한 단위·basis·camera ID·근거 상태를 기존 비교 엔진에 복원한다. 원본과 보정 좌표 처리 방식이 다르면 자세 지표의 차이는 제공하지 않고 영상별 처리 방식을 표시한다. 기준 신장/카메라/ROI/촬영 배율/수동 관절 수정과 공 식별·시간 확인도 로컬 설정에 보존한다. 공유본을 재비교하면 보정 ID가 없다는 이유를 반환한다. 원본 설정을 알 수 없는 결과 스냅샷을 가져온 뒤 저장하면 설정 미상임을 명시한다. 저장/열기는 이미 계산한 결과를 재현하는 것이며 원본 관절 데이터 전체를 다시 분석하는 기능은 아니다.

HTML에서도 기록·스냅샷을 열거나 재비교하면 이전 로컬 영상을 해제한다. 새 분석 결과에 이전 영상을 자동으로 연결하지 않는다. 관절 JSON을 바꾸면 해당 슬롯의 로컬 영상을 다시 선택한다.

## 검증 도구

```powershell
powershell -ExecutionPolicy Bypass -File tools/validate-stage8.ps1
# 전체 Stage 7 인공 MP4 회귀까지 포함
powershell -ExecutionPolicy Bypass -File tools/validate-stage8.ps1 -RunStage7VideoSuite
# 서버 실행 중 Python 표준 라이브러리로 API/내보내기 검사
python python/verify_stage8.py
# Orca가 있을 때 페이지 ID를 명시해 UI 조작 검사
orca tab create --url http://127.0.0.1:5088 --json
python tools/verify-stage8-browser.py --page <반환된-page-ID>
```

SDK가 PATH에 없다면 `-DotNetExe <dotnet.exe>`, Python은 `-PythonExe <python.exe>`로 전달한다. Python 환경은 기존 `python/requirements.txt`를 사용한다. 검증 스크립트는 Unity/Hub를 설치하거나 실행하지 않는다. 브라우저/API 검사는 별도 로컬 smoke 기록을 생성한다.
