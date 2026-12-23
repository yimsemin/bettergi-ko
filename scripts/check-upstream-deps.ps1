# 빌드가 잡지 못하는 원본 의존을 확인한다: overlay 가 이름(문자열)으로 찾는 것과, overlay 와 원본의 파일 경로 겹침.
# 문제가 있으면 목록을 보이고 종료 코드 1로 끝낸다. 대상 목록은 overlay 코드에서 읽는다.
param(
    [string]$Source  # 검사할 원본 폴더. 생략하면 upstream.json 의 원본
)
. "$PSScriptRoot\upstream.ps1"
Set-Location $Root

if (-not $Source) { $Source = Get-UpstreamSource }
$Source = (Resolve-Path $Source).Path
$app = Join-Path $Source 'BetterGenshinImpact'
$overlay = Join-Path $Root 'overlay\BetterGenshinImpact'
$problems = New-Object System.Collections.Generic.List[string]
$checked = 0

function Read-Text([string]$path) { if (Test-Path $path) { [IO.File]::ReadAllText($path) } else { '' } }
function Test-Name([bool]$found, [string]$message) {
    $script:checked++
    if (-not $found) { $script:problems.Add($message) }
}

$overlayCode = Get-ChildItem $overlay -Recurse -Filter *.cs
$upstreamCode = @(Get-ChildItem $app -Recurse -Filter *.cs -ErrorAction SilentlyContinue)

# 화면 판정 이미지 이름: ElementRecognition.Get("이름", …)
$recognition = Read-Text "$app\GameTask\Common\Element\Assets\Recognition.json"
$keys = $overlayCode | Select-String -Pattern 'ElementRecognition\.Get\("(\w+)"' -AllMatches |
    ForEach-Object { $_.Matches } | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique
foreach ($key in $keys) {
    Test-Name ($recognition.Contains("`"$key`"")) "화면 판정 이름이 없습니다: $key (Recognition.json)"
}

# 메뉴 숨김의 페이지 이름
$pages = [regex]::Matches((Read-Text "$overlay\Service\Ui\KoreanMenuHider.cs"), '\("(\w+Page)",') |
    ForEach-Object { $_.Groups[1].Value }
$classes = @{}
$upstreamCode | Select-String -Pattern '\bclass\s+(\w+Page)\b' -AllMatches |
    ForEach-Object { $_.Matches } | ForEach-Object { $classes[$_.Groups[1].Value] = $true }
foreach ($page in $pages) {
    Test-Name ($classes.ContainsKey($page)) "메뉴 숨김의 페이지가 없습니다: $page"
}

# 화면 번역에서 제외하는 창의 형식 이름
$windows = [regex]::Matches((Read-Text "$overlay\Service\I18n\KoreanTextPatcher.cs"), 'GetType\(\)\.Name != "(\w+)"') |
    ForEach-Object { $_.Groups[1].Value }
foreach ($window in $windows) {
    Test-Name ([bool]($upstreamCode | Select-String -Pattern "\bclass\s+$window\b" -List)) "번역에서 제외하는 창이 없습니다: $window"
}

# 몬스터 고르기는 설정 입력 칸의 TextBox.Name 이 설정 이름이라고 본다.
$settingItem = Read-Text "$app\Model\SettingItem.cs"
Test-Name ($settingItem -match 'new TextBox\s*\{[^}]*\bName = Name\b') '설정 입력 칸에 설정 이름이 붙지 않습니다(Model\SettingItem.cs). 몬스터 고르기가 동작하지 않습니다.'

# '정한 시각에 다른 그룹 실행'은 그룹의 항목이 모두 RunMulti 의 한 곳에서 실행되고, NormalEndException 이 그룹을 멈춘다고 본다.
$scriptService = Read-Text "$app\Service\ScriptService.cs"
Test-Name ([regex]::Matches($scriptService, 'await ExecuteProject\(').Count -eq 1) '그룹 항목을 실행하는 곳이 한 곳이 아닙니다(Service\ScriptService.cs). 정한 시각에 멈추지 않는 항목이 생깁니다.'
Test-Name ($scriptService -match 'catch \(NormalEndException\)\s*\{\s*throw;') 'NormalEndException 이 그룹을 멈추지 않습니다(Service\ScriptService.cs). 정한 시각의 그룹이 실패해도 작업을 이어 갑니다.'
Test-Name ((Read-Text "$app\ViewModel\Pages\ScriptControlViewModel.cs").Contains('User\ScriptGroup')) '그룹 파일의 폴더가 바뀌었습니다(ViewModel\Pages\ScriptControlViewModel.cs). 정한 시각에 실행할 그룹을 읽지 못합니다.'
Test-Name ((Read-Text "$app\Core\Script\ScriptExecution.cs") -match 'when \(ct\.IsCancellationRequested\)\s*\{\s*throw new OperationCanceledException') '스크립트가 취소될 때 끝나는 방식이 바뀌었습니다(Core\Script\ScriptExecution.cs). 정한 시각에 멈추고 다시 시작하는지 확인해야 합니다.'

# overlay 는 새 파일만 둔다. 원본에 같은 경로가 생기면 원본 파일을 덮어쓴다.
$overlayRoot = Join-Path $Root 'overlay'
foreach ($file in Get-ChildItem $overlayRoot -Recurse -File) {
    $relative = $file.FullName.Substring($overlayRoot.Length + 1)
    Test-Name (-not (Test-Path -LiteralPath (Join-Path $Source $relative))) "원본에 같은 경로의 파일이 있습니다: $relative"
}

$problems
"원본 의존 검사: $($checked)건 확인, 문제 $($problems.Count)건"
if ($problems.Count -gt 0) { exit 1 }
exit 0
