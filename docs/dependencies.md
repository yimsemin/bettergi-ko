# 외부 의존성

어디서 무엇을 가져오는지의 기준 문서다. 버전 번호는 여기에 복사하지 않고 정해지는 파일을 가리킨다. 원본 파일 경로는 `.cache/upstream/<태그>/` 아래이며, 없으면 `scripts/build.ps1`을 한 번 실행하면 생긴다.

원본(엔진)은 `babalae/better-genshin-impact`다. 원본과 아래 외부 저장소에는 쓰지 않으며, 이 저장소는 포크로 만들지 않는다.

## 빌드할 때

`scripts/build.ps1`이 아래를 자동으로 받는다.

| 가져오는 것 | 출처 | 라이선스 | 버전이 정해지는 곳 |
|---|---|---|---|
| 프로그램 소스 | [babalae/better-genshin-impact](https://github.com/babalae/better-genshin-impact) | GPL-3.0 | [upstream.json](../upstream.json)의 태그와 커밋. `scripts/upstream.ps1`이 커밋을 대조한다 |
| 지도, 인식 모델, 설정 데이터, VC 런타임 | nuget.org의 `BetterGI.Assets.Map`·`Model`·`Other`, `BetterGI.VCRuntime` (원천 [babalae/bettergi-libraries](https://github.com/babalae/bettergi-libraries)) | 표시 없음 | 원본 `BetterGenshinImpact/BetterGenshinImpact.csproj` |
| ncnn 연결 DLL | nuget.org의 `Guamian.BetterGI.NcnnShim` | 표시 없음 | 같음 |
| 그 밖의 라이브러리 | nuget.org | 패키지마다 다름 | 원본의 `.csproj` 파일들 |
| 7z 해제 라이브러리 | nuget.org의 `SharpCompress` | MIT | `scripts/extract-7z.cs` |

- 원본 소스는 `.cache/upstream/<태그>/`, NuGet 패키지는 `packages/`에 받는다. 둘 다 Git에 없다.
- 원본이 잠금 파일을 두지 않아 간접 의존성의 버전은 고정되지 않는다.

ZIP을 만들 때(`scripts/make-package.ps1`)만 더 필요한 것이다. 컴파일 확인에는 필요 없다.

| 가져오는 것 | 출처 | 라이선스 | 받는 방법 |
|---|---|---|---|
| 원본 공식 배포본 `BetterGI_v<버전>.7z` | 원본 저장소의 릴리스 | GPL-3.0(안에 든 지도·모델 데이터는 표시 없음) | 스크립트가 `curl.exe`로 `dist/`에 받는다. 로그인은 필요 없다 |
| 스크립트 저장소 화면(배포본 안) | [zaodonganqi/bettergi-script-web](https://github.com/zaodonganqi/bettergi-script-web)로 만든 것 | GPL-3.0 | 배포본에서 가져온다 |
| 지도 편집기(배포본 안) | [huiyadanli/bettergi-map](https://github.com/huiyadanli/bettergi-map) | 표시 없음 | ZIP에서 뺀다 |

## 저장소와 배포물에 들어가는 것

| 대상 | 내용 |
|---|---|
| Git 저장소 | 이 프로젝트의 파일(`overlay/`, `patches/`, `branding/`, `scripts/`, 문서, 고정 정보)만 있다. 위의 외부 소스와 데이터는 들어 있지 않다. |
| 설치용 ZIP | 원본 배포본(지도·모델 데이터 포함)과 이 프로젝트의 수정분을 합친 것이다. 라이선스가 표시되지 않은 데이터를 담고 있다. |
| GitHub 릴리스 | 파일을 올리면 그 파일이 공개된다. 저장소와 별개다. |

- **저장소는 공개해도 된다.** 외부 파일이 없고, 원본은 GPL-3.0이라 수정분(`overlay/`, `patches/`)은 같은 조건으로 공개한다.
- **ZIP은 개인용이다.** 릴리스에 올리지 않는다. 다른 사람은 저장소를 받아 [직접 빌드](build.md)한다.
- 라이선스가 표시되지 않은 파일을 저장소·릴리스에 올리지 않는다.

## 실행 중 (BetterGI가 직접 받음)

| 가져오는 것 | 출처 | 버전 |
|---|---|---|
| 스크립트(프로그램에서 구독) | [babalae/bettergi-scripts-list](https://github.com/babalae/bettergi-scripts-list), [CNB 미러](https://cnb.cool/bettergi/bettergi-scripts-list) | 프로그램은 받는 시점의 최신본을 쓴다. 우리가 채택한 버전은 [scripts-upstream.json](../scripts-upstream.json)에 기록한다([스크립트 관리](scripts.md)) |
| 플러그인(OCR 등) 목록 | [babalae/bettergi-plugins](https://github.com/babalae/bettergi-plugins)의 `store` 브랜치, CNB 미러 | 고정 여부 확인 안 함 |
| 리딤코드, 공지, 업데이트 확인 | `cnb.cool`, GitHub, `hui-config.oss-cn-hangzhou.aliyuncs.com`, `mirrorchyan.com` | 해당 없음 |
| 한국어판의 새 버전 확인 | `api.github.com`의 이 저장소 비교 API(로그인 없음) | 기본 일주일에 한 번(화면에서 바꾼다). 결과와 주기는 `User/korean-update.json`에 둔다. 빌드한 커밋을 `korean-version.json`에 적어 `main`과 비교한다 |
| 캐릭터 생일([홈의 표시](guide.md#생일-편지를-한국어로-받기)) | [gi.yatta.moe](https://gi.yatta.moe) `/api/v2/kr/avatar`. 팬이 운영하는 비공식 사이트 | 일주일에 한 번 받아 `User/korean-birthdays.json`에 둔다. 캐시된 옛 목록을 피하려고 주소에 날짜를 붙인다 |
| 지도 지점, 계정 기록 | 미호요 API | 해당 없음 |

## 확인한 스크립트 받기

`스크립트_받기.cmd`(`scripts/ko-fetch-scripts.ps1`)가 [babalae/bettergi-scripts-list](https://github.com/babalae/bettergi-scripts-list)의 압축(`codeload.github.com`)을 받아 [scripts-upstream.json](../scripts-upstream.json)에 기록한 JS 스크립트와 특산물 경로(`repo/pathing/地方特产`, 라이선스 표시 없음)를 푼다. 경로 커밋은 JS 스크립트와 별도로 고정하며, 경로 파일은 설치용 ZIP에 넣지 않는다. 내려받을 때 Git이 필요 없다. JS 스크립트는 커밋과 manifest 버전을 확인한다.

## 개발 도구

| 가져오는 것 | 출처 | 쓰는 곳 |
|---|---|---|
| 몬스터 이름 | [gi.yatta.moe](https://gi.yatta.moe) `/api/v2/{chs,kr}/monster` | `scripts/ko-monsters.py` |
| 게임 용어 대응표(`.cache/textmap`에 받음. 받은 날짜·커밋은 `info.json`에 기록하고 30일이 지나면 새로 받기를 권함) | [DimbreathBot/AnimeGameData](https://github.com/DimbreathBot/AnimeGameData), [gi.yatta.moe](https://gi.yatta.moe) | `scripts/ko-glossary.py`, [용어 사전 스킬](../.agents/skills/ko-update-glossary/SKILL.md) |
| 이미지 변환 라이브러리 `Pillow`(실행할 때 `uv`가 받음, 버전 고정 안 함) | [pypi.org](https://pypi.org/project/pillow/) | `branding/make-logo.py` ([앱 아이콘](build.md#앱-아이콘)) |

| 필요한 때 | 미리 있어야 하는 것 |
|---|---|
| 컴파일 확인 | Windows, PowerShell, Git, .NET 10 SDK, 인터넷 |
| 설치용 ZIP 만들기([처음 설치](guide.md#준비-처음-한-번)) | 위와 같음 |
| 번역·용어 사전·스크립트 관리 등 개발 | 위의 것과 `uv`, 특산물 채집 검사에는 Node.js, 원본 업데이트에는 로그인한 `gh` |
| 만든 ZIP을 쓰기만 할 때 | Windows. .NET은 ZIP에 들어 있다. 일부 화면이 Microsoft Edge WebView2 런타임을 쓰며 Windows 11에는 기본으로 있다 |

## 못 찾거나 받기에 실패하면

| 증상 | 확인 |
|---|---|
| 원본 받기 실패, 커밋이 다름 | `upstream.json`의 태그·커밋과 원본 저장소의 태그를 대조한다. 태그가 바뀌었으면 원인을 확인하기 전에 커밋 값을 고치지 않는다 |
| 패키지 복원 실패 | nuget.org에 해당 버전이 있는지 본다. 이미 받은 것은 `packages/`에 있다 |
| 공식 배포본 받기 실패 | 원본 릴리스에 그 파일이 있는지 본다. 이미 받은 것은 `dist/`에 있다 |
