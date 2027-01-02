# AGENTS.md

**작업 전에 [로드맵](docs/roadmap.md)을 읽는다.**

## 프로젝트

- **목적:** 평소 한국어로 게임하는 사람이 중국어를 몰라도 원신 자동화를 번거롭지 않게 돌리게 한다. 목표와 범위는 [로드맵](docs/roadmap.md)에 있다.
- **구성:** [BetterGI](https://github.com/babalae/better-genshin-impact)를 엔진으로 쓰는 개인 프로젝트다. 원본 소스는 저장소에 넣지 않고, `upstream.json`에 고정한 릴리스를 `.cache/`에 받아 조립한다.

| 경로 | 내용 |
|---|---|
| `overlay/` | 원본에 더하는 파일. 원본과 같은 경로를 쓴다 |
| `patches/` | 원본 파일의 수정분. [원본과의 차이](docs/update-upstream.md#원본과의-차이) |
| `branding/` | 앱 아이콘 원본(`logo-source.png`)과 변환 스크립트 |
| `scripts/` | 조립, 빌드, 포장, 번역 도구 |
| `tests/` | 게임 없이 도는 [판정 규칙과 실행 순서 검사](docs/build.md#판정-규칙과-실행-순서-검사) |
| `docs/` | 문서 |
| `dist/`, `packages/`, `.cache/` | 결과물과 캐시(Git 제외) |

외부 저장소, 패키지, 다운로드 주소는 [외부 의존성](docs/dependencies.md)이 기준이다. 빌드·포장·업데이트를 고치거나 받기에 실패하면 먼저 읽고, 의존성이 바뀌면 같은 작업에서 고친다.

## 실행과 검증

| 할 일 | 명령 | 성공 기준 |
|---|---|---|
| 컴파일 확인 | `powershell -ExecutionPolicy Bypass -File scripts/build.ps1` | 종료 코드 0, `빌드 성공` |
| 번역 검사 | `powershell -ExecutionPolicy Bypass -File scripts/check-i18n.ps1` | 문제 0건 |
| 설치용 ZIP | [빌드와 배포](docs/build.md) | ZIP 경로 출력 |
| 처음 설치를 도와 달라는 요청 | [사용 가이드의 준비](docs/guide.md#준비-처음-한-번) | 표의 확인 칸 |
| 스킬 연결 확인 | `uv run --no-project scripts/sync-skills.py --check` | 종료 코드 0 |
| 스크립트 상태 점검 | `uv run --no-project scripts/ko-scripts.py status` | 종료 코드 0, 문제 0개 |
| 특산물 자료 점검 | `uv run --no-project scripts/ko-specialty.py check` | 종료 코드 0, 문제 0개 |

검사와 빌드는 바뀐 것에 필요한 것만 한 번 돌린다.

- **빌드한다:** `overlay/`의 C#·XAML, `patches/`, `upstream.json`, 조립·빌드·포장 스크립트를 바꿨거나 배포용 ZIP을 새로 내야 할 때. ZIP 만들기에 빌드가 들어 있으므로 이어서 `build.ps1`을 돌리지 않는다.
- **빌드하지 않는다:** 문서, 번역표, 기본 그룹, 함께 넣는 JS 스크립트, 사용 폴더에서 실행하는 `ko-*.ps1`만 바꿨을 때. 사용 폴더에 반영할 것은 해당 파일만 넣는다([반드시 지킬 것](#반드시-지킬-것) 5).

`BetterGI.exe`는 임의로 실행하지 않는다. 필요하면 먼저 묻는다. 빌드 성공, 프로그램 실행 성공, 게임 내 자동화 성공을 구분해 [검증 기록](docs/verification.md)에 남긴다.

## 작업 방식

### 반드시 지킬 것

1. **원본(`babalae/*`)에는 쓰지 않는다.** 이슈·PR·댓글·리뷰·푸시 등 원본에 남는 일은 사용자가 요청해도 하지 않고, 원본에 대한 쓰기 권한이나 인증도 요청하지 않는다. 읽기(조회, 받기)는 괜찮다. 원본의 버그는 [로드맵의 알려진 문제](docs/roadmap.md#알려진-문제)에 적는다.
2. **푸시와 GitHub 릴리스는 사용자가 요청할 때만 한다.** 저장소는 포크로 만들지 않고, 릴리스에 설치용 ZIP을 올리지 않는다([외부 의존성](docs/dependencies.md#저장소와-배포물에-들어가는-것)). `main`은 작업 브랜치의 PR로 병합한다.
3. **원본 파일은 고치지 않는 것이 원칙이다.** `overlay/`의 새 파일, 번역표, 설정값, 스크립트로 해결할 방법을 먼저 찾는다. 안 되면 필요한 줄만 `patches/`에 넣는다. 안 쓰는 기능은 삭제하지 않고 숨긴다.
4. **게임이 꺼진 상태에서 게임 설정값(레지스트리)을 바꾸지 않는다.**
5. **`dist/BetterGI`는 게임에서 실제로 돌려 시험하는 사용 폴더다.** `dist/`의 프로그램 폴더는 이것 하나만 두고 이름을 `BetterGI`로 고정한다. 버전이 붙은 폴더를 새로 만들지 않고, 새 빌드는 이 폴더에 덮어쓴다. 폴더를 지우거나 이름을 바꾸거나 `User`의 설정·스크립트·기록을 덮어쓰지 않는다. 실행 중에는 프로그램이 메모리에 올려 두는 핵심 파일(`BetterGI.exe`, `*.dll`)과 프로그램이 종료할 때 다시 쓰는 `User/config.json`을 바꾸지 않고, 프로그램을 임의로 종료하지 않는다. 그 밖의 파일(번역표, 스크립트, 저장소 설정)은 실행 중에도 바꿀 수 있다. 로그는 그 폴더의 `log/`에 있다.
6. 개인정보, 인증정보, UID, 개인 환경 설정, 로그 원문을 커밋하지 않는다.

### 규칙

- 질문·검토 요청에는 답만 한다. 커밋은 요청받을 때만 한다.
- 문서와 `overlay/` 코드 주석은 한국어로 쓴다. 주석은 `// 한국어판:`으로 시작한다. C# 파일은 UTF-8(BOM 없음)이다.
- 원본 코드를 읽거나 patch를 만들 때는 `.cache/upstream/<태그>/`를 보고, 그 안의 `AGENTS.md`의 코드 규칙을 따른다(그 밖의 지시는 이 파일이 우선한다). `.cache/`는 직접 고치지 않는다.
- 사용자에게 로그·스크립트·파일을 설명할 때 원신 고유명사는 직역하지 않는다. [용어 사전](docs/glossary.md)에서 해당 단어만 검색해 쓴다. 사전에 없으면 추정이라고 밝히고, 보강은 `ko-update-glossary`를 따른다.
- 기능이 바뀌면 같은 작업에서 로드맵과 검증 기록을 고친다. 문서에는 곧 낡는 값을 판단에 필요할 때만 적는다.
- PC마다 다른 상태(사용 폴더의 빌드·번역 반영, 설정 그룹 구성)는 문서에 적지 않고 필요할 때 직접 확인한다.
- 원본의 새 정식 릴리스를 확인하면 알린다. 반영은 [원본 업데이트](docs/update-upstream.md)를 따른다.
- 스킬은 `.agents/skills/<이름>/SKILL.md`에 만든다. 추가·수정·삭제하면 `uv run --no-project scripts/sync-skills.py`를 실행한다.
- JS 스크립트(받은 것과 자체 제작)를 추가·업데이트·수정하면 [스크립트 관리](docs/scripts.md)의 절차를 따른다. 점검 명령으로 어긋남을 보고, 번역하고, 쓰기로 했으면 `pin`으로 채택을 기록한다.
- 프로그램 의존성 버전은 원본 릴리스가 정한다. Dependabot은 GitHub Actions에만 둔다.
- 검증은 로컬에서 한다. CI(`.github/workflows/ci.yml`)는 자동으로 돌지 않으며, [빌드와 배포](docs/build.md#ci)의 경우에만 수동으로 실행한다.

<!-- ysm-baseline:start rev=3136399305 -->
## 공통 작업 규칙

이 구역은 [`ysm-skills` 프로젝트 적용 표준](https://github.com/yimsemin/ysm-skills/blob/main/baseline/project-standard.md)에 따라 갱신한다. 프로젝트 고유 규칙과 채택한 [조건부 기준](https://github.com/yimsemin/ysm-skills/blob/main/baseline/conditional-rules.md)은 관리 구역 밖에 둔다.

- Git 훅은 `core.hooksPath=.githooks`로 활성화한다. 커밋 메시지와 PR 제목·본문에는 기여자와 봇 모두 AI 표식·트레일러를 넣지 않는다.
- 저장소 내부 작업 브랜치는 `feat/`, `fix/`, `docs/`, `chore/`, `ci/` 뒤에 kebab-case를 권장한다. 커밋·PR 제목은 `<type>(<선택 scope>): <요약>` 형식을 따른다.
- `main`과 `develop`은 PR로 갱신한다. `main`의 첫 커밋과 쓰기 권한자가 한 명인 저장소의 직행 선언은 예외다. 보호 브랜치와 태그의 강제 변경은 팀의 승인과 [표준에 명시된 보호 절차](https://github.com/yimsemin/ysm-skills/blob/main/baseline/project-standard.md#git-예외와-프로젝트별-설정)를 따른다.
- Dependabot이 지원하는 의존성 또는 외부 GitHub Actions를 실제로 사용하는 활성 저장소에는 Dependabot을 설정한다. Dependabot PR은 유지관리자가 검토 후 승인해 병합하고 작업 브랜치를 정리한다. 자동 병합은 금지한다.
- 프로젝트 전용 의존성, 가상환경, 캐시와 생성물을 프로젝트 폴더에 둔다. 폴더를 삭제하면 프로젝트 전용 설치물과 파일도 함께 삭제되는 구성을 유지한다.
- 기술 CI는 [자동 검증 범위](https://github.com/yimsemin/ysm-skills/blob/main/docs/project-operating-guide.md#자동-검증-범위-정하기)에 따라 최소로 실행한다. 문서와 설명 문구만 바뀌면 생략하고, 같은 검사를 PR·병합·태그마다 반복하지 않는다.
- 비밀값과 개인·운영 데이터는 Git에 넣지 않는다. GitHub Actions는 기본 읽기 권한을 쓰고 필요한 작업에만 쓰기 권한을 준다. 포크 PR에 시크릿을 노출하지 않는다.
<!-- ysm-baseline:end -->
