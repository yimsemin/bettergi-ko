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

원본 의존 검사(`scripts/check-upstream-deps.ps1`)는 빌드가 잡지 못하는 것을 본다. `overlay/`가 이름으로 찾는 원본의 화면 판정 이미지·페이지·창·입력 칸, 편지함을 열 때 잘라 쓰는 우편 아이콘 그림과, `overlay/`의 파일이 원본 파일과 경로가 겹치는지, [생일 편지와 그룹 끼워 넣기](#생일-편지와-그룹-끼워-넣기-점검)가 기대는 실행 방식과 [홈](guide.md#홈)이 기대는 시작 화면·왼쪽 메뉴의 자리·스크립트 로그 이름이 그대로인지, 보상 받기가 비교하는 결과 문구와 아이콘 위치, ZIP에서 뺀 글자 인식 모델, 원본의 저장 데이터 형식 번호도 본다. 문제가 나와도 `upstream.json`은 되돌리지 않는다.

## 마무리

1. patch가 안 맞으면 `.cache/upstream/<새 태그>/`의 파일을 보고 `patches/`를 고친다.
2. 번역 검사에 `누락`이 있으면 `overlay/BetterGenshinImpact/User/I18n/ko.json`에 번역을 추가하고, `원본에서 사라진 키`는 지운다. 화면에 직접 적힌 새 문구는 `ko-untranslated.py`의 `COVERED`에 적은 화면만 검사된다. 그 밖의 새 문구는 [번역 대상 기준](translation.md#번역-대상-기준)에 맞는 것을 `ko.extra.json`에 추가한다. 새 원신 버전을 지원하는 릴리스면 [용어 사전도 갱신](../.agents/skills/ko-update-glossary/SKILL.md)한다.
3. 아래 [생일 편지와 그룹 끼워 넣기 점검](#생일-편지와-그룹-끼워-넣기-점검)을 한다.
4. [ZIP](build.md#zip-만들기)을 만들어 게임에서 [확인 항목](guide.md#처음-실행에서-확인할-것)을 확인하고, [검증 기록](verification.md)을 고친다.

## 생일 편지와 그룹 끼워 넣기 점검

원본이 그룹을 실행하고 취소하는 방식에 기대므로 업데이트할 때마다 본다.

| 확인할 것 | 방법 | 달라졌으면 |
|---|---|---|
| 원본 실행에 연결한 수정분이 들어간다 | `build.ps1` | `RunMulti`에서 `ExecuteProject`를 부르는 곳을 `ExecuteProjectWithInterrupts`로 바꾸고, `CopyProjectProperties`에 `Origins.AddOrUpdate(target, source)`를 더한다. `StartGroups`에서 실행을 시작한 시각과 그룹 순서를 전한다. |
| 항목을 실행하는 곳이 한 곳이고, `NormalEndException`이 그룹을 멈추고, 스크립트 취소 방식이 그대로다 | `check-upstream-deps.ps1` | 나온 문구의 파일을 읽고 `ScriptService.Interrupts.cs`와 기능별 파일을 고친다. |
| 멈출 시각, 먼저 할 일, 끼우기를 건너뛰는 조건 | `dotnet run --project tests/korean-game` | 실패한 규칙을 보고 `ScheduledInterrupt.cs`, `BirthdayMailTime.cs`, `ScheduledGroupRule.cs`를 고친다. |
| 원본에 같은 기능이 생겼는지 | 릴리스 설명과 그룹 설정 창 | 같은 동작을 제공하면 해당 기능을 원본으로 바꾼다. |
| 작업을 취소한 뒤 남는 상태 | `GameTask/RunnerContext.cs`의 `Clear()`에 새 값이 생겼는지 | `ResetAfterStop`에 더한다. |
| 게임에서의 동작 | `BirthdayMailTime.cs`의 두 시각을 몇 분 뒤로 바꾼 시험 빌드로 짧은 그룹을 돌린다. 끼울 시각을 편지 대기 안으로 정해 편지를 먼저 기다리고, 끼운 그룹이 끝난 뒤 원래 언어·파티와 작업으로 돌아가는지 확인한다. | 로그에서 멈춘 자리를 찾아 고친다. |

급히 올려야 하면 점검을 마치지 못한 기능을 홈에서 끈다. 생일 편지 기능을 껐으면 게임이 중국어인 채로 새벽 1시를 넘겨 돌리지 않는다.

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
| `patches/korean-ui.patch` · `App.xaml.cs`, `overlay/BetterGenshinImpact/`의 `Service/Ui/KoreanHomeShell.cs`, `HomeEngine.cs`, `HomeRunTracker.cs`, `ChildRunStatus.cs`, `ChildRunCommand.cs`, `ChildRunStore.cs`, `RunProgress.cs`, `RunProgressListener.cs`, `View/Pages/KoreanHome*`·`KoreanGuide*`, `ViewModel/Pages/KoreanHome*`·`KoreanGuide*`, `Service/KoreanUpdate.cs`, `Service/Ui/KoreanUpdateRule.cs`, `View/Controls/KoreanHotKeyBox.cs` | 홈, 사용 안내, 창 제목. 사용 안내를 연 적이 있는지는 `User/korean-guide-seen.txt`로 안다. 켤 때마다 중국 서버의 새 리딤코드 알림(`RedeemCodeCnFeedsNotificationEnabled`)을 끄고, 클립보드의 리딤코드 창(`ClipboardListenerEnabled`)은 처음 한 번만 끈다(`User/korean-clipboard-code-off.txt`). 분리 데스크톱의 진행 상황은 `User/korean-child-run.json`으로 바깥 창에 전하고, 바깥 창이 시키는 일은 `User/korean-child-command.json`으로 받는다. 남은 시간은 원본이 외부 프로그램에 로그를 전하는 통로(`ExternalLogHub`)에서 스크립트의 `当前进度` 로그를 읽어 안다. 원본의 새 버전 창은 `NotShowNewVersionNoticeEndVersion`을 높은 값으로 두어 막는다. 단축키는 원본 `HotKeyPageViewModel`의 항목을 쓰고, 입력 칸은 `HotKeyTextBox`를 상속한다. 원본 수정은 등록 한 줄과 제목 한 줄이다. 원본의 시작 화면, 왼쪽 메뉴 구조, 스케줄러의 명령에 기댄다. 빼면 원본 시작 화면으로 열린다. 실행 상태를 알리는 `ScriptService.Interrupts.cs`와 기능별 파일의 줄도 함께 뺀다 | 선택 |
| `patches/korean-ui.patch` · `App.xaml.cs`, `overlay/BetterGenshinImpact/Service/Ui/OldRunState.cs` | 켤 때 이전 형식의 작업 실행 상태(`User/Pulonia/instances/*/state.json`)를 `.old`로 보관한다. 원본의 `PuloniaTaskState.CurrentSchemaVersion`에 기댄다. 빼면 갱신한 폴더에서 원본이 매초 오류를 남긴다 | 선택 |
| `patches/korean-welcome.patch` · `View/Windows/WelcomeDialog.xaml` | 처음 실행 팝업에 한국어판 저장소를 더하고 처음 사용 링크를 한국어판 사용 가이드로 바꾼다. 긴 문구는 줄을 바꾸고 창 높이를 내용에 맞춘다 | 선택 |
| `patches/korean-child-launch.patch` · `Service/ChildSession/ChildSessionService.cs`, `overlay/BetterGenshinImpact/Service/ChildSession/ChildBetterGiLaunchGuard.cs` | 홈의 `분리 데스크톱의 BetterGI 켜기`. 자동 실행, 분리 데스크톱 메뉴, 홈의 실행 요청이 겹치지 않게 한다. 빼면 홈의 단추도 함께 뺀다 | 선택 |
| `branding/` | 앱 아이콘. 조립할 때 `Resources/Images/logo.*`를 덮어쓴다 | 선택 |
| `overlay/BetterGenshinImpact/Service/I18n/` | 화면에 직접 적힌 문구를 번역하는 코드 | 필수 |
| `overlay/BetterGenshinImpact/User/I18n/` | 번역표 | 필수 |
| `patches/korean-ui.patch` · `Service/Notification/NotificationService.cs`, `Model/NotificationTestResult.cs` | 알림 본문과 테스트 알림 결과의 번역(`KoreanTextPatcher.TranslateNotification`). 테스트 알림은 `알림에 스크린샷 포함`을 켠 경우에만 게임 화면을 붙인다 | 선택 |
| `patches/korean-ui.patch` · `Service/Notification/NotificationConfig.cs` | 디스코드 알림 기본 이름 한 줄(`BetterGI·Ko`) | 선택 |
| `patches/korean-ui.patch` · `Service/ChildSession/`, `View/Controls/ChildSession/`, `ViewModel/Windows/ChildSessionWindowViewModel.cs` | Windows가 그리는 분리 데스크톱 창의 문구 번역 | 선택 |
| `patches/korean-window.patch` · `Service/ChildSession/ChildSessionService.cs`, `View/Windows/ChildSessionWindow.xaml.cs`, `ViewModel/Windows/ChildSessionWindowViewModel.cs` | 분리 데스크톱을 로그오프하면 창을 숨기지 않고 닫는다([알려진 문제](roadmap.md#알려진-문제)). 빼면 원본처럼 창을 숨긴다 | 선택 |
| `patches/korean-start.patch` · `Service/ApplicationHostService.cs` | 프로그램을 그냥 켜면 원본 시작 화면을 띄우지 않고 홈을 연다. 원본 시작 화면이 만들어질 때 준비되던 `HomePageViewModel`과 `HotKeyPageViewModel`은 `KoreanHomeShell`이 만든다. 빼면 시작 화면을 거쳐 홈으로 간다 | 선택 |
| `patches/korean-native.patch` · `Service/Instance/InstanceVisualIdentity.cs` | 창 제목·트레이에 붙는 실행 위치 이름(주 인스턴스·분리 데스크톱) 번역 한 줄 | 선택 |
| `patches/korean-native.patch` · `View/Windows/ScriptRepoWindow.xaml.cs`, `Service/RecognitionTemplateEditorService.cs`, `ViewModel/`의 파일·폴더 선택 창을 여는 곳 | Windows가 그리는 선택 창의 제목·파일 형식 번역. 창마다 `KoreanTextPatcher.Localize` 한 줄 | 선택 |
| `patches/korean-titlebar.patch` · `View/MainWindow.xaml`, `ViewModel/MainWindowViewModel.cs` | 제목 표시줄에서 리딤코드 버튼을 감추고, 테마 버튼은 어두움·밝음(Mica) 둘만 바꾼다. 저장된 Acrylic은 같은 밝기의 Mica로 바꾼다. 빼면 원본 버튼과 테마 네 가지가 된다 | 선택 |
| `patches/korean-game.patch` · `ViewModel/Pages/ScriptControlViewModel.cs` | 여러 그룹을 돌릴 때 홈에 현재 그룹과 실행 결과를 알린다. 홈이 반환값을 쓰므로 홈과 함께 두거나 뺀다 | 선택 |
| `patches/korean-game.patch` · `Core/Script/EngineExtend.cs` | 스크립트에 `gameLanguageSwitch`, `partySwitch`, `dailyRewards`, `systemActions`, `specialtyGather` 등록 | 필수 |
| `patches/korean-game.patch` · `GameTask/GameLoading/GameLoading.cs` | 한국어 로그인 화면 판정 | 필수 |
| `overlay/BetterGenshinImpact/GameTask/KoreanGame/`, `User/JsScript/GameLanguageSwitch/` | 확인하는 언어 전환과 로그인 판정 | 필수 |
| `overlay/BetterGenshinImpact/GameTask/KoreanGame/PartySwitch.cs`, `PartyNameMatcher.cs`, `User/JsScript/PartySwitch/` | 한국어 이름으로 파티 전환. 원본의 파티 화면 판정(`Bv.IsInPartyViewUi`), `PartyBtnChooseView` 이미지, `ReturnMainUiTask`에 기댄다 | 선택 |
| `overlay/BetterGenshinImpact/GameTask/KoreanGame/DailyRewards.cs`, `DailyRewardText.cs`, `User/JsScript/`의 `CraftResin/`, `EncounterPoints/`, `GuildRewards/`, `BattlePass/`, `SereniteaPot/`, `ClaimMail/` | 보상 받기 작업. 원본 `GameTask/Common/Job`의 작업을 직접 부르고, 돌려주는 중국어 결과를 비교한다. 빼면 이 작업들을 쓸 수 없다 | 선택 |
| `overlay/BetterGenshinImpact/User/JsScript/SpecialtyGather/`, `GameTask/KoreanGame/SpecialtyGatherRun.cs`, `Service/Ui/SpecialtyGatherText.cs` | 특산물 채집. 원본의 `pathingScript`와 경로 파일 형식에 기대고, 이어 돌 때 끝낸 경로는 `ScriptService.Interrupts.cs`가 전한다 | 선택 |
| `overlay/BetterGenshinImpact/User/JsScript/SendNotification/` | 디스코드 알림 보내기. 원본의 `notification.send`에 기댄다 | 선택 |
| `patches/korean-game.patch` · `Service/ScriptService.cs`, `overlay/BetterGenshinImpact/`의 `Service/ScriptService.Interrupts.cs`, `ScriptService.BirthdayMail.cs`, `ScriptService.ScheduledGroup.cs`, `BirthdayMailConfig.cs`, `ScheduledGroupConfig.cs`, `BirthdayCalendarStore.cs`, `KoreanSettingsFile.cs`, `GameTask/KoreanGame/ScheduledInterrupt.cs`, `ScheduledGroupRule.cs`, `BirthdayMailTime.cs`, `BirthdayCalendar.cs` | 생일 편지를 한국어로 받기와 정한 시각에 그룹 끼워 넣기. 원본에서 `ExecuteProjectWithInterrupts`를 호출하고 사본의 원래 항목, 실행 시작 시각과 그룹 순서를 전한다. 설정은 `User/korean-birthday-mail.json`과 `User/korean-scheduled-group.json`에 저장한다([점검](#생일-편지와-그룹-끼워-넣기-점검)) | 선택 |
| `overlay/BetterGenshinImpact/User/JsScript/WaitUntil/` | 정한 시각까지 대기 | 선택 |
| `overlay/BetterGenshinImpact/GameTask/KoreanGame/SystemActions.cs`, `User/JsScript/CloseGame/`, `SleepPC/` | 게임 끄기, 컴퓨터 절전. 원본의 `SystemControl.CloseGame`과 분리 데스크톱 인스턴스 구분(`InstanceBootstrap`)에 기댄다 | 선택 |
| `overlay/BetterGenshinImpact/Service/I18n/Monster*.cs` | 몬스터 고르기. 원본 입력 칸 이름(`SettingItem.ToControl`)에 기댄다 | 선택 |
| `overlay/BetterGenshinImpact/Service/Ui/KoreanMenuHider.cs` | 메뉴 숨김. 원본의 페이지 이름과 `RootNavigation`에 기댄다 | 선택 |

업데이트 알림 끄기처럼 설정값으로 되는 것은 코드가 아니라 [배포 파일](build.md#배포-파일의-구성)에서 처리한다.
