# 빌드와 배포

설치용 ZIP을 만들어 저장소의 `dist/BetterGI`에 풀어 쓴다. ZIP에는 .NET 런타임이 들어 있어, 다른 PC에는 영문 경로에 압축만 풀면 된다.

## 배포 파일의 구성

`scripts/make-package.ps1`은 원본 공식 배포본(`dist/BetterGI_v<버전>.7z`, 없으면 내려받음) 위에 조립한 한국어판 Release 빌드, 번역표, `한국어로_설정.cmd`를 얹어 `dist/BetterGI_v<원본 버전>-ko.zip`을 만든다. 공식 배포본에서는 스크립트 저장소 화면을 가져오고 업데이트 프로그램(`BetterGI.update.exe`)은 뺀다. `스크립트_받기.cmd`, `작업그룹_새로_만들기.cmd`, 기본 그룹(`starter-groups/`)을 함께 넣는다. 개인 설정(`User/config.json`), 구독 스크립트, 라이선스가 표시되지 않은 지도 편집기는 ZIP에서 제외한다. 수정 소스는 `한국어판_소스/`에 담는다.

프로그램이 쓰지 않는 파일은 뺀다(약 77MB). 빼는 목록은 `scripts/upstream.ps1`의 `Remove-UnusedFiles`에 있고, 원본이 그 모델을 다시 쓰는지는 [원본 의존 검사](update-upstream.md#올리기)가 본다.

- 예전 글자 인식 모델(PaddleOCR V4, 한국어를 뺀 V5)
- 한국어·중국어를 뺀 .NET 언어 파일, 개발용 파일(`DirectML.Debug.dll`, WebView2 설명 파일)

실행 파일은 압축하지 않는다. 압축하면 294MB가 122MB로 줄지만 켜 둔 동안 메모리를 약 100MB 더 쓴다(2026-12-24 측정).

## 개발 환경 준비

새 PC에서 저장소를 받은 뒤 한 번 한다. 필요한 도구는 [외부 의존성](dependencies.md#개발-도구)에 있다.

```powershell
git config core.hooksPath .githooks
powershell -ExecutionPolicy Bypass -File scripts/build.ps1
dotnet run --project tests/korean-game
powershell -ExecutionPolicy Bypass -File scripts/check-i18n.ps1
```

- 첫 `build.ps1`은 `upstream.json`의 원본을 `.cache/upstream/`에 받고 NuGet 패키지를 `packages/`에 받는다(오래 걸린다). `빌드 성공`이 나오면 준비가 끝났다.
- `dist/`, `packages/`, `.cache/`는 Git에 없으며 위 명령이 만든다. 쓰던 프로그램 폴더는 따로 옮긴다.
- Claude Code에서 열면 `.claude/settings.json`이 훅 설정을 대신 한다.

## zip 만들기

받아오는 것과 개발 PC에 필요한 도구는 [외부 의존성](dependencies.md)에 있다. 원본 버전은 `upstream.json`을 따른다. 같은 원본 버전의 ZIP은 같은 이름으로 덮어쓴다. ZIP은 개인용이다([배포 범위](dependencies.md#저장소와-배포물에-들어가는-것)).

```powershell
powershell -ExecutionPolicy Bypass -File scripts/make-package.ps1
```

## 설치와 갱신

- **처음:** [사용 가이드의 준비](guide.md#준비-처음-한-번)를 따른다.
- **`한국어로_설정.cmd`:** 화면 언어를 한국어로 바꾸고 업데이트 알림을 끈다. 디스코드 알림 이름이 원본 기본값이면 `BetterGI·Ko`로 바꾼다. [JS 알림 허용 여부](guide.md#중간-알림-보내기)는 저장된 값이 없을 때만 켠다. 정지(`F10`)와 일시정지(`F9`) 단축키도 저장된 값이 없을 때만 넣는다. 이전 판에서 남은 `BetterGI.update.exe`는 `.bak`으로 이름을 바꾼다. `User/Pulonia/ScriptResources/repositories.json`의 공식 스크립트 저장소 경로가 이 폴더와 다르면 이 폴더 기준으로 고친다(폴더를 옮기거나 이름을 바꾼 뒤 `官方仓库配置无效`가 나오는 것을 막는다. 이전 값은 `.bak`). 이 밖의 설정은 바꾸지 않으며, 이전 설정은 `User/config.json.bak`에 남긴다. BetterGI를 끄고 실행한다.
- **사용 폴더:** `dist/BetterGI`다. 다른 곳에 설치해 쓰고 있다면 그 폴더를 갱신한다.
- **갱신:** [쓰던 폴더 갱신하기](#쓰던-폴더-갱신하기)를 따른다.
- **번역만 갱신:** `ko.extra.json` 하나를 `User\I18n\`에 덮어쓰고 BetterGI를 다시 시작한다.
- 설정이나 트레이 메뉴에서 업데이트를 **설치하지 않는다.** 원본(중국어판)으로 덮어쓴다.
- **확인한 스크립트 받기:** `스크립트_받기.cmd`를 실행한다. 없는 스크립트와 확인한 버전보다 낮은 스크립트, 빠진 특산물 경로를 받는다. 작업 그룹이 하나도 없으면 [기본 그룹](guide.md#파티-만들기)을 만든다. 받는 버전과 기존 경로를 교체하는 방법은 [스크립트 관리](scripts.md)를 참고한다. 프로그램에서 구독해 받으면 저장소의 최신본이 온다.
- **작업 그룹 새로 만들기:** 원할 때만 `작업그룹_새로_만들기.cmd`를 실행하고 `y`를 입력한다. BetterGI를 끄고 실행한다. 기존 그룹을 **모두** 지우고(직접 만든 그룹 포함) 기본 그룹을 새로 만든다. 지운 그룹은 `User\ScriptBackup\<날짜-시각>\ScriptGroup\`에 남으며, `User\ScriptGroup\`에 다시 복사하면 되살아난다. 없거나 낮은 스크립트도 함께 받는다.

### 쓰던 폴더 갱신하기

에이전트에게 맡기면 저장소를 최신으로 받아 [ZIP을 만든](#zip-만들기) 뒤 아래 순서를 따른다. `.cmd`는 키 입력을 기다리므로 `스크립트_받기.cmd` 대신 그 폴더의 `ko-fetch-scripts.ps1`을 실행한다.

1. 분리 데스크톱 창을 닫고 BetterGI를 끈다.
2. 되돌릴 수 있게 `User` 폴더를 다른 곳에 복사해 둔다.
3. 새 ZIP을 **사용 폴더에 덮어써** 푼다. 도중에 멈췄으면 켜지 말고 다시 푼다.
4. `스크립트_받기.cmd`를 실행한다. 확인한 버전보다 낮은 스크립트만 올린다. 쓰던 작업 그룹은 그대로다. 새 기본 그룹으로 바꾸려면 대신 [`작업그룹_새로_만들기.cmd`](#설치와-갱신)를 실행한다.
5. BetterGI를 켠다.

| 남는 것 | 바뀌는 것 |
|---|---|
| 설정, 작업 그룹, 로그, 실행 기록, 구독한 스크립트 | 프로그램 파일, 번역표(`User/I18n`), 함께 넣는 자체 제작 스크립트, 기본 제공 파일(`User/avatar_macro_default.json`, `User/AutoGeniusInvokation`, `User/AutoFight`의 기본 파일) |

바뀌는 것 중 직접 고친 파일이 있으면 2번의 복사본에서 되살린다.

- **올린 스크립트:** 이전 폴더는 `User\ScriptBackup\<날짜-시각>\`에 남는다. 스크립트가 `manifest.json`에 적어 둔 저장 파일은 새 폴더로 옮기고, 스크립트 파일을 직접 고친 내용은 옮기지 않는다. 더 새 버전을 받아 둔 스크립트는 그대로다.
- **원본의 작업 실행 상태:** 이전 형식이면 켤 때 `User\Pulonia\instances\` 아래에 `.old` 파일로 보관하고 새로 만든다. 대기 중이던 `작업 계획` 실행은 이어지지 않는다.
- **원본 0.68.0에서 올릴 때:** 원본의 `작업 계획`에서 만든 계획과 `코마니야(test)`의 보유 기록은 새 버전이 읽지 못한다. 옛 파일은 지우지 않으므로, 계속 봐야 하면 이전 버전 폴더를 따로 남긴다. 홈의 그룹은 그대로 쓴다.

## 앱 아이콘

`branding/`의 `logo.png`와 `logo.ico`가 조립할 때 원본 아이콘을 대신한다. 원본의 키라라와 짝이 되는 카치나이며 ChatGPT로 만든 그림이다. 모양을 바꾸려면 배경이 투명한 정사각형 그림으로 `logo-source.png`를 바꾸고, `make-logo.py`에서 작은 아이콘에 쓸 얼굴 자리를 맞춘 뒤 다시 만든다.

```powershell
uv run --no-project --with pillow branding/make-logo.py
```

## 안 쓰는 메뉴 숨기기

홈의 `전체 메뉴 보기`로 펼쳤을 때도 안 보이게 할 메뉴를 고른다. 원본의 시작 화면과 `설정`은 프로그램이 기대는 화면이라 숨길 수 없다.

프로그램을 한 번 켜면 `User/korean-menu.json`이 생긴다. 숨길 메뉴의 값을 `true`로 바꾸고 다시 시작한다. 파일을 지우면 모두 다시 보인다.

## 판정 규칙과 실행 순서 검사

화면 글자 판정, 파티 이름 비교, 생일 목록과 건너뛰기, 그룹을 끼울 시각과 건너뛰는 조건, 생일 편지와 끼워 넣기의 우선순위, 멈춘 작업을 다시 시작하는 순서, 홈의 실행 상태와 남은 시간 표시, 분리 데스크톱의 상태와 본창이 시키는 일의 유효 시간, 이전 형식의 작업 실행 상태 보관을 게임 없이 검사한다.

```powershell
dotnet run --project tests/korean-game
```

특산물 채집 스크립트의 경로 선택, 재생성 기록, 정지와 실패 처리는 Node로 검사한다.

```powershell
node --test tests/korean-game/specialty-gather.test.cjs
```

## CI

검증은 로컬에서 한다. `.github/workflows/ci.yml`은 수동 실행 전용이며, 위의 빌드와 검사를 깨끗한 Windows 환경에서 돌린다. 다음 경우에 실행한다.

- 릴리스 직전, 태그를 붙일 커밋의 확인
- Dependabot의 GitHub Actions 갱신 PR을 병합하기 전

```powershell
gh workflow run ci.yml --ref <브랜치>
```
