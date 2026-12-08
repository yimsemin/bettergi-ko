# 빌드와 배포

개발 PC에서 zip을 만들어 [릴리스](https://github.com/yimsemin/bettergi-ko/releases)에 올리고, 사용하는 PC에는 압축만 푼다. 사용하는 PC에는 개발환경이 필요 없다.

## 배포 파일의 구성

저장소 소스만 빌드하면 **스크립트 저장소 화면(`Assets/Web/ScriptRepo`)과 지도 편집기(`Assets/Map/Editor`)가 빠진다.** 원본은 배포할 때 별도 저장소([bettergi-script-web](https://github.com/zaodonganqi/bettergi-script-web), [bettergi-map](https://github.com/huiyadanli/bettergi-map))에서 만들어 넣는다. 그래서 `make-ko-package.ps1`은 다음 순서로 만든다.

1. 마지막으로 병합한 태그와 같은 버전의 **원본 공식 배포본**(`BetterGI_v<버전>.7z`)을 `dist`에 내려받는다(이미 있으면 재사용).
2. `extract-7z.cs`로 푼다. Windows 내장 `tar`는 한글 Windows에서 중국어 파일 이름을 풀지 못한다.
3. 빈 폴더에 한국어판을 빌드해 그 위에 덮어쓴다. 출력 폴더를 재사용하면 `User/I18n`이 비거나 실행 설정이 섞일 수 있다.
4. 번역 파일(`User/I18n`)을 직접 복사한다.
5. `User/config.json`과 지도 편집기(라이선스 표시 없음)를 빼고 `한국어로_설정.cmd`(와 `ko-setup.ps1`), `LICENSE`, `한국어판_안내.txt`를 넣어 `dist/BetterGI-ko_v<원본 버전>-ko.<순번>.zip`으로 묶는다.

스크립트(`JsScript`)는 zip에 없다. 사용하는 PC에서 구독해 받는다.

## zip 만들기

개발 PC에 필요한 것: Windows, Git, .NET 10 SDK, 로그인한 `gh`, 인터넷. 번역·지침 도구에는 `uv`도 필요하다. 저장소는 원본 릴리스 태그가 있어야 한다(`upstream` 원격 설정은 [AGENTS.md](../../AGENTS.md)의 "새로 클론했을 때" 후 `git fetch upstream --tags`).

```powershell
powershell -File Build/Scripts/make-ko-package.ps1
```

결과물은 .NET 내장 빌드라 실행하는 PC에 .NET을 설치할 필요가 없다.

## 설치와 갱신

- **처음:** zip을 `C:\BetterGI`처럼 영문 경로에 풀고, `한국어로_설정.cmd`를 한 번 실행한 뒤 `BetterGI.exe`를 켠다.
- **`한국어로_설정.cmd`:** 화면 언어를 한국어로 바꾸고 업데이트 알림을 끈다. 이미 설정이 있어도 이 두 가지만 바꾸며 이전 설정은 `User/config.json.bak`에 남긴다. BetterGI를 끄고 실행한다. 언어를 바꿨거나 알림이 다시 뜰 때도 쓸 수 있다.
- **갱신:** BetterGI를 끄고 새 zip을 **기존 폴더에 덮어써** 푼다. 설정, 받은 스크립트, 실행 기록은 남는다. 기본 제공 파일(`User/avatar_macro_default.json`, `User/AutoGeniusInvokation`)을 직접 고쳤다면 먼저 따로 복사해 둔다.
- **번역만 갱신:** `ko.extra.json` 하나를 `User\I18n\`에 덮어쓰고 BetterGI를 다시 시작한다.
- 설정이나 트레이 메뉴에서 업데이트를 직접 확인해 **설치하지 않는다.** 원본(중국어판)으로 덮어쓴다.

## 개발용 확인

컴파일 확인 명령은 [AGENTS.md](../../AGENTS.md)의 "编译验证"에 있다. 단위 테스트에는 `-p:Platform=x64`를 붙이지 않는다. 붙이면 출력 폴더가 한 단계 깊어져 테스트 이미지를 찾지 못한다.

## 공개 배포

릴리스에는 zip과 `ko.extra.json`을 함께 올린다.

| 바뀐 것 | 할 일 |
|---|---|
| 번역만 (`ko.extra.json`) | 커밋·푸시하고 최신 릴리스의 `ko.extra.json`을 교체한다. 설명에 날짜와 바뀐 내용을 한 줄 적는다. |
| 한국어판 코드, `ko.json`, 배포 구성 | 순번을 올려 새 릴리스를 만든다. |
| 원본 새 릴리스 반영 | 순번 1로 새 릴리스를 만든다. |

버전과 태그는 `<원본 버전>-ko.<순번>`이다. 새 릴리스는 푸시한 `ko`에서 만든다. 아래는 `0.67.0-ko.2`의 예다.

```powershell
powershell -File Build/Scripts/make-ko-package.ps1 -Revision 2
```

```powershell
gh release create 0.67.0-ko.2 dist/BetterGI-ko_v0.67.0-ko.2.zip BetterGenshinImpact/User/I18n/ko.extra.json -R yimsemin/bettergi-ko --target ko --title 0.67.0-ko.2
```

번역만 교체할 때:

```powershell
gh release upload 0.67.0-ko.2 BetterGenshinImpact/User/I18n/ko.extra.json -R yimsemin/bettergi-ko --clobber
```

`ko.extra.json` 링크가 최신 릴리스를 가리키므로 릴리스를 사전 릴리스(pre-release)로 만들지 않는다.
