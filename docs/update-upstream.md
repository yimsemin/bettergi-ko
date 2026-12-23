# 원본 업데이트

원본의 **정식 릴리스**만 쓴다. 쓰는 버전은 [upstream.json](../upstream.json)에 고정한다. 원본 소스는 `.cache/upstream/<태그>/`에 받는다. 새 릴리스는 패키지 버전과 [외부 의존성](dependencies.md)의 출처를 바꿀 수 있으므로 함께 확인한다.

## 올리기

```powershell
powershell -File scripts/update-upstream.ps1 -CheckOnly
```

```powershell
powershell -File scripts/update-upstream.ps1
```

`upstream.json`을 새 태그로 바꾸고 원본 의존 검사, 빌드, 번역 검사를 한다. patch가 안 맞거나 빌드가 실패하면 `upstream.json`을 되돌린다.

원본 의존 검사(`scripts/check-upstream-deps.ps1`)는 빌드가 잡지 못하는 것을 본다. `overlay/`가 이름으로 찾는 원본의 화면 판정 이미지·페이지·창·입력 칸과, `overlay/`의 파일이 원본 파일과 경로가 겹치는지, [정한 시각에 다른 그룹 실행](#정한-시각에-다른-그룹-실행-점검)이 기대는 실행 방식이 그대로인지다. 문제가 나와도 `upstream.json`은 되돌리지 않는다.

## 마무리

1. patch가 안 맞으면 `.cache/upstream/<새 태그>/`의 파일을 보고 `patches/`를 고친다.
2. 번역 검사에 `누락`이 있으면 `overlay/BetterGenshinImpact/User/I18n/ko.json`에 번역을 추가하고, `원본에서 사라진 키`는 지운다. 화면에 직접 적힌 새 문구는 `ko-untranslated.py`의 `COVERED`에 적은 화면만 검사된다. 그 밖의 새 문구는 [번역 대상 기준](translation.md#번역-대상-기준)에 맞는 것을 `ko.extra.json`에 추가한다. 새 원신 버전을 지원하는 릴리스면 [용어 사전도 갱신](../.agents/skills/ko-update-glossary/SKILL.md)한다.
3. [정한 시각에 다른 그룹 실행](#정한-시각에-다른-그룹-실행-점검)을 점검한다.
4. [ZIP](build.md#zip-만들기)을 만들어 게임에서 [확인 항목](guide.md#처음-실행에서-확인할-것)을 확인하고, [검증 기록](verification.md)을 고친다.

## 정한 시각에 다른 그룹 실행 점검

원본이 그룹을 실행하고 취소하는 방식에 기대므로 업데이트할 때마다 본다.

| 확인할 것 | 방법 | 달라졌으면 |
|---|---|---|
| 원본에 넣은 두 줄이 들어간다 | `build.ps1` | `RunMulti`에서 `ExecuteProject`를 부르는 곳을 `ExecuteProjectOnSchedule`로 바꾸고, 그룹 설정 창 목록의 맨 위에 `ScheduledGroupView`를 넣는다. |
| 항목을 실행하는 곳이 한 곳이고, `NormalEndException`이 그룹을 멈추고, 그룹 파일 폴더와 스크립트 취소 방식이 그대로다 | `check-upstream-deps.ps1` | 나온 문구의 파일을 읽고 `ScriptService.ScheduledGroup.cs`를 고친다. |
| 멈출 때와 실행 순서의 규칙 | `dotnet run --project tests/korean-game` | 실패한 규칙을 보고 `ScheduledInterrupt.cs`를 고친다. |
| 원본에 같은 기능이 생겼는지 | 릴리스 설명과 그룹 설정 창 | 원본 기능으로 바꾸고 이 기능을 뺀다. |
| 작업을 취소한 뒤 남는 상태 | `GameTask/RunnerContext.cs`의 `Clear()`에 새 값이 생겼는지 | `ResetAfterStop`에 더한다. |
| 프로그램에서의 동작 | 짧은 그룹의 멈출 시각을 2~3분 뒤로 정하고, 실행할 그룹에 `디스코드 알림 보내기`만 넣어 돌린다. 로그에 `정한 시각이 되어`와 `다시 시작합니다`가 차례로 나와야 한다 | 로그에서 멈춘 자리를 찾아 고친다. |

급히 올려야 하면 [원본과의 차이](#원본과의-차이)에 적은 이 기능의 patch 두 부분과 `overlay/` 파일을 빼고, `tests/korean-game`에서 `ScheduledInterrupt` 부분도 뺀다. 그룹 파일에 남은 설정은 무시된다. 그동안 새벽 1시를 넘겨 돌리지 않는다.

## 원본 파일 수정분 만들기

`overlay/`로 해결할 수 없을 때만 한다. 저장소 루트에서 원본 파일을 `.cache/patch/`의 `a`, `b`에 같은 경로로 복사하고 `b`만 고친 뒤, `.cache/patch`에서 차이를 저장한다. `<이름>`은 수정 목적이다.

```powershell
git diff --no-index --no-prefix --output=../../patches/<이름>.patch a b
```

`scripts/build.ps1`로 적용되는지 확인하고 아래 표에 적는다. 기존 patch가 고친 파일을 다시 고치면 그 patch를 고친다.

## 원본과의 차이

등급은 업데이트가 막힐 때의 처리다. `필수`는 고친 뒤에 올리고, `선택`은 그 기능을 빼고 올릴 수 있다.

| 위치 | 내용 | 등급 |
|---|---|---|
| `patches/korean-ui.patch` · `Service/I18n/I18nService.cs` | 한국어 UI 선택 항목 등록 | 필수 |
| `patches/korean-ui.patch` · `App.xaml.cs` | 화면 문구 번역 시작 한 줄 | 필수 |
| `overlay/BetterGenshinImpact/Service/I18n/` | 화면에 직접 적힌 문구를 번역하는 코드 | 필수 |
| `overlay/BetterGenshinImpact/User/I18n/` | 번역표 | 필수 |
| `patches/korean-ui.patch` · `Service/Notification/NotificationService.cs` | 알림 본문과 테스트 알림 번역 두 줄(`KoreanTextPatcher.TranslateNotification`) | 선택 |
| `patches/korean-ui.patch` · `Service/Notification/NotificationConfig.cs` | 디스코드 알림 기본 이름 한 줄(`BetterGI·Ko`) | 선택 |
| `patches/korean-ui.patch` · `Service/ChildSession/`, `View/Controls/ChildSession/`, `ViewModel/Windows/ChildSessionWindowViewModel.cs` | Windows가 그리는 분리 데스크톱 창의 문구 번역 | 선택 |
| `patches/korean-game.patch` · `Core/Script/EngineExtend.cs` | 스크립트에 `gameLanguageSwitch`, `partySwitch` 등록 | 필수 |
| `patches/korean-game.patch` · `GameTask/GameLoading/GameLoading.cs` | 한국어 로그인 화면 판정 | 필수 |
| `overlay/BetterGenshinImpact/GameTask/KoreanGame/`, `User/JsScript/GameLanguageSwitch/` | 확인하는 언어 전환과 로그인 판정 | 필수 |
| `overlay/BetterGenshinImpact/GameTask/KoreanGame/PartySwitch.cs`, `PartyNameMatcher.cs`, `User/JsScript/PartySwitch/` | 한국어 이름으로 파티 전환. 원본의 파티 화면 판정(`Bv.IsInPartyViewUi`), `PartyBtnChooseView` 이미지, `ReturnMainUiTask`에 기댄다 | 선택 |
| `overlay/BetterGenshinImpact/User/JsScript/SendNotification/` | 디스코드 알림 보내기. 원본의 `notification.send`에 기댄다 | 선택 |
| `patches/korean-game.patch` · `Service/ScriptService.cs`, `View/Pages/View/ScriptGroupConfigView.xaml`, `overlay/BetterGenshinImpact/`의 `Service/ScriptService.ScheduledGroup.cs`, `Core/Script/Group/ScriptGroupConfig.ScheduledGroup.cs`, `GameTask/KoreanGame/ScheduledInterrupt.cs`, `View/Pages/View/ScheduledGroupView.xaml`(`.cs` 포함) | 정한 시각에 다른 그룹 실행. 원본 수정은 각각 한 줄이다([점검](#정한-시각에-다른-그룹-실행-점검)) | 선택 |
| `overlay/BetterGenshinImpact/User/JsScript/WaitUntil/` | 정한 시각까지 대기 | 선택 |
| `overlay/BetterGenshinImpact/Service/I18n/Monster*.cs` | 몬스터 고르기. 원본 입력 칸 이름(`SettingItem.ToControl`)에 기댄다 | 선택 |
| `overlay/BetterGenshinImpact/Service/Ui/KoreanMenuHider.cs` | 메뉴 숨김. 원본의 페이지 이름과 `RootNavigation`에 기댄다 | 선택 |

업데이트 알림 끄기처럼 설정값으로 되는 것은 코드가 아니라 [배포 파일](build.md#배포-파일의-구성)에서 처리한다.
