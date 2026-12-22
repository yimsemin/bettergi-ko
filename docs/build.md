# 빌드와 배포

개발 PC에서 ZIP을 만들고, 쓰는 PC에는 압축만 푼다. ZIP에는 .NET 런타임이 들어 있다.

## 배포 파일의 구성

`scripts/make-package.ps1`은 원본 공식 배포본(`dist/BetterGI_v<버전>.7z`, 없으면 내려받음) 위에 조립한 한국어판 Release 빌드, 번역표, `한국어로_설정.cmd`를 얹어 `dist/BetterGI_v<원본 버전>-ko.zip`을 만든다. 공식 배포본에서는 스크립트 저장소 화면을 가져오고 업데이트 프로그램(`BetterGI.update.exe`)은 뺀다. `스크립트_받기.cmd`를 함께 넣는다. 개인 설정(`User/config.json`), 구독 스크립트, 라이선스가 표시되지 않은 지도 편집기는 ZIP에서 제외한다. 수정 소스는 `한국어판_소스/`에 담는다.

## 개발 환경 준비

새 PC에서 저장소를 받은 뒤 한 번 한다. 필요한 도구는 [외부 의존성](dependencies.md#개발-도구)에 있다.

```powershell
git config core.hooksPath .githooks
powershell -File scripts/build.ps1
dotnet run --project tests/korean-game
powershell -File scripts/check-i18n.ps1
```

- 첫 `build.ps1`은 `upstream.json`의 원본을 `.cache/upstream/`에 받고 NuGet 패키지를 `packages/`에 받는다(오래 걸린다). `빌드 성공`이 나오면 준비가 끝났다.
- `dist/`, `packages/`, `.cache/`는 Git에 없으며 위 명령이 만든다. 쓰던 프로그램 폴더는 따로 옮긴다.
- Claude Code에서 열면 `.claude/settings.json`이 훅 설정을 대신 한다.

## zip 만들기

받아오는 것과 개발 PC에 필요한 도구는 [외부 의존성](dependencies.md)에 있다. 원본 버전은 `upstream.json`을 따른다. 같은 원본 버전의 ZIP은 같은 이름으로 덮어쓴다.

```powershell
powershell -File scripts/make-package.ps1
```

## 설치와 갱신

- **처음:** ZIP을 `C:\BetterGI`처럼 영문 경로에 풀고, `한국어로_설정.cmd`를 한 번 실행한 뒤 `BetterGI.exe`를 켠다.
- **`한국어로_설정.cmd`:** 화면 언어를 한국어로 바꾸고 업데이트 알림을 끈다. 디스코드 알림 이름이 원본 기본값이면 `BetterGI·Ko`로 바꾼다. 이전 판에서 남은 `BetterGI.update.exe`는 `.bak`으로 이름을 바꾼다. `User/Pulonia/ScriptResources/repositories.json`의 공식 스크립트 저장소 경로가 이 폴더와 다르면 이 폴더 기준으로 고친다(폴더를 옮기거나 이름을 바꾼 뒤 `官方仓库配置无效`가 나오는 것을 막는다. 이전 값은 `.bak`). 바꾸는 것은 이 네 가지뿐이며 이전 설정은 `User/config.json.bak`에 남긴다. BetterGI를 끄고 실행한다.
- **개발 PC의 사용 폴더:** `dist/BetterGI` 하나만 두고 이름을 바꾸지 않는다. 새 버전마다 폴더를 만들지 않고 아래 갱신 방식으로 덮어쓴다. 버전은 ZIP 파일 이름(`dist/BetterGI_v<버전>-ko.zip`)에만 남는다.
- **갱신:** BetterGI를 끄고 새 ZIP을 **기존 폴더에 덮어써** 푼다. 설정, 받은 스크립트, 실행 기록은 남는다. 기본 제공 파일(`User/avatar_macro_default.json`, `User/AutoGeniusInvokation`)을 직접 고쳤다면 먼저 따로 복사해 둔다. ZIP의 `User/AutoFight` 기본 파일도 덮어쓴다.
- **번역만 갱신:** `ko.extra.json` 하나를 `User\I18n\`에 덮어쓰고 BetterGI를 다시 시작한다.
- 설정이나 트레이 메뉴에서 업데이트를 **설치하지 않는다.** 원본(중국어판)으로 덮어쓴다.
- **확인한 스크립트 받기:** `스크립트_받기.cmd`를 실행한다. 이미 있는 스크립트는 건너뛴다. 어떤 스크립트를 어느 버전으로 받는지는 [스크립트 관리](scripts.md)가 정한다. 프로그램에서 구독해 받으면 저장소의 최신본이 온다.

## 안 쓰는 메뉴 숨기기

프로그램을 한 번 켜면 `User/korean-menu.json`이 생긴다. 숨길 메뉴의 값을 `true`로 바꾸고 다시 시작한다. 파일을 지우면 모두 다시 보인다.

## 화면 판정 검사

```powershell
dotnet run --project tests/korean-game
```

## CI

검증은 로컬에서 한다. `.github/workflows/ci.yml`은 수동 실행 전용이며, 위의 빌드·검사 네 가지를 깨끗한 Windows 환경에서 돌린다. 다음 경우에 실행한다.

- 릴리스 직전, 태그를 붙일 커밋의 확인
- Dependabot의 GitHub Actions 갱신 PR을 병합하기 전

```powershell
gh workflow run ci.yml --ref <브랜치>
```

## 남에게 줄 때

ZIP은 개인용이다. 다른 사람에게는 저장소를 받아 직접 빌드하게 한다([배포 범위](dependencies.md#저장소와-배포물에-들어가는-것)).
