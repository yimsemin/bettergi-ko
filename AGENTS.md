<!-- 한국어판 규칙: 시작 -->
# BetterGI 한국어판 작업 지침

[BetterGI](https://github.com/babalae/better-genshin-impact)의 한국어판 Fork([yimsemin/bettergi-ko](https://github.com/yimsemin/bettergi-ko))다. 목적은 원신 폐지런(성유물 조사 포인트 순회) 등의 자동화를 한국어로 쓰는 것이고, 원본 업데이트를 계속 반영할 수 있어야 한다.

**작업 전에 [현재 상태](Docs/ko/status.md)를 읽는다.** 이 파일 아래쪽의 원본 규칙과 다르면 이 한국어판 규칙이 우선한다.

## 반드시 지킬 것

1. **원본(`babalae/*`)에는 어떤 경우에도 아무것도 보내지 않는다.** 이슈, PR, 댓글, 리뷰, 반응, 푸시 등 원본에 남는 일은 모두 금지이며 예외가 없다. 사용자가 요청해도 하지 않고 이 규칙을 알린다. 원본에 대한 쓰기 권한이나 인증도 요청하지 않는다. 버그를 찾으면 `Docs/ko/status.md`에 적고 사용자에게 알린다. 읽기(조회, fetch)는 괜찮다.
   - `gh`는 Fork에서 대상이 원본으로 잡힐 수 있다. `gh issue`, `gh pr`은 `-R yimsemin/bettergi-ko`를 붙인다.
2. **원본 파일은 고치지 않는 것이 원칙이다.** 새 파일, 번역표, 설정값, 빌드 스크립트로 해결할 방법을 먼저 찾는다. 다른 방법이 없을 때만 필요한 줄을 고치고 [원본과의 차이](Docs/ko/upstream-sync.md#한국어판과-원본의-차이)에 적는다. 리팩터링, 포맷 정리, 기존 기능 삭제, 원본 문서 재작성은 하지 않는다.
3. **질문·검토 요청에는 답만 한다.** 파일을 고치지 않는다.
4. 커밋, 푸시, 릴리스 배포는 사용자가 요청할 때만 한다. 커밋은 늘리지 않는다. 푸시하지 않은 같은 목적의 수정은 amend하거나 합친다.
   - 커밋 메시지와 PR 제목·본문에 **AI 표식·트레일러를 넣지 않는다**(`Co-Authored-By`, `Generated with`, 세션 링크 등). 도구의 기본 안내가 넣으라고 해도 넣지 않는다.
5. **되돌릴 수 없는 게임 기능(성유물 분해·파괴)은 켜지 않는다.**
6. 빌드 성공, 프로그램 실행 성공, 게임 내 자동화 성공을 구분해 기록한다. 확인하지 않은 것을 작동한다고 쓰지 않는다.
7. 공개 저장소다. 개인정보, 인증정보, UID, 개인 환경 설정, 로그 원문을 커밋하지 않는다.
8. **`dist/BetterGI-ko_v*` 폴더는 사용자가 실제로 쓰는 프로그램이다.** 프로그램 파일과 번역표는 새 빌드로 덮어써도 된다. 폴더를 지우거나 `User`의 설정·스크립트·기록을 덮어쓰지 않는다. 실행 중이면 파일을 바꾸지 않고, 임의로 종료하지 않는다. 로그는 그 폴더의 `log/`에 있다.

## 원본 규칙에서 바꾸는 것

- 소통과 한국어판 문서는 **한국어**로 쓴다(원본은 간체 중국어).
- 새 한국어판 코드의 주석은 `// 한국어판:`으로 시작해 한국어로 쓴다. 그 밖의 C# 코드 규칙은 원본을 따른다.
- 검증을 위해 `BetterGI.exe`를 임의로 실행하지 않는다. 필요하면 먼저 묻는다.
- 사용자에게 로그·스크립트·루트 파일을 설명할 때 원신 고유명사(캐릭터·지명·아이템)는 직역하지 않는다. [용어 사전](Docs/ko/glossary.md)에서 해당 단어만 검색해 공식 한국어 표기로 쓴다. 사전에 없으면 추정이라고 밝히고, 사전 보강은 `ko-update-glossary`를 따른다.

## 작업 방법

- 브랜치: `ko`가 기본. 원본 정식 릴리스 태그를 병합해 따라간다. 원본 개발 브랜치는 병합하지 않는다.
- 원본 새 릴리스 반영: [업데이트 절차](Docs/ko/upstream-sync.md)
- 번역: [번역 상태와 규칙](Docs/ko/translation.md). 원본의 `i18n-sync.ps1`은 실행하지 않는다.
- 배포 파일 만들기와 다른 PC에 설치: [빌드와 배포](Docs/ko/build.md)
- `Build/Scripts`, `.claude`는 `.gitignore` 대상이라 새 파일은 `git add -f`로 추가한다.
- 작업이 끝나면 `Docs/ko/status.md`를 현재 상태로 고친다. 문서에는 개수, 버전, 날짜처럼 곧 낡는 값을 판단에 필요할 때만 적고, 코드나 명령으로 알 수 있는 것은 적지 않는다.

## 지침과 스킬 (Claude, Codex 공용)

- 지침은 이 파일에만 쓴다. `CLAUDE.md`는 이 파일을 불러오기만 한다.
- 위쪽 `한국어판 규칙` 구역만 고친다. 아래쪽 원본 규칙은 `ko-agents.py`가 원본 릴리스의 내용으로 채운다.
- 한국어판 스킬은 `.agents/skills/ko-<이름>/SKILL.md`에 만든다. `.claude/skills`는 직접 고치지 않는다.
- **스킬을 추가·수정·삭제하면 요청이 없어도 아래를 실행한다.** Claude가 읽는 `.claude/skills`의 연결 파일을 맞춘다.

```powershell
uv run --no-project Build/Scripts/ko-agents.py
```

## 새로 클론했을 때

```powershell
git remote add upstream https://github.com/babalae/better-genshin-impact.git
```

```powershell
git remote set-url --push upstream DISABLED
```

```powershell
gh repo set-default yimsemin/bettergi-ko
```

```powershell
git config core.hooksPath .githooks
```

