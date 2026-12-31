# 확인한 버전의 스크립트를 받아 User\JsScript에 넣는다. 버전은 scripts-upstream.json에 고정한다.
# 배포 zip의 "스크립트_받기.cmd"가 실행한다. Git 없이 동작하며 원격 저장소에서 읽기만 한다.
# 없는 것과 확인한 버전보다 낮은 것을 받는다. 같거나 높은 것은 건드리지 않는다. 작업 그룹이 하나도 없으면 기본 그룹(starter-groups)을 넣고, 있으면 그대로 둔다.
# 바꾼 이전 폴더는 User\ScriptBackup에 남기고 기록 파일(saved_files)은 옮겨 온다.
# -Overwrite: 버전과 상관없이 모두 다시 받는다.
# 받은 뒤에는 scripts-upstream.json의 edits를 적용한다(중국어 파티 이름 기본값 비우기). 이미 있는 스크립트에도 적용한다.
# -ResetGroups: 작업 그룹을 모두 지우고 기본 그룹으로 새로 만든다. 지운 그룹은 User\ScriptBackup에 남는다.
# -Ask: -ResetGroups를 하기 전에 물어본다("작업그룹_새로_만들기.cmd"가 쓴다).
# -AppDir: BetterGI 폴더. 생략하면 이 파일이 있는 폴더다.
param([string]$AppDir = $PSScriptRoot, [switch]$Overwrite, [switch]$ResetGroups, [switch]$Ask)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

# 받은 스크립트의 기본값 중 한국어 게임에서 쓸 수 없는 것을 바꾼다. 여러 번 실행해도 결과가 같다.
function Set-ScriptEdits {
    foreach ($script in $pin.edits.PSObject.Properties) {
        foreach ($file in $script.Value.PSObject.Properties) {
            $path = Join-Path $scriptRoot "$($script.Name)\$($file.Name)"
            if (-not (Test-Path -LiteralPath $path)) { continue }
            $original = [IO.File]::ReadAllText($path)
            $text = $original
            foreach ($pair in $file.Value) {
                if ($text.Contains($pair[0])) { $text = $text.Replace($pair[0], $pair[1]) }
                elseif (-not $text.Contains($pair[1])) { "바꿀 곳을 찾지 못했습니다: $($script.Name)\$($file.Name)" }
            }
            if ($text -cne $original) {
                [IO.File]::WriteAllText($path, $text, (New-Object Text.UTF8Encoding $false))
                "파티 이름 기본값을 비웠습니다: $($script.Name)\$($file.Name)"
            }
        }
    }
}

# 처음 쓰는 사람을 위한 기본 그룹. 그룹이 하나라도 있으면 아무것도 하지 않는다. -ResetGroups면 있는 그룹을 치우고 만든다.
function Add-StarterGroups {
    $groupRoot = Join-Path $AppDir 'User\ScriptGroup'
    $existing = @(Get-ChildItem -LiteralPath $groupRoot -Filter *.json -File -ErrorAction SilentlyContinue)
    if ($existing -and -not $ResetGroups) { return }
    # 덮어써 갱신한 폴더에는 이름이 바뀌기 전의 기본 그룹 파일이 남아 있어 뺀다.
    $starters = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'starter-groups') -Filter *.json -File |
        Where-Object { @('광물 대량 채굴', '필드 토벌') -notcontains $_.BaseName })
    if (-not $starters) { throw '기본 그룹 파일이 없습니다. zip을 다시 풀어 주세요.' }
    if ($existing) {
        $old = Join-Path $AppDir ('User\ScriptBackup\' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '\ScriptGroup')
        New-Item -ItemType Directory -Force $old | Out-Null
        $existing | Move-Item -Destination $old
        "기존 작업 그룹 $($existing.Count)개를 지웠습니다. 보관한 곳: $old"
    }
    New-Item -ItemType Directory -Force $groupRoot | Out-Null
    foreach ($file in $starters) {
        Copy-Item -LiteralPath $file.FullName -Destination $groupRoot
        "기본 그룹을 만들었습니다: $($file.BaseName)"
    }
    # 파티 이름은 기본 그룹에 적힌 값을 그대로 읽어 보인다.
    $parties = Get-ChildItem -LiteralPath $groupRoot -Filter *.json -File | ForEach-Object {
        $group = Get-Content -LiteralPath $_.FullName -Raw -Encoding UTF8 | ConvertFrom-Json
        $group.projects | Where-Object { $_.folderName -eq 'PartySwitch' -and $_.status -eq 'Enabled' } |
            ForEach-Object { [pscustomobject]@{ Party = $_.jsScriptSettingsObject.partyName; Group = $group.name } }
    }
    ''
    '다음: 게임에서 쓸 그룹의 파티를 아래 이름 그대로 만드세요.'
    $parties | Group-Object Party | ForEach-Object { "  $($_.Name)  ($($_.Group.Group -join ', '))" }
    ''
    if (Get-Process BetterGI -ErrorAction SilentlyContinue) { 'BetterGI를 껐다 켜면 그룹이 보입니다.' }
}

