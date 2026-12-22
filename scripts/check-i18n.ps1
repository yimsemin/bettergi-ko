# ko.json 검사: 번역 누락, 사라진 키, 자리표시자({0})·줄 수 불일치.
# 화면·코드에 직접 적힌 문구 검사(ko-untranslated.py): 번역을 마친 화면에 빠진 문구가 없는지.
# 원본 i18n 도구는 모든 언어 파일을 함께 고치므로, 임시 복사본에서 키만 추출한다.
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\upstream.ps1"
$repo = New-WorkTree
$work = Join-Path ([IO.Path]::GetTempPath()) "bgi-ko-i18n-$PID"
try {
    robocopy "$repo\BetterGenshinImpact" $work *.xaml *.cs *.csproj /S /XD bin obj /NFL /NDL /NJH /NJS | Out-Null
    New-Item -ItemType Directory -Force "$work\User\I18n" | Out-Null
    Set-Content "$work\User\I18n\ko.json" '{}' -Encoding ascii
    dotnet run --project "$repo\Build\BetterGenshinImpact.I18nSync" -- --project $work | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "키 추출 실패 (종료 코드 $LASTEXITCODE)" }

    Add-Type -AssemblyName System.Web.Extensions
    $json = New-Object System.Web.Script.Serialization.JavaScriptSerializer
    $json.MaxJsonLength = [int]::MaxValue
    function Read-Json($path) { , $json.DeserializeObject([IO.File]::ReadAllText($path)) }

    $source = Read-Json "$work\User\I18n\ko.json"
    $ko = Read-Json "$repo\BetterGenshinImpact\User\I18n\ko.json"

    # XAML의 {i18n:T '...'}는 실행할 때 따옴표가 빠진 문자열을 키로 찾는다.
    $keys = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::Ordinal)
    foreach ($key in $source.Keys) {
        if ($key.Length -gt 1 -and $key.StartsWith("'") -and $key.EndsWith("'")) {
            [void]$keys.Add($key.Substring(1, $key.Length - 2))
        } else { [void]$keys.Add($key) }
    }

    function Get-Placeholders($text) {
        ([regex]::Matches($text, '\{\d+[^}]*\}') | ForEach-Object Value | Sort-Object) -join ','
    }
    $problems = @()
    foreach ($key in $keys) {
        if (-not $ko.ContainsKey($key) -or [string]::IsNullOrWhiteSpace($ko[$key])) { $problems += "누락: $key"; continue }
        if ((Get-Placeholders $key) -ne (Get-Placeholders $ko[$key])) { $problems += "자리표시자 불일치: $key" }
        if ($key.Split("`n").Count -ne $ko[$key].Split("`n").Count) { $problems += "줄 수 불일치: $key" }
    }
    foreach ($key in $ko.Keys) { if (-not $keys.Contains($key)) { $problems += "원본에서 사라진 키: $key" } }

    $problems
    "키 $($keys.Count)개, 문제 $($problems.Count)건"
    # 개발 PC는 uv, CI는 python을 쓴다.
    if (Get-Command uv -ErrorAction SilentlyContinue) {
        uv run --no-project "$PSScriptRoot\ko-untranslated.py" --source "$repo\BetterGenshinImpact"
    } else {
        python "$PSScriptRoot\ko-untranslated.py" --source "$repo\BetterGenshinImpact"
    }
    if ($LASTEXITCODE -ne 0 -or $problems.Count) { exit 1 }
} finally {
    if (Test-Path $work) { Remove-Item $work -Recurse -Force }
}
