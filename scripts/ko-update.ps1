# 사용 폴더(dist\BetterGI)를 내 저장소의 main 최신으로 갱신한다. 저장소, Git, .NET 10 SDK가 있는 PC에서 쓴다.
# 받기 -> ZIP 만들기 -> User 폴더 백업 -> 덮어쓰기 -> 스크립트 받기. 빌드까지 성공해야 사용 폴더를 건드린다.
# 홈의 '업데이트' 단추는 -FromApp 으로 실행한다: BetterGI를 닫을지 물어보고, 끝나면 다시 켠다.
param([switch]$FromApp)
. "$PSScriptRoot\upstream.ps1"
Set-Location $Root
$app = Join-Path $Root 'dist\BetterGI'

function Get-AppProcess {
    @(Get-Process BetterGI -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path.StartsWith("$app\", [StringComparison]::OrdinalIgnoreCase) })
}

try {
    # 단추와 명령줄에서 동시에 돌리면 같은 폴더를 함께 덮어쓴다.
    $lock = New-Object Threading.Mutex($false, 'Global\bettergi-ko-update')
    try { $free = $lock.WaitOne(0) } catch [Threading.AbandonedMutexException] { $free = $true }
    if (-not $free) { throw '이미 업데이트가 진행 중입니다.' }

    if (-not (Test-Path "$app\BetterGI.exe")) { throw "사용 폴더가 없습니다: $app" }
    if (-not (Get-Command git -ErrorAction SilentlyContinue)) { throw 'Git이 없습니다. winget install Git.Git' }
    if (-not $FromApp -and (Get-AppProcess)) { throw 'BetterGI를 끄고 다시 실행하세요.' }

    $branch = git rev-parse --abbrev-ref HEAD
    if ($branch -ne 'main') { throw "저장소가 main이 아니라 $branch 브랜치입니다. 작업을 마친 뒤 main에서 실행하세요." }
    if (git status --porcelain) { throw '저장소에 커밋하지 않은 변경이 있어 멈춥니다.' }
    Invoke-Checked '최신 받기' { git pull --ff-only --quiet origin main }

    # 받은 뒤의 스크립트로 만든다.
    Invoke-Checked 'ZIP 만들기' { powershell -NoProfile -ExecutionPolicy Bypass -File "$Root\scripts\make-package.ps1" }
    $zip = Get-ChildItem "$Root\dist\BetterGI_v*.zip" | Sort-Object LastWriteTime | Select-Object -Last 1

    if (Get-AppProcess) {
        Read-Host '새 버전을 만들었습니다. 실행 중인 작업이 없는지 확인하고 Enter를 누르면 BetterGI를 닫고 설치합니다(그만두려면 창 닫기)' | Out-Null
        Get-AppProcess | ForEach-Object { $_.CloseMainWindow() | Out-Null }
        $waiting = $false
        while (Get-AppProcess) {
            if (-not $waiting) { '아직 켜져 있으면 트레이 아이콘에서 종료하세요. 분리 데스크톱 창도 닫으세요.'; $waiting = $true }
            Start-Sleep -Seconds 1
        }
    }

    # 되돌릴 수 있게 설정을 복사해 둔다. 최근 3개만 남긴다.
    if (Test-Path "$app\User") {
        $backups = Join-Path $Root 'dist\backup'
        New-Item -ItemType Directory -Force $backups | Out-Null
        $backup = Join-Path $backups ('User-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
        Copy-Item -LiteralPath "$app\User" $backup -Recurse
        "설정 백업: $backup"
        Get-ChildItem $backups -Directory -Filter 'User-*' | Sort-Object Name -Descending | Select-Object -Skip 3 |
            Remove-Item -Recurse -Force
    }

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [IO.Compression.ZipFile]::OpenRead($zip.FullName)
    try {
        foreach ($entry in $archive.Entries) {
            if (-not $entry.Name) { continue }
            $target = Join-Path $app $entry.FullName
            [IO.Directory]::CreateDirectory((Split-Path $target)) | Out-Null
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $target, $true)
        }
    } finally {
        $archive.Dispose()
    }

    Invoke-Checked '스크립트 받기' { powershell -NoProfile -ExecutionPolicy Bypass -File "$app\ko-fetch-scripts.ps1" }
    '업데이트를 마쳤습니다.'
    if ($FromApp) { Start-Process "$app\BetterGI.exe" -WorkingDirectory $app }
} catch {
    Write-Host "업데이트를 멈췄습니다: $($_.Exception.Message)" -ForegroundColor Red
    if (-not $FromApp) { exit 1 }
}
if ($FromApp) { Read-Host '창을 닫으려면 Enter를 누르세요' | Out-Null }
