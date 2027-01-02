# 스크립트 관리

BetterGI에서 쓰는 JS 스크립트를 추가·업데이트·번역할 때의 기준이다. 버전과 상태 같은 곧 낡는 값은 이 문서에 적지 않고, 아래 점검 명령이 보여 준다.

## 스크립트 종류

| 종류 | 설명 | 원본(기준)이 있는 곳 |
|---|---|---|
| 받은 것 | 폐지런, 필드 토벌처럼 스크립트 저장소([babalae/bettergi-scripts-list](https://github.com/babalae/bettergi-scripts-list))에서 구독해 받는다. 번역은 번역표로 한다. 파일은 [scripts-upstream.json](../scripts-upstream.json)의 `edits`(중국어 파티 이름 기본값 비우기, 낚시의 공월의 축복 시각을 한국의 5시로 맞추기)만 바꾼다. | 저장소(`Repos/`) |
| 자체 제작 | 게임 언어 전환, 파티 전환, 특산물 채집, 디스코드 알림 보내기, 시각까지 대기, 게임 끄기, 컴퓨터 절전, 농축 레진 합성, 수련 포인트 단계 보상 받기, 캐서린: 일일 의뢰 및 탐사 파견, 기행 보상, 속세의 주전자 보상, 우편 받기 | `overlay/BetterGenshinImpact/User/JsScript/<폴더>` |

무엇이 있고 어떻게 쓰는지는 [로드맵](roadmap.md#그룹에-넣는-작업)과 [사용 가이드](guide.md#스크립트별-안내)에 있다.

## 기록은 한 곳에만 둔다

| 알고 싶은 것 | 기록하는 곳 | 비고 |
|---|---|---|
| 채택한 버전, 기준 커밋 | [scripts-upstream.json](../scripts-upstream.json) | `스크립트_받기.cmd`가 읽는다. 직접 고치지 않고 `pin`으로 쓴다 |
| 특산물 경로 커밋 | `scripts-upstream.json`의 `specialtyPathingCommit` | 경로 구조와 지원 버전을 확인한 뒤 바꾼다. `pin`은 받은 JS 스크립트 목록과 그 커밋을 갱신한다 |
| 구독 목록 | 프로그램(`User/Subscriptions`) | 프로그램에서만 바꾼다 |
| 설치된 버전, 저장소 최신 버전, 번역이 남은 개수 | 읽을 때마다 계산한다 | 기록하지 않는다 |
| 설정 설명·선택지·이름의 번역 | `User/I18n/ko.extra.json` | [번역](translation.md) |
| 게임에서 확인한 정도 | [검증 기록](verification.md) | |
| 누구에게나 적용하는 기본값 변경 | `scripts-upstream.json`의 `edits` | `ko-fetch-scripts.ps1`(`스크립트_받기.cmd`)이 적용하고 점검도 반영해 비교한다. 직접 고친다 |
| 받은 스크립트에 가한 개인 수정 | `script-mods/` | Git에 넣지 않는다. 스크립트를 업데이트한 뒤 `uv run --no-project scripts/ko-script-mods.py apply`로 다시 적용한다 |

## 점검

```powershell
uv run --no-project scripts/ko-scripts.py status
```

받은 것과 자체 제작을 한 표로 보여 주고, 문제가 있으면 종료 코드 1이다. 보여 주는 문제는 다음과 같다.

- 받은 것: 채택 목록에 없음, 설치 안 됨, 채택한 버전과 다름, 저장소와 버전·내용이 다름, 구독 안 함, 번역이 남음
- 자체 제작: 프로그램에 없음, `overlay`와 다름(프로그램에 반영 안 됨), 번역이 남음

`스크립트_받기.cmd`로만 설치해 저장소 기록이 없는 폴더에서는 받은 것을 채택한 버전과만 비교한다. 내용과 구독은 보지 않고, `pin`은 기록하지 않는다.

## 절차

### 받은 스크립트를 추가·업데이트할 때

1. 프로그램에서 `저장소 업데이트`를 누르고 구독한다(링크는 [사용 가이드](guide.md#스크립트-받기)).
2. 점검한다. 새 스크립트는 "채택 목록에 없음", 업데이트한 스크립트는 "채택한 버전과 다름"으로 나온다.
3. `ko-fetch-scripts.ps1 -AppDir dist/BetterGI`로 `edits`를 다시 적용한다. 새 스크립트나 새 버전에 중국어 파티 이름 기본값이 있으면 `edits`에 더한다.
4. "스크립트 번역해줘"로 [번역](translation.md#스크립트를-받거나-업데이트한-뒤)한다.
5. BetterGI를 다시 시작해 설정 창을 확인하고, 게임에서 돌려 본 결과를 [검증 기록](verification.md)에 남긴다.
6. 쓰기로 정했으면 채택으로 기록한다. 점검에서 이상이 없을 때만 기록되며, 안 쓰는 스크립트는 목록에서 빠진다.

   ```powershell
   uv run --no-project scripts/ko-scripts.py pin
   ```

7. `README.md`와 설정이 바뀌었는지 보고 [스크립트별 안내](guide.md#스크립트별-안내)를 고친다. 새 스크립트는 같은 다섯 항목을 모두 채우고(해당 없으면 `없음`), 로드맵과 검증 기록에도 한 줄씩 더한다.
8. 설정 이름이나 선택지가 바뀌었으면 기본 그룹(`scripts/starter-groups/`)의 값도 고친다. 기본 그룹에는 제작자 기본값을 쓰고, 다르게 두는 값은 [스크립트별 안내](guide.md#스크립트별-안내)에 까닭이 있는 것만 둔다.

### 자체 제작 스크립트를 고칠 때

1. `overlay/…/User/JsScript/<폴더>`를 고친다. 프로그램의 사본(`dist/BetterGI/User/JsScript`)은 직접 고치지 않는다.
2. 점검에서 "overlay와 다름"이 나오면 [빌드](build.md)로 사용 폴더에 반영한다.
3. 설정 설명을 바꿨으면 번역이 남지 않았는지 점검에서 본다. 번역은 같은 방식으로 한다.

### 특산물 자료와 경로 갱신

`overlay/BetterGenshinImpact/User/JsScript/SpecialtyGather/materials.json`이 특산물의 기준이다. 재료별로 필요하거나 빼야 하는 캐릭터는 `note`에 쓴다. 설정 창의 지역 제목 아래(`sync`가 만든다)와 실행 로그에 보인다.

1. `uv run --no-project scripts/ko-specialty.py check`로 지역별 설정 선택지, 로컬 경로 저장소의 `HEAD`와 고정 커밋을 대조한다. 새 재료의 이름은 [용어 사전 갱신](../.agents/skills/ko-update-glossary/SKILL.md)으로 확인한다. `materials.json`을 고친 뒤 `uv run --no-project scripts/ko-specialty.py sync`로 `settings.json`을 갱신한다.
2. 경로 커밋을 올릴 때는 `dist/BetterGI/Repos/bettergi-scripts-list`의 Git 기록에서 후보 커밋을 골라 `repo/pathing/地方特产/<지역>/<재료>`의 묶음과 요구 BetterGI 버전을 확인한다. 지하 등 주 묶음과 함께 돌 보충 묶음은 재료의 `extraBundles`에 폴더 이름을 적는다. 묶음은 하위 폴더의 경로 JSON까지 읽는다.
3. `scripts-upstream.json`의 `specialtyPathingCommit`에 후보의 전체 커밋 해시를 적고 `check`를 다시 실행한다. 고정 커밋에 재료 폴더와 보충 묶음이 있는지 확인한다.

`스크립트_받기.cmd`는 `User/AutoPathing/地方特产`에 빠진 파일을 채운다. 내려받을 때 받은 내용과 다른 기존 경로 파일은 보존하고 그 개수를 알린다. 기존 파일도 교체하려면 `ko-fetch-scripts.ps1 -Overwrite`를 실행한다. 겹치는 파일은 `User/ScriptBackup`에 보관하며, 사용자가 더한 파일은 유지한다. 경로의 이름이 바뀌면 새 경로의 재생성 기록은 비어 있다.

## 한계

- 점검은 `dist`에 압축 푼 프로그램 하나와, 그 안의 저장소 기록(`Repos/`)을 기준으로 한다. 저장소의 최신 상태를 인터넷으로 확인하지는 않는다. 프로그램에서 `저장소 업데이트`를 눌러야 최신이 된다.
- 내용 비교는 `manifest.json`의 버전과 `main.js`만 본다.
- 번역이 화면에 어떻게 보이는지는 점검하지 않는다.
