# 엔진 기능표

BetterGI 원본([upstream.json](../upstream.json)의 버전)이 가진 기능의 목록이다. 기능을 살릴지·숨길지·없앨지 정할 때 이 표를 기준으로 하고, 정한 결과는 이 표의 `분류`에만 적는다. 이 프로젝트가 만드는 기능의 상태는 [로드맵 기능표](roadmap.md#기능표)에 있다.

**지금은 분류하지 않는다.** 먼저 [파티 전환과 실행 흐름](roadmap.md#1-파티-전환)을 세우고, 그 흐름이 실제로 쓰는 기능이 드러난 뒤에 나눈다. 엔진은 어느 기능도 지우지 않는다.

- 목록은 `View/MainWindow.xaml`의 메뉴와 `GameTask/`·`Core/Script/`의 코드를 읽어 만들었다. 화면을 열어 확인하지 않았다.
- `설명`은 메뉴 이름과 코드 이름에서 읽은 것이다. 열어 보고 틀렸으면 고친다.
- `분류`: 미정 / 필수(자동화 실행에 필요하다고 확인한 것). 나눈 뒤에는 유지·숨김·삭제 후보를 쓴다.

## 화면 메뉴

메뉴 이름은 [`korean-menu.json`](build.md#안-쓰는-메뉴-숨기기)의 이름과 같다. 숨기는 일은 지금 하지 않는다.

| 메뉴 | 페이지 | 설명 | 분류 | 비고 |
|---|---|---|---|---|
| 시작 | `HomePage` | 게임 화면 캡처 시작, 분리 데스크톱 진입, 마스크 창 | 필수 | 캡처·입력 감시·단축키 읽기를 켜는 엔진의 시작 경로라 숨기거나 바꾸지 못한다 |
| 실시간 보조 | `TriggerSettingsPage` | 자동 줍기·자동 대화 건너뛰기 등 항상 켜 두는 보조 | 미정 | 스크립트가 일부(`AutoPick`, `AutoSkip`)를 켠다 |
| 개별 작업 | `TaskSettingsPage` | 자동 낚시·자동 벌목 등 작업 하나를 직접 실행 | 미정 | 스크립트가 `AutoFishing` 등을 같은 코드로 부른다 |
| 작업 계획 | `PuloniaTaskPlanPage` | 계정별 작업 계획. 중국어 이름의 작업만 넣을 수 있다 | 미정 | 우리 스크립트(언어·파티 전환)를 넣지 못한다 |
| 새 일일 자동 코스 | `PuloniaOneDragonPage` | 새 방식의 일일 코스 | 미정 | |
| 실행 기록 | `PuloniaTaskHistoryPage` | 작업 계획의 실행 기록 | 미정 | |
| 계정 | `PuloniaAccountsPage` | 여러 계정 관리 | 미정 | 계정 하나만 쓴다 |
| 코마니야(test) | `AccountRecordsPage` | 계정 기록(시험 기능) | 미정 | |
| 일일 자동 코스 | `OneDragonFlowPage` | 내장 일일 코스(원본 방식) | 미정 | 명령줄 `startOneDragon`이 쓴다 |
| 스케줄러 | `ScriptControlPage` | 설정 그룹 만들기·순서 바꾸기·실행 | **필수** | 그룹에 JS 스크립트·경로·키마우스·셸을 섞어 넣는다 |
| JS 스크립트 | `JsListPage` | 받은 JS 스크립트 목록, 설정 창, 저장소에서 받기·업데이트 | **필수** | 스크립트 설정 창이 여기서 열린다 |
| 경로 자동 이동 | `MapPathingPage` | 경로 파일 하나를 직접 실행 | 미정 | 스크립트가 경로 실행 엔진을 쓴다 |
| 녹화 재생 | `KeyMouseRecordPage` | 키보드·마우스 기록 재생 | 미정 | 폐지런이 스크롤 매크로 재생을 쓴다 |
| 조작 보조 | `MacroSettingsPage` | 연타 등 조작 도우미 | 미정 | |
| 키 매크로 | `KeyMacroPage` | 키 매크로 | 미정 | |
| 자동 연주 | `MusicPage` | 악기 자동 연주 | 미정 | |
| 플로팅 소창 | `GuideWindowSettingsPage` | 게임 위에 띄우는 작은 창 | 미정 | |
| 단축키 | `HotKeyPage` | 시작·중지 등 단축키 | **필수** | |
| 알림 | `NotificationSettingsPage` | 디스코드 등 알림 설정과 알림을 받을 이벤트 선택 | **필수** | |
| 플러그인 | `PluginsPage` | 글자 인식 모델·게임 언어 등 교체 가능한 기능 | 미정 | 한국어 글자 인식 모델도 여기서 고르는 구조다 |
| 설정 | `CommonSettingsPage` | 게임 경로·캡처 방식 등 공통 설정 | **필수** | |

## 메뉴에 없는 기능

| 기능 | 위치 | 설명 | 분류 |
|---|---|---|---|
| 분리 데스크톱 | 시작 화면, `Service/ChildSession/` | 별도 윈도우 세션에서 게임과 자동화를 돌린다. 명령줄 `--instance childsession`으로 같은 프로그램을 다른 역할로 켠다. 실행 시작을 자동으로 하는 설정은 없다 | 필수 |
| 스크립트 엔진 | `Core/Script/EngineExtend.cs` | JS가 쓰는 객체(`genshin`, `pathingScript`, `dispatcher`, `keyMouseScript`, `notification`, `file`, `http`, `SoloTask` 등) | 필수 |
| 스크립트 저장소 | `Core/Script/Repositories/` | 공식 스크립트 저장소 받기·업데이트. 폴더를 옮기면 `repositories.json` 경로 오류로 실패한다. `한국어로_설정.cmd`가 고친다([알려진 문제](roadmap.md#알려진-문제)) | 미정 |
| 그룹 시작·종료 알림 | `Service/ScriptService.cs` | 그룹의 첫 항목이 시작될 때 `配置组…启动`, 정상 종료 때 `配置组…结束` 알림을 보낸다. 중도 취소면 종료 알림이 없다 | 필수 |
| JS 알림 | `notification.send/error` | 스크립트가 직접 보내는 알림 | 필수 |
| 명령줄 실행 | `Helpers/CommandLineOptions.cs` | `startOneDragon`, `--startGroups <그룹>`, `start`. 시험하지 않았다 | 미정 |
| 자동 줍기·대화 건너뛰기 | `GameTask/AutoPick`, `AutoSkip` | 실시간 트리거. 스크립트가 켠다 | 미정 |
| 지도 이동·워프 | `GameTask/AutoPathing`, `AutoTrackPath` | 경로 실행, 지도 워프 | 필수 |
| 자동 전투 | `GameTask/AutoFight` | 전투 스크립트 실행 | 필수 |
| 파티 전환 | `GameTask/Common/Job/SwitchPartyTask.cs` | 파티 이름을 글자 인식으로 읽어 고른다. 이름 비교는 정규식이다 | 필수 |
| 글자 인식(OCR) | `Core/Recognition/OCR/` | 기본 모델은 한자·영문만 읽는다. 한국어 모델은 이 프로젝트가 따로 연다 | 필수 |
| 자동 낚시·벌목·비경·보스·지맥 등 | `GameTask/Auto*` | 개별 자동화 작업 | 미정 |
| 성유물 분해 | `GameTask/AutoArtifactSalvage` | 되돌릴 수 없는 기능(분해·파괴) | 미정 |
| 일곱 성인의 소환 자동 대전 | `GameTask/AutoGeniusInvokation` | 이미 시작된 대전을 고정 전략 텍스트(`User/AutoGeniusInvokation/*.txt`)대로 진행한다. 상대를 찾아가 대전을 거는 일은 못 한다. 스크립트는 `dispatcher.runTask(new SoloTask("AutoGeniusInvokation", …))`로 부른다(코드 확인) | 미정 |
| 그 밖의 도구 | 음성 읽기, 지도 도구 등 | 이름으로만 확인했다 | 미정 |

## 스크립트가 쓰는 엔진 기능

설치한 스크립트 중 폐지런, 필드 토벌, 낚시, 벌목의 코드와 경로 파일을 읽은 결과다. 광물 대량 채굴과 일곱 성인의 소환 자동 대전은 읽지 않았다. 이 표의 기능은 분류와 관계없이 둔다.

| 쓰임 | 기능 |
|---|---|
| 경로 파일 | 이동(`path`), 워프(`teleport`), 목표(`target`), 시점(`orientation`), 전투(`fight`/`combat_script`) |
| `genshin` | `returnMainUi`, `switchParty`, `tp`, `tpToStatueOfTheSeven`, `getPositionFromMap` |
| `dispatcher` | `AddTrigger("AutoPick"/"AutoSkip")`, `RunCombatScript`, `runTask("AutoFishing")`, `runCountInventoryItemTask` |
| 그 밖 | `pathingScript.runFile`, `keyMouseScript.runFile`, `notification.send/error` |
