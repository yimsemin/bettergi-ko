# 원본 업데이트

원본의 **정식 릴리스**만 쓴다. 쓰는 버전은 [upstream.json](../upstream.json)에 고정한다. 원본 소스는 `.cache/upstream/<태그>/`에 받고 `.git`을 지우므로 원격이 남지 않는다.

## 올리기

```powershell
powershell -File scripts/update-upstream.ps1 -CheckOnly
```

```powershell
powershell -File scripts/update-upstream.ps1
```

`upstream.json`을 새 태그로 바꾸고 빌드와 번역 검사를 한다. patch가 안 맞거나 빌드가 실패하면 `upstream.json`을 되돌린다.

## 마무리

1. patch가 안 맞으면 `.cache/upstream/<새 태그>/`의 파일을 보고 `patches/`를 고친다.
2. 번역 검사에 `누락`이 있으면 `overlay/BetterGenshinImpact/User/I18n/ko.json`에 번역을 추가하고, `원본에서 사라진 키`는 지운다. 화면에 직접 적힌 새 문구는 검사되지 않으므로 보이는 대로 `ko.extra.json`에 추가한다. 새 원신 버전을 지원하는 릴리스면 [용어 사전도 갱신](../.agents/skills/ko-update-glossary/SKILL.md)한다.
3. [ZIP](build.md#zip-만들기)을 만들어 게임에서 [확인 항목](guide.md#처음-실행에서-확인할-것)을 확인하고, [검증 기록](verification.md)을 고친다.

## 원본과의 차이

| 위치 | 내용 |
|---|---|
| `patches/korean-ui.patch` · `Service/I18n/I18nService.cs` | 한국어 UI 선택 항목 등록 |
| `patches/korean-ui.patch` · `App.xaml.cs` | 화면 문구 번역 시작 한 줄 |
| `overlay/BetterGenshinImpact/Service/I18n/` | 화면에 직접 적힌 문구를 번역하는 코드 |
| `overlay/BetterGenshinImpact/User/I18n/` | 번역표 |

업데이트 알림 끄기처럼 설정값으로 되는 것은 코드가 아니라 [배포 파일](build.md#배포-파일의-구성)에서 처리한다.