# 설치한 버전을 확인한 버전과 비교해 받아야 하는지 정한다. 버전을 읽을 수 없으면 직접 고친 것일 수 있어 두고 알린다.
function Test-Wanted([string]$name) {
    $folder = Join-Path $scriptRoot $name
    if ($Overwrite -or -not (Test-Path -LiteralPath $folder)) { return $true }
    $installed = $null
    try {
        $manifest = Get-Content -LiteralPath (Join-Path $folder 'manifest.json') -Raw -Encoding UTF8 -ErrorAction Stop | ConvertFrom-Json
        $installed = [version]([string]$manifest.version).Trim()
    } catch { }
    if (-not $installed) { Write-Host "버전을 읽지 못해 건너뜁니다: $name"; return $false }
    if ($installed -lt [version]$pin.scripts.$name) { return $true }
    Write-Host "이미 있어 건너뜁니다: $name $installed"
    return $false
}

$staging = $null
try {
    # zip에서는 같은 폴더, 저장소에서는 한 단계 위에 있다.
    $pinFile = Join-Path $PSScriptRoot 'scripts-upstream.json'
    if (-not (Test-Path -LiteralPath $pinFile)) { $pinFile = Join-Path $PSScriptRoot '..\scripts-upstream.json' }
    $pin = Get-Content -LiteralPath $pinFile -Raw -Encoding UTF8 | ConvertFrom-Json

    if (-not $PSBoundParameters.ContainsKey('AppDir') -and -not (Test-Path -LiteralPath (Join-Path $AppDir 'BetterGI.exe'))) {
        throw 'BetterGI.exe가 있는 폴더에서 실행하거나 -AppDir 로 폴더를 지정하세요.'
    }
    $AppDir = (Resolve-Path -LiteralPath $AppDir).Path
    $scriptRoot = Join-Path $AppDir 'User\JsScript'
    if ($ResetGroups) {
        # 켜 둔 프로그램은 들고 있던 그룹을 다시 저장할 수 있다.
        if (Get-Process BetterGI -ErrorAction SilentlyContinue) { throw 'BetterGI가 실행 중입니다. 종료한 뒤 다시 실행하세요.' }
        if ($Ask -and (Read-Host '작업 그룹을 모두 지우고 기본 그룹으로 새로 만듭니다. 계속하려면 y를 입력하세요') -ne 'y') {
            '아무것도 바꾸지 않았습니다.'
            exit 0
        }
    }

    $names = @($pin.scripts.PSObject.Properties.Name)
    $wanted = @($names | Where-Object { Test-Wanted $_ })
    if (-not $wanted) {
        '받을 스크립트가 없습니다.'
        Set-ScriptEdits
        Add-StarterGroups
        exit 0
    }
    $replacing = @($wanted | Where-Object { Test-Path -LiteralPath (Join-Path $scriptRoot $_) })
    if ($replacing -and (Get-Process BetterGI -ErrorAction SilentlyContinue)) {
        throw 'BetterGI가 실행 중입니다. 종료한 뒤 다시 실행하세요.'
    }

    $staging = Join-Path $AppDir 'User\_download'
    if (Test-Path -LiteralPath $staging) { Remove-Item -LiteralPath $staging -Recurse -Force }
    New-Item -ItemType Directory -Force $staging, $scriptRoot | Out-Null

    '스크립트 저장소를 내려받습니다(약 90MB). 잠시 기다리세요.'
    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
    $zip = Join-Path $staging 'repo.zip'
    $repo = ([Uri]$pin.repo).AbsolutePath.Trim('/')
    # Invoke-WebRequest -OutFile은 PowerShell 5.1에서 대괄호가 있는 경로에 쓰지 못한다.
    (New-Object Net.WebClient).DownloadFile("https://codeload.github.com/$repo/zip/$($pin.commit)", $zip)

    # 필요한 스크립트 폴더만 푼다.
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    $archive = [IO.Compression.ZipFile]::Open($zip, 'Read', [Text.Encoding]::UTF8)
    try {
        foreach ($entry in $archive.Entries) {
            if ($entry.FullName -notmatch '^[^/]+/repo/js/([^/]+)/(.*[^/])$') { continue }
            $name = $Matches[1]
            $relative = $Matches[2]
            if ($wanted -notcontains $name) { continue }
            $target = [IO.Path]::GetFullPath((Join-Path $staging "$name\$relative"))
            if (-not $target.StartsWith("$staging\$name\", [StringComparison]::OrdinalIgnoreCase)) {
                throw "압축 파일에 잘못된 경로가 있습니다: $($entry.FullName)"
            }
            [IO.Directory]::CreateDirectory((Split-Path $target)) | Out-Null
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $target)
        }
    } finally {
        $archive.Dispose()
    }

    # 모두 확인한 뒤에 옮긴다. 받다가 멈추면 반쪽 스크립트가 남지 않는다.
    foreach ($name in $wanted) {
        $manifest = Join-Path $staging "$name\manifest.json"
        if (-not (Test-Path -LiteralPath $manifest)) { throw "받은 내용에 $name 이(가) 없습니다." }
        # 일부 스크립트(AbundantOre)는 버전 끝에 공백이 있어 잘라서 비교한다.
        $version = ([string](Get-Content -LiteralPath $manifest -Raw -Encoding UTF8 | ConvertFrom-Json).version).Trim()
        if ($version -ne $pin.scripts.$name) { throw "$name 버전이 다릅니다: $version (확인한 버전 $($pin.scripts.$name))" }
    }

    $backupRoot = Join-Path $AppDir ('User\ScriptBackup\' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
    foreach ($name in $wanted) {
        $target = Join-Path $scriptRoot $name
        $backup = Join-Path $backupRoot $name
        $source = Join-Path $staging $name
        $replaced = Test-Path -LiteralPath $target
        if ($replaced) {
            # 저장 파일까지 새 폴더에 옮긴 뒤에 바꿔 넣는다. 도중에 멈추면 이전 폴더가 그대로 남는다.
            $manifest = Get-Content -LiteralPath (Join-Path $source 'manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
            $patterns = @($manifest.saved_files | Where-Object { $_ } | ForEach-Object { if ($_.EndsWith('/')) { "$_*" } else { $_ } })
            foreach ($file in Get-ChildItem -LiteralPath $target -Recurse -File) {
                $relative = $file.FullName.Substring($target.Length + 1).Replace('\', '/')
                if (-not ($patterns | Where-Object { $relative -like $_ })) { continue }
                $destination = Join-Path $source $relative
                [IO.Directory]::CreateDirectory((Split-Path $destination)) | Out-Null
                Copy-Item -LiteralPath $file.FullName -Destination $destination -Force
            }
            New-Item -ItemType Directory -Force $backupRoot | Out-Null
            Move-Item -LiteralPath $target -Destination $backup
        }
        try {
            Move-Item -LiteralPath $source -Destination $target
        } catch {
            if ($replaced) { Move-Item -LiteralPath $backup -Destination $target }
            throw
        }
        "받았습니다: $name $($pin.scripts.$name)"
        if ($replaced) { "  이전 폴더: $backup" }
    }
    Set-ScriptEdits
    Add-StarterGroups
    '완료했습니다.'
}
catch {
    "받지 못했습니다: $($_.Exception.Message)"
    exit 1
}
finally {
    if ($staging -and (Test-Path -LiteralPath $staging)) { Remove-Item -LiteralPath $staging -Recurse -Force }
}
