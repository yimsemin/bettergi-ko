# 한국어판 설정: 화면 언어를 한국어로 바꾸고 업데이트 알림을 끈다. 디스코드 알림 이름이 원본 기본값이면 `BetterGI·Ko`로 바꾼다. JS 알림 허용 여부와 정지(F10)·일시정지(F9) 단축키는 저장된 값이 없을 때만 넣는다. 공식 스크립트 저장소 경로는 이 폴더에 맞춘다. 다른 설정은 건드리지 않는다.
# 이전 판에서 남은 업데이트 프로그램은 지우지 않고 이름을 바꿔 실행되지 않게 한다.
# 배포 zip의 "한국어로_설정.cmd"가 실행한다.
$ErrorActionPreference = 'Stop'
$config = Join-Path $PSScriptRoot 'User\config.json'
$utf8 = New-Object Text.UTF8Encoding($false)
$noticeOff = '999.0.0'

# 지정한 객체의 첫 줄에 항목을 넣는다. 객체가 없으면 만든다.
function Add-JsonEntry([string]$json, [string]$entry, [string]$parent) {
    $open = if ($parent) { [regex]::Match($json, '"' + $parent + '"\s*:\s*\{') } else { [regex]::Match($json, '\{') }
    if (-not $open.Success) {
        $entry = '"' + $parent + '": { ' + $entry + ' }'
        $open = [regex]::Match($json, '\{')
    }
    $at = $open.Index + $open.Length
    $comma = if ($json.Substring($at).TrimStart().StartsWith('}')) { '' } else { ',' }
    return $json.Insert($at, "`r`n  $entry$comma")
}

# 문자열 값 하나만 바꾼다. 키가 없으면 넣는다.
function Set-JsonText([string]$json, [string]$key, [string]$value, [string]$parent) {
    $pattern = [regex]('("' + $key + '"\s*:\s*)(?:"(?:[^"\\]|\\.)*"|null)')
    if ($pattern.IsMatch($json)) { return $pattern.Replace($json, ('${1}"' + $value + '"'), 1) }
    return Add-JsonEntry $json ('"' + $key + '": "' + $value + '"') $parent
}

try {
    if (Get-Process BetterGI -ErrorAction SilentlyContinue) {
        '바꾸지 않았습니다. BetterGI가 실행 중입니다. 종료한 뒤 다시 실행하세요.'
        '(실행 중에 바꾸면 BetterGI가 종료하면서 설정을 다시 덮어씁니다.)'
        exit 1
    }

    $updater = Join-Path $PSScriptRoot 'BetterGI.update.exe'
    if (Test-Path -LiteralPath $updater) {
        Move-Item -LiteralPath $updater "$updater.bak" -Force
        '남아 있던 업데이트 프로그램을 BetterGI.update.exe.bak 으로 바꿨습니다(원본 중국어판 설치 방지).'
    }

    # 공식 스크립트 저장소 경로를 이 폴더에 맞춘다. 폴더를 옮기거나 이름을 바꾸면 저장된 경로가 낡아
    # 프로그램이 `官方仓库配置无效`로 저장소 업데이트를 거부한다.
    $registry = Join-Path $PSScriptRoot 'User\Pulonia\ScriptResources\repositories.json'
    if (Test-Path -LiteralPath $registry) {
        $regBefore = [IO.File]::ReadAllText($registry)
        $officialDir = (Join-Path $PSScriptRoot 'Repos\bettergi-scripts-list').Replace('\', '\\')
        $dirPattern = [regex]('("id"\s*:\s*"official"[^{}]*?"directory"\s*:\s*)"((?:[^"\\]|\\.)*)"')
        $dirMatch = $dirPattern.Match($regBefore)
        if ($dirMatch.Success -and -not [string]::Equals($dirMatch.Groups[2].Value, $officialDir, [StringComparison]::OrdinalIgnoreCase)) {
            Copy-Item -LiteralPath $registry "$registry.bak" -Force
            $regAfter = $dirPattern.Replace($regBefore, { param($m) $m.Groups[1].Value + '"' + $officialDir + '"' }, 1)
            [IO.File]::WriteAllText($registry, $regAfter, $utf8)
            '공식 스크립트 저장소 경로를 이 폴더에 맞췄습니다(이전 값은 repositories.json.bak에 있습니다).'
        }
    }

    $exists = Test-Path -LiteralPath $config
    $before = if ($exists) { [IO.File]::ReadAllText($config) } else { '{}' }
    $after = Set-JsonText $before 'uiCultureInfoName' 'ko' 'otherConfig'
    $after = Set-JsonText $after 'notShowNewVersionNoticeEndVersion' $noticeOff ''
    # 직접 바꾼 이름은 두고, 원본 기본값일 때만 바꾼다.
    $after = $after.Replace('"discordWebhookUsername": "BetterGI·更好的原神"', '"discordWebhookUsername": "BetterGI·Ko"')
    # 저장된 값이 있으면 사용자가 끈 것일 수 있어 그대로 둔다.
    $jsNotice = $after -notmatch '"jsNotificationEnabled"\s*:'
    if ($jsNotice) { $after = Add-JsonEntry $after '"jsNotificationEnabled": true' 'notificationConfig' }
    # 단축키도 저장된 값이 있으면(비워 둔 것 포함) 그대로 둔다.
    $keys = @()
    foreach ($key in @(@('cancelTaskHotkey', 'F10', '정지'), @('suspendHotkey', 'F9', '일시정지'))) {
        if ($after -notmatch ('"' + $key[0] + '"\s*:')) {
            $after = Add-JsonEntry $after ('"' + $key[0] + '": "' + $key[1] + '"') 'hotKeyConfig'
            $keys += "$($key[2]) $($key[1])"
        }
    }

    if ($after -ceq $before) {
        '이미 한국어 화면이고 업데이트 알림이 꺼져 있습니다. 바꾼 것이 없습니다.'
        if (-not (Test-Path -LiteralPath (Join-Path $PSScriptRoot 'User\ScriptGroup'))) { '다음: 스크립트_받기.cmd를 실행하세요.' }
        exit 0
    }

    New-Item -ItemType Directory -Force (Split-Path $config) | Out-Null
    if ($exists) { Copy-Item -LiteralPath $config "$config.bak" -Force }
    [IO.File]::WriteAllText($config, $after, $utf8)

    '설정을 마쳤습니다.'
    ''
    '- 화면 언어: 한국어'
    '- 업데이트 알림: 끔'
    '  이유: 알림을 따라 업데이트하면 원본(중국어판)이 설치되어 한국어 화면이 사라질 수 있습니다.'
    '  새 버전은 한국어판 zip을 이 폴더에 덮어써 적용하세요.'
    '- 디스코드 알림 이름: 원본 기본값이었다면 BetterGI·Ko'
    if ($jsNotice) { '- JS 알림 허용 여부: 켬' }
    if ($keys) { "- 단축키: $($keys -join ', ')" }
    if ($exists) {
        ''
        '다른 설정은 그대로입니다. 바꾸기 전 설정은 User\config.json.bak에 있습니다.'
    }
    if (-not (Test-Path -LiteralPath (Join-Path $PSScriptRoot 'User\ScriptGroup'))) {
        ''
        '다음: 스크립트_받기.cmd를 실행하세요.'
    }
}
catch {
    "설정하지 못했습니다: $($_.Exception.Message)"
    exit 1
}
