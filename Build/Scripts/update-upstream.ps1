# 원본의 최신 정식 릴리스를 sync/<태그> 브랜치에 병합하고 검사한다.
# 푸시하지 않으며 ko 브랜치를 바꾸지 않는다. 절차: Docs/ko/upstream-sync.md
param(
    [switch]$CheckOnly,  # 새 릴리스가 있는지만 확인
    [switch]$RunTests,   # 단위 테스트까지 실행(관리자 권한 창이 뜰 수 있음)
    [string]$Tag         # 생략하면 최신 정식 릴리스
)
$ErrorActionPreference = 'Stop'
Set-Location (Resolve-Path "$PSScriptRoot\..\..")

function Invoke-Checked([string]$what, [scriptblock]$command) {
    & $command
    if ($LASTEXITCODE -ne 0) { throw "$what 실패 (종료 코드 $LASTEXITCODE)" }
}

Invoke-Checked '원본 가져오기' { git fetch upstream --tags --quiet }
if (-not $Tag) {
    $Tag = gh release view -R babalae/better-genshin-impact --json tagName --jq .tagName
    if ($LASTEXITCODE -ne 0 -or -not $Tag) { throw '최신 릴리스를 확인하지 못했습니다.' }
}

git merge-base --is-ancestor $Tag HEAD
if ($LASTEXITCODE -eq 0) { "이미 반영된 릴리스입니다: $Tag"; exit 0 }
if ($LASTEXITCODE -ne 1) { throw "태그를 찾지 못했습니다: $Tag" }
"새 릴리스: $Tag"
if ($CheckOnly) { exit 0 }

if (git status --porcelain --untracked-files=no) { throw '커밋하지 않은 변경이 있습니다. 먼저 정리하세요.' }
$current = git branch --show-current
if ($current -ne 'ko') { throw "ko 브랜치에서 실행하세요. (현재: $current)" }

Invoke-Checked '브랜치 만들기' { git switch -c "sync/$Tag" }
git merge --no-ff --no-edit $Tag
$merged = $LASTEXITCODE -eq 0

# AGENTS.md는 위쪽 한국어판 구역을 남기고 아래쪽을 새 원본 내용으로 채운다.
Invoke-Checked 'AGENTS.md 갱신' { uv run --no-project Build/Scripts/ko-agents.py --ref $Tag }
if (-not $merged) {
    Invoke-Checked 'AGENTS.md 반영' { git add AGENTS.md }
    $conflicts = git diff --name-only --diff-filter=U
    if ($conflicts) {
        "`n충돌이 났습니다. 해결하고 커밋한 뒤 번역 검사와 빌드를 직접 실행하세요."
        $conflicts
        exit 1
    }
    Invoke-Checked '병합 커밋' { git commit --no-edit }
}
elseif (git status --porcelain AGENTS.md) {
    Invoke-Checked 'AGENTS.md 커밋' { git commit -m "docs(ko): AGENTS.md 원본 구역을 $Tag 로 갱신" AGENTS.md }
}

"`n== 번역 검사"
& "$PSScriptRoot\check-ko-i18n.ps1"
$translationOk = $LASTEXITCODE -eq 0

"`n== 빌드"
Invoke-Checked '빌드' { dotnet msbuild BetterGenshinImpact.sln -restore -p:Configuration=Debug -nologo -tl:off -clp:ErrorsOnly }
'빌드 성공'

if ($RunTests) {
    "`n== 단위 테스트 (한국어 Windows 기준 알려진 실패 11건)"
    Invoke-Checked '서브모듈' { git submodule update --init }
    dotnet test Test/BetterGenshinImpact.UnitTest/BetterGenshinImpact.UnitTest.csproj -c Release --filter 'FullyQualifiedName!~Load_InvalidSearchExpandPercent_Throws'
}

"`n병합 브랜치: sync/$Tag (푸시하지 않음)"
if (-not $translationOk) { '번역을 보완해야 합니다.' }
'다음 단계: Docs/ko/upstream-sync.md 의 "마무리"'
