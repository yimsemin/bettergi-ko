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

# 편지함 열기는 원본의 새 우편 그림에서 봉투를 잘라 찾는다.
Test-Name (Test-Path "$app\GameTask\Common\Element\Assets\1920x1080\esc_mail_reward.png") '우편 아이콘 그림이 없습니다: esc_mail_reward.png'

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

# '생일 편지를 한국어로 받기'는 그룹의 항목이 모두 RunMulti 의 한 곳에서 실행되고, NormalEndException 이 그룹을 멈춘다고 본다.
$scriptService = Read-Text "$app\Service\ScriptService.cs"
Test-Name ([regex]::Matches($scriptService, 'await ExecuteProject\(').Count -eq 1) '그룹 항목을 실행하는 곳이 한 곳이 아닙니다(Service\ScriptService.cs). 생일 편지를 기다리지 않는 항목이 생깁니다.'
Test-Name ($scriptService -match 'catch \(NormalEndException\)\s*\{\s*throw;') 'NormalEndException 이 그룹을 멈추지 않습니다(Service\ScriptService.cs). 게임 언어를 바꾸지 못해도 작업을 이어 갑니다.'
Test-Name ((Read-Text "$app\Core\Script\ScriptExecution.cs") -match 'when \(ct\.IsCancellationRequested\)\s*\{\s*throw new OperationCanceledException') '스크립트가 취소될 때 끝나는 방식이 바뀌었습니다(Core\Script\ScriptExecution.cs). 생일 편지를 기다린 뒤 다시 시작하는지 확인해야 합니다.'

# 홈은 원본 시작 화면이 열린 뒤 그 자리에 들어가고, 창의 둘째 줄에 있는 왼쪽 메뉴를 접는다.
Test-Name ((Read-Text "$app\Service\ApplicationHostService.cs").Contains('Navigate(typeof(HomePage))')) '시작 화면을 여는 방식이 바뀌었습니다(Service\ApplicationHostService.cs). 홈이 첫 화면으로 열리는지 확인해야 합니다.'
Test-Name ((Read-Text "$app\View\MainWindow.xaml") -match '<ui:NavigationView x:Name="RootNavigation"\s+Grid\.Column="0"\s+Grid\.Row="1"') '왼쪽 메뉴의 자리가 바뀌었습니다(View\MainWindow.xaml). 홈의 메뉴 숨김과 ''홈으로'' 줄을 확인해야 합니다.'
foreach ($image in 'logo.png', 'logo.ico') {
    Test-Name (Test-Path "$app\Resources\Images\$image") "앱 아이콘의 위치가 바뀌었습니다: Resources\Images\$image"
}

# 보상 받기 작업은 원본이 돌려주는 중국어 결과를 그대로 비교한다.
$jobs = (Get-ChildItem "$app\GameTask\Common\Job" -Filter *.cs | ForEach-Object { Read-Text $_.FullName }) -join "`n"
$results = [regex]::Matches((Read-Text "$overlay\GameTask\KoreanGame\DailyRewardText.cs"), '"([^"]*\p{IsCJKUnifiedIdeographs}[^"]*)"') |
    ForEach-Object { $_.Groups[1].Value }
foreach ($result in $results) {
    Test-Name ($jobs.Contains("`"$result`"")) "보상 받기의 결과 문구가 원본에 없습니다: $result (GameTask\Common\Job)"
}

# 홈의 남은 시간은 스크립트 로그를 원본 형식 이름으로 골라 읽는다.
$logSource = [regex]::Match((Read-Text "$overlay\Service\Ui\RunProgressListener.cs"), 'ScriptLog = "([\w.]+)\.(\w+)"')
$scriptLog = Read-Text "$app\Core\Script\Dependence\Log.cs"
Test-Name ($logSource.Success -and $scriptLog.Contains("namespace $($logSource.Groups[1].Value);") -and $scriptLog.Contains("ILogger<$($logSource.Groups[2].Value)>")) '스크립트 로그의 이름이 바뀌었습니다(Core\Script\Dependence\Log.cs). 홈에 경로 수와 남은 시간이 보이지 않습니다.'

# 배포할 때 빼는 글자 인식 모델(upstream.ps1 의 Remove-UnusedFiles)을 원본이 다시 쓰는지 본다.
$oldModels = Get-ChildItem $app -Recurse -Filter *.cs | Select-String -Pattern 'PaddleOCR\\(Det|Rec)\\V[45]'
Test-Name (-not $oldModels) '원본이 PaddleOCR V4·V5 모델을 씁니다. scripts\upstream.ps1 의 Remove-UnusedFiles 에서 그 모델을 남겨야 합니다.'

# 원본은 저장 데이터를 변환하지 않는다. 형식이 바뀌면 쓰던 폴더에 덮어쓴 사람의 데이터가 읽히지 않는다.
$formats = @{
    PuloniaAccountProgressFiles = '1,1'; PuloniaCombatTeamSettings = '1'; PuloniaGenshinAccountSettings = '2'
    PuloniaTaskPlan = '6'; PuloniaTaskPlanCatalog = '1'; PuloniaTaskPlanViewState = '1'; PuloniaTaskState = '9'; QuickRunSettings = '1'
}
$found = @{}
foreach ($file in Get-ChildItem "$app\Pulonia" -Recurse -Filter *.cs -ErrorAction SilentlyContinue) {
    $versions = [regex]::Matches((Read-Text $file.FullName), 'const int CurrentSchemaVersion = (\d+)')
    if ($versions.Count) { $found[$file.BaseName] = ($versions | ForEach-Object { $_.Groups[1].Value }) -join ',' }
}
foreach ($name in @($formats.Keys) + @($found.Keys) | Sort-Object -Unique) {
    Test-Name ($formats[$name] -eq $found[$name]) "저장 데이터 형식이 바뀌었습니다: $name $($formats[$name]) → $($found[$name]). docs\build.md의 '갱신'을 고치고 이 목록을 갱신해야 합니다."
}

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
