# 한국어 번역 상태

## 번역한 범위

- [`User/I18n/ko.json`](../overlay/BetterGenshinImpact/User/I18n/ko.json): 원본 다국어 구조의 키 전부.
- [`User/I18n/ko.extra.json`](../overlay/BetterGenshinImpact/User/I18n/ko.extra.json): 원본 화면 파일에 중국어가 직접 적힌 문구, 자주 쓰는 화면에서 코드가 만드는 문구, 사용 중인 스크립트의 이름·설명·설정 설명·선택지. 여러 줄 문구는 줄마다 찾으며, 숫자·파일명처럼 값이 끼워지는 자리는 키에 `{0}`, `{1}`로 적는다([`KoreanTextTranslator`](../overlay/BetterGenshinImpact/Service/I18n/KoreanTextTranslator.cs)). [`KoreanTextPatcher`](../overlay/BetterGenshinImpact/Service/I18n/KoreanTextPatcher.cs)가 화면 글자만 바꾸므로 저장되는 값은 원문이고, 원본 화면 파일과 스크립트는 고치지 않는다. 문구가 바뀐 항목은 다시 중국어로 나온다. 반영하려면 프로그램을 다시 시작한다.
- 게임 화면과 일치해야 하는 문구(파티 이름, 줍기 목록 예시 등)는 중국어로 남겼다.

## 중국어로 남는 곳

- 코드가 만드는 문구 중 번역표에 없는 것(작업 실행·저장소 서비스 등)과 Windows 파일 선택 창의 제목
- 원본 새 버전에서 화면에 직접 추가된 문구(`ko.extra.json`은 검사 대상이 아니다)
- 로그, 알림, 오류 메시지
- 공식 표기를 확인하지 못한 일부 지점 이름([용어 사전](glossary.md#확인하지-못한-이름))
- 스크립트 저장소 화면, 번역하지 않은 스크립트, 스크립트가 따로 여는 설정 패널(`锄地一条龙`의 HTML 패널 등)

## 디스코드 등으로 가는 알림 본문

알림 본문도 같은 `ko.extra.json`으로 번역한다(UI 언어가 한국어일 때). 원본이 코드에 적은 문장(그룹 시작·종료, 작업 오류 등)은 넣어 두었고, `{0}`은 그룹 이름처럼 끼워지는 값이다. 스크립트가 직접 보내는 알림(`notification.send`)은 스크립트의 문구를 `ko.extra.json`에 같은 방식으로 추가해야 한다. 알림 설정의 테스트 알림으로 확인한다.

## 화면에 중국어가 남았을 때

원본 화면 파일이나 스크립트에 적힌 문구면 `ko.extra.json`에 `"중국어 원문 그대로": "번역"`을 추가한다. 원문이 한 글자라도 다르면 적용되지 않는다.

## 스크립트를 받거나 업데이트한 뒤

에이전트(Claude, Codex)에게 "스크립트 번역해줘"라고 요청한다. 절차는 [ko-translate-scripts 스킬](../.agents/skills/ko-translate-scripts/SKILL.md)에 있다. 번역할 것이 있는지만 보려면 다음을 실행한다.

```powershell
uv run --no-project scripts/ko-scripts.py check
```

번역은 개발 PC에서 한다. 개발 PC의 `dist`에 받아둔 스크립트만 대상이므로, 다른 PC에서 쓰는 스크립트도 여기서 구독하고 업데이트한다.

## 새 몬스터가 추가됐을 때

몬스터 고르기 창의 이름표(`User/I18n/ko.monsters.json`)를 다시 만든다.

```powershell
uv run --no-project scripts/ko-monsters.py
```

직접 고친 스크립트 수정분은 스크립트를 업데이트한 뒤 다시 적용한다.

```powershell
uv run --no-project scripts/ko-script-mods.py apply
```

## 새 지역·아이템이 추가됐을 때

에이전트에게 "용어 사전 업데이트해줘"라고 요청한다. 절차와 주의점은 [ko-update-glossary 스킬](../.agents/skills/ko-update-glossary/SKILL.md)에 있다.

## 검사

번역 누락, 원본에서 사라진 키, `{0}` 자리표시자와 줄 수 불일치를 검사한다. 원본을 병합한 뒤 실행한다.

```powershell
powershell -File scripts/check-i18n.ps1
```

원본의 `i18n-sync.ps1`은 모든 언어 파일을 고치므로 한국어판에서는 실행하지 않는다.

## 번역 규칙

- 중국어 원문(키)은 바꾸지 않고 값만 번역한다.
- 원신 고유명사는 [용어 사전](glossary.md)을 따르고, 그 밖에는 직역보다 자연스러운 표현을 쓴다.
- 설정값이나 인식에 쓰이는 문자열(식별자)은 번역하지 않는다.

## 용어

프로그램 용어는 이 표를 따른다. 원신 고유명사는 [용어 사전](glossary.md)에 있다.

| 中文 | 한국어 | 비고 |
|---|---|---|
| 一条龙 | 일일 자동 코스 | 스크립트 이름의 일부면 원문을 함께 적는다 |
| 调度器 | 스케줄러 | |
| 配置组 | 설정 그룹 | |
| 地图追踪 | 경로 자동 이동 | `地图追踪任务`처럼 뒤에 말이 붙으면 "경로 작업" |
| 独立任务 | 개별 작업 | |
| 实时触发 | 실시간 보조 | |
| 遮罩 | 오버레이 | |
| 小窗, 悬浮小窗 | 소창, 플로팅 소창 | |
| 桌面分身 | 분리 데스크톱 | |
| 截图器 | 화면 캡처 | |
| 战斗策略, 策略 | 전투 전략, 전략 | 선택 방식·규칙의 뜻이면 "방식", "정책" |
| 传送 | 워프 | |
| 停止 | 중지 | |
| 暂停 | 일시 정지 | |
| 刷新 | 새로 고침 | 게임 재생성·기록 갱신의 뜻이면 문맥에 맞게 |
| 键鼠 | 키보드·마우스 | |
| 监听 | 감지 | |
| 阈值 | 임계값 | |
