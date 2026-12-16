# 외부 의존성

어디서 무엇을 가져오는지의 기준 문서다. 버전 번호는 여기에 복사하지 않고 정해지는 파일을 가리킨다. 원본 파일 경로는 `.cache/upstream/<태그>/` 아래이며, 없으면 `scripts/build.ps1`을 한 번 실행하면 생긴다.

```text
[빌드]   원본 소스 + nuget.org 패키지 + 원본 공식 배포본 + overlay·patches → 한국어판 ZIP
[실행]   BetterGI → 스크립트, 플러그인, 공지·코드, 게임사 API
[개발]   용어 대응표 → 용어 사전
```

이 저장소의 원본(엔진)은 `babalae/better-genshin-impact`다. **원본과 아래의 외부 저장소에는 아무것도 보내지 않는다.** 이 저장소의 새 원격을 만들어도 GitHub 포크로 만들지 않는다.

## 빌드할 때

| 가져오는 것 | 출처 | 버전이 정해지는 곳 |
|---|---|---|
| 프로그램 소스 | [babalae/better-genshin-impact](https://github.com/babalae/better-genshin-impact) (GPL-3.0) | [upstream.json](../upstream.json)의 태그와 커밋. `scripts/upstream.ps1`이 커밋을 대조한다 |
| 지도, 인식 모델, 설정 데이터, VC 런타임 | nuget.org의 `BetterGI.Assets.Map`·`Model`·`Other`, `BetterGI.VCRuntime` (원천 [babalae/bettergi-libraries](https://github.com/babalae/bettergi-libraries)) | 원본 `BetterGenshinImpact/BetterGenshinImpact.csproj` |
| ncnn 연결 DLL | nuget.org의 `Guamian.BetterGI.NcnnShim` (원천 저장소 주소 미확인) | 같음 |
| 그 밖의 라이브러리 | nuget.org | 원본의 `.csproj` 파일들 |
| 7z 해제 라이브러리 | nuget.org의 `SharpCompress` | `scripts/extract-7z.cs` |
| 스크립트 저장소 화면, `BetterGI.update.exe` | 원본 릴리스의 `BetterGI_v<버전>.7z` | 태그 이름만. **파일 내용은 검증하지 않는다** |

- 공식 배포본은 `scripts/make-package.ps1`이 `gh release download`로 받아 `dist/`에 남긴다. 컴파일 확인(`scripts/build.ps1`)에는 필요 없다.
- 배포본 안의 화면은 [zaodonganqi/bettergi-script-web](https://github.com/zaodonganqi/bettergi-script-web) (GPL-3.0), 업데이트 프로그램은 [YuehaiTeam/kachina-installer](https://github.com/YuehaiTeam/kachina-installer)로 만들어진 것이다. 원본의 조립 절차는 원본 `.github/workflows/publish.yml`에 있다.
- 지도 편집기([huiyadanli/bettergi-map](https://github.com/huiyadanli/bettergi-map))는 라이선스 표시가 없어 ZIP에서 뺀다.
- NuGet 패키지는 `packages/`에 받는다. 원본이 잠금 파일을 두지 않아 간접 의존성의 버전은 고정되지 않는다.

## 실행 중 (BetterGI가 직접 받음)

| 가져오는 것 | 출처 | 버전 |
|---|---|---|
| 스크립트 | [babalae/bettergi-scripts-list](https://github.com/babalae/bettergi-scripts-list), [CNB 미러](https://cnb.cool/bettergi/bettergi-scripts-list) | **고정 안 됨.** 받는 시점의 최신본 |
| 플러그인(OCR 등) 목록 | [babalae/bettergi-plugins](https://github.com/babalae/bettergi-plugins)의 `store` 브랜치, CNB 미러 | 고정 여부 확인 안 함 |
| 리딤코드, 공지, 업데이트 확인 | `cnb.cool`, GitHub, `hui-config.oss-cn-hangzhou.aliyuncs.com`, `mirrorchyan.com` | 해당 없음 |
| 지도 지점, 계정 기록 | 미호요 API | 해당 없음 |

주소는 원본 코드를 검색해 확인했고, 실제 통신은 관찰하지 않았다.

## 개발 도구

| 가져오는 것 | 출처 | 쓰는 곳 |
|---|---|---|
| 게임 용어 대응표 | [DimbreathBot/AnimeGameData](https://github.com/DimbreathBot/AnimeGameData), [gi.yatta.moe](https://gi.yatta.moe) | `scripts/ko-glossary.py`, [용어 사전 스킬](../.agents/skills/ko-update-glossary/SKILL.md) |

개발 PC에 필요한 것: Windows, PowerShell, Git, .NET 10 SDK, 로그인한 `gh`, `uv`, 인터넷.

원본 단위 테스트의 자산([huiyadanli/BetterGI.UnitTest.Assets](https://github.com/huiyadanli/BetterGI.UnitTest.Assets))은 지금 받지 않는다.

## 못 찾거나 받기에 실패하면

| 증상 | 확인 |
|---|---|
| 원본 받기 실패, 커밋이 다름 | `upstream.json`의 태그·커밋과 원본 저장소의 태그를 대조한다. 태그가 바뀌었으면 원인을 확인하기 전에 커밋 값을 고치지 않는다 |
| 패키지 복원 실패 | nuget.org에 해당 버전이 있는지 본다. 이미 받은 것은 `packages/`에 있다 |
| 공식 배포본 받기 실패 | `gh auth status`를 본다. 이미 받은 것은 `dist/`에 있다 |

원본이 사라지면 `.cache/`, `packages/`, `dist/`에 남은 사본이 마지막 자료다. 셋 다 Git에 없으므로 지우기 전에 확인한다.
