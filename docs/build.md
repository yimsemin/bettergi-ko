# 빌드와 배포

개발 PC에서 ZIP을 만들고, 쓰는 PC에는 압축만 푼다. ZIP에는 .NET 런타임이 들어 있다.

## 배포 파일의 구성

`scripts/make-package.ps1`은 원본 공식 배포본(`dist/BetterGI_v<버전>.7z`, 없으면 내려받음) 위에 조립한 한국어판 Release 빌드, 번역표, `한국어로_설정.cmd`를 얹어 `dist/BetterGI-ko_v<원본 버전>-ko.<순번>.zip`을 만든다. 공식 배포본에서는 스크립트 저장소 화면과 업데이트 프로그램을 가져온다. 개인 설정(`User/config.json`), 구독 스크립트, 라이선스가 표시되지 않은 지도 편집기는 ZIP에서 제외한다. 수정 소스는 `한국어판_소스/`에 담는다.

## zip 만들기

개발 PC에는 Windows, Git, .NET 10 SDK, 로그인한 `gh`, 인터넷이 필요하다. 원본 버전은 `upstream.json`을 따른다. 순번은 같은 원본 버전에서 새 패키지를 낼 때 올린다.

```powershell
powershell -File scripts/make-package.ps1 -Revision 1
```

## 설치와 갱신

- **처음:** ZIP을 `C:\BetterGI`처럼 영문 경로에 풀고, `한국어로_설정.cmd`를 한 번 실행한 뒤 `BetterGI.exe`를 켠다.
- **`한국어로_설정.cmd`:** 화면 언어를 한국어로 바꾸고 업데이트 알림을 끈다. 이 두 가지만 바꾸며 이전 설정은 `User/config.json.bak`에 남긴다. BetterGI를 끄고 실행한다.
- **갱신:** BetterGI를 끄고 새 ZIP을 **기존 폴더에 덮어써** 푼다. 설정, 받은 스크립트, 실행 기록은 남는다. 기본 제공 파일(`User/avatar_macro_default.json`, `User/AutoGeniusInvokation`)을 직접 고쳤다면 먼저 따로 복사해 둔다.
- **번역만 갱신:** `ko.extra.json` 하나를 `User\I18n\`에 덮어쓰고 BetterGI를 다시 시작한다.
- 설정이나 트레이 메뉴에서 업데이트를 **설치하지 않는다.** 원본(중국어판)으로 덮어쓴다.

## 남에게 줄 때

GPL-3.0이므로 `LICENSE`, 수정판 표시, 소스를 함께 준다. ZIP에 모두 들어 있다. [로드맵의 공개할 때](roadmap.md#공개할-때)도 확인한다.
