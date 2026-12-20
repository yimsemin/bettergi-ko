# 원본 조사 기록

원본 코드와 빌드를 확인한 결과다. 원본 릴리스 `0.67.0`에서 확인했고 `0.68.0`에서 다시 확인하지 않았다. 게임에서의 확인 결과는 [검증 기록](verification.md)에 있다.

## 단위 테스트

원본 빌드는 성공한다. 한국어 Windows에서 단위 테스트는 다음이 실패한다.

- 시스템 코드 페이지가 CP949라서, 테스트 코드가 중국어 파일명 이미지를 OpenCV로 직접 열지 못한다. 본체의 템플릿 이미지 로딩(`GameTaskManager.LoadAssetImage`, `Bv.ImRead`)은 스트림 방식이라 이 문제가 없다. 다만 스크립트의 이미지 저장(`LimitedFile`의 `Cv2.ImWrite`) 등 경로를 직접 넘기는 곳이 남아 있어 실행 중 확인이 필요하다.
- `RecognitionObjectJsonLoaderTests.Load_InvalidSearchExpandPercent_Throws`는 테스트 프로세스를 종료시킨다(원인 미확인).
- 테스트가 `BetterGI.exe`를 띄워 관리자 권한 창이 뜰 수 있다.

## 구조와 기술 스택

- C# 14, .NET 10, WPF(+WinForms), Windows x64 전용
- `BetterGenshinImpact/`(본체), `Fischless.*`(화면 캡처·단축키·입력), `Test/`, `Build/`(설치 프로그램·i18n 동기화)
- 인식: OpenCV 템플릿 매칭, ONNX Runtime(PaddleOCR, YOLO), 스크립트: ClearScript V8(JavaScript)

## 권한·설정 변경·통신

정적 코드 검색 결과이며, 실제 네트워크 트래픽은 확인하지 않았다.

- **관리자 권한**: 시작할 때 항상 관리자 권한으로 다시 실행한다.
- **레지스트리**
  - 원신 HDR이 켜져 있으면 끈다 (`HKCU\Software\miHoYo\...`). **기본값 켜짐**
  - BitBlt 캡처를 쓰면 Windows 11의 "창 모드 게임 최적화" 설정을 끌 수 있다.
  - 작업 중 Windows 알림 차단. 기본값 꺼짐
- **외부 통신**: GitHub·CNB·Aliyun(업데이트·공지), 스크립트 저장소, 미호요/HoYoLAB(지도 등), Mirror酱, 사용자가 설정한 알림 서비스와 AI API
- **기기 식별값**: MAC 주소·CPU ID·메인보드 일련번호로 만든다. 확인한 사용처는 로컬 설정 기록과 업데이트 순차 배포 계산이며, 전송 코드는 찾지 못했다. 별도의 사용 통계 수집 코드도 찾지 못했다.
- **로컬 서버**: HTTP API·MCP·WebSocket은 `127.0.0.1` 전용이고 기본값 꺼짐
- **게임 계정**: 게임 자동화는 HoYoverse 이용약관에 어긋날 수 있고 계정 제재 위험이 있다.

## 폐지런 스크립트

[bettergi-scripts-list](https://github.com/babalae/bettergi-scripts-list) 확인. 폐지(狗粮) = 필드 조사 포인트의 성유물.

`AAA-Artifacts-Bulk-Supply`(AAA狗粮批发)의 설명서 기준 정보(수익과 상한 수치는 검증 전):

- 노선: 리월, 이나즈마, 수메르, 폰타인, 나타, 노드크라이. 해당 지역과 워프 포인트 해금 필요
- 소요 시간: 주 노선 53~69분, 마무리·추가 노선 별도
- 파티: 이동 담당(데히야 등) 권장, 카즈하 권장. 몬스터 처치 파티는 선택
- 하루 조사 상한 100개(스크립트는 98개 사용), 04:00 초기화, 조사 포인트는 처음 불러온 시점부터 24시간 후 재생성
- 분해 모드 `保留`(보존)에서는 분해 화면을 열어 수치만 읽고 분해 확정 버튼은 누르지 않는다(코드 확인). `autoSalvage`는 기본 꺼짐
- HTTP 요청 코드는 `main.js`에서 찾지 못했다.
