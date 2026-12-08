# 원본 업데이트 반영 절차

원본의 **정식 릴리스**만 반영한다. 자동으로 실행되지 않으며, 원할 때(원신 업데이트 후 등) 직접 하거나 에이전트에게 "upstream 업데이트 반영해줘"라고 요청한다.

## 1. 새 릴리스 확인

```powershell
powershell -File Build/Scripts/update-upstream.ps1 -CheckOnly
```

## 2. 병합과 검사

작업 중인 변경이 없는 `ko` 브랜치에서 실행한다.

```powershell
powershell -File Build/Scripts/update-upstream.ps1
```

스크립트는 `sync/<태그>` 브랜치를 만들어 릴리스를 병합하고, `AGENTS.md`의 원본 구역을 새 릴리스 내용으로 채우고(위쪽 한국어판 규칙은 유지), 번역 검사와 빌드를 한다. `uv`가 필요하다. **푸시하지 않고 `ko`를 바꾸지 않는다.** 단위 테스트까지 하려면 `-RunTests`를 붙인다(관리자 권한 창이 뜰 수 있다).

## 3. 마무리

1. 충돌이 나면: 원본 변경을 우선해 해결하고, 한국어판 줄([차이 확인](#한국어판과-원본의-차이))만 다시 넣는다.
2. 번역 검사에 `누락`이 있으면 `ko.json`에 번역을 추가하고, `원본에서 사라진 키`는 지운다. 화면에 직접 적힌 새 문구는 검사되지 않으므로 보이는 대로 `ko.extra.json`에 추가한다. 새 원신 버전을 지원하는 릴리스면 [용어 사전도 갱신](../../.agents/skills/ko-update-glossary/SKILL.md)한다.
3. `Docs/ko/status.md`를 현재 상태로 고치고 커밋한다.
4. `ko`에 반영한다.

```powershell
git switch ko
```

```powershell
git merge --ff-only sync/<태그>
```

5. [zip](build.md#zip-만들기)을 새로 만들고, 게임에서 [확인 항목](guide.md#처음-실행에서-확인할-것)을 통과하면 푸시한다.

되돌리려면 `git switch ko` 후 `git branch -D sync/<태그>`를 실행한다.

## 0.67.0 다음 릴리스에서 예상되는 충돌

원본 개발 브랜치 `refactor/20260930`에서 언어 선택 구조가 바뀌었다. 이 구조가 릴리스에 들어오면 `CultureInfoNameToKVPConverter.cs`(원본에서 삭제)와 `CommonSettingsPage.xaml`에서 충돌한다. 다음과 같이 해결한다.

1. `CultureInfoNameToKVPConverter.cs`는 삭제하고, `CommonSettingsPage.xaml`은 원본 것을 쓴다.
2. `CommonSettingsPageViewModel.cs`의 `UiLanguageDict`는 지운다. 자동 병합되므로 직접 확인해야 한다.
3. `Service/I18n/I18nService.cs`의 `BuiltinLanguages`에 한 줄을 넣는다. `ko.json`은 그대로 `User/I18n`에 둔다.

```csharp
new("ko", "한국어"), // 한국어판: 한국어 UI
```

릴리스 시점의 원본 구조가 다를 수 있으므로 적용 전에 위 파일들을 확인한다.

## 한국어판과 원본의 차이

원본 파일은 고치지 않는 것이 원칙이다. 고친 것은 다음뿐이다.

| 파일 | 내용 |
|---|---|
| 언어 목록 관련 파일 | 한국어 선택 항목 |
| `App.xaml.cs` | 화면 문구 번역 시작 한 줄 |
| `AGENTS.md` | 위쪽에 한국어판 규칙 추가. 아래 원본 구역은 `ko-agents.py`가 채운다 |

실제 차이는 마지막으로 병합한 태그와 비교해 확인한다.

```powershell
git diff --stat --diff-filter=M (git describe --tags --abbrev=0 --exclude '*-ko.*') ko
```

업데이트 알림 끄기처럼 설정값으로 되는 것은 코드가 아니라 [배포 파일](build.md#배포-파일의-구성)에서 처리한다.

## 저장소 설정

`origin`은 한국어판, `upstream`은 원본(푸시 차단)이다. 새로 클론했을 때의 설정은 [AGENTS.md](../../AGENTS.md)에 있다.
