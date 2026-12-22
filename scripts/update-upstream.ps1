# 원본의 최신 정식 릴리스로 upstream.json 을 올리고 원본 의존·patch·번역·빌드를 검사한다. 커밋하지 않는다.
# patch 나 빌드가 실패하면 upstream.json 을 되돌린다. 절차: docs/update-upstream.md
param(
    [switch]$CheckOnly,  # 새 릴리스가 있는지만 확인
    [string]$Tag         # 생략하면 최신 정식 릴리스
)
. "$PSScriptRoot\upstream.ps1"
Set-Location $Root

$pin = Get-Upstream
if (-not $Tag) {
    $Tag = gh release view -R babalae/better-genshin-impact --json tagName --jq .tagName
    if ($LASTEXITCODE -ne 0 -or -not $Tag) { throw '최신 릴리스를 확인하지 못했습니다.' }
}
if ($Tag -eq $pin.tag) { "이미 쓰는 릴리스입니다: $Tag"; exit 0 }
"새 릴리스: $Tag (지금 $($pin.tag))"
if ($CheckOnly) { exit 0 }

# 주석 태그는 ^{} 줄이 커밋이다.
$refs = git ls-remote "$($pin.repo).git" "refs/tags/$Tag" "refs/tags/$Tag^{}"
if ($LASTEXITCODE -ne 0 -or -not $refs) { throw "태그를 찾지 못했습니다: $Tag" }
$commit = (@($refs)[-1] -split "`t")[0]

$backup = Get-Content upstream.json -Raw
$json = $backup -replace '("tag":\s*")[^"]*', "`${1}$Tag" -replace '("commit":\s*")[^"]*', "`${1}$commit"
[IO.File]::WriteAllText("$Root\upstream.json", $json)
try {
    "`n== 원본 의존 검사"
    & "$PSScriptRoot\check-upstream-deps.ps1"
    if ($LASTEXITCODE -ne 0) { '위 항목에 기대는 기능을 고쳐야 합니다.' }
    "`n== 빌드"
    & "$PSScriptRoot\build.ps1"
} catch {
    [IO.File]::WriteAllText("$Root\upstream.json", $backup)
    "upstream.json 을 되돌렸습니다."
    throw
}
"`n== 번역 검사"
& "$PSScriptRoot\check-i18n.ps1"
if ($LASTEXITCODE -ne 0) { '번역을 보완해야 합니다.' }
'다음 단계: docs/update-upstream.md 의 "마무리"'
