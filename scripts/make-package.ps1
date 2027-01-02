# 한국어판 실행 파일 묶음(dist/*.zip)을 만든다.
# 원본 공식 배포본(스크립트 저장소 화면 등이 들어 있음) 위에 한국어판 빌드를 덮어쓴다.
# 업데이트 프로그램(BetterGI.update.exe)은 원본(중국어판)을 설치하므로 뺀다.
# 처음 실행하면 공식 배포본(약 470MB)을 dist 폴더에 내려받는다.
. "$PSScriptRoot\upstream.ps1"
Set-Location $Root

# 오래 걸리는 작업 뒤에 실패하지 않도록 필요한 도구를 먼저 확인한다.
if (-not (Get-Command git -ErrorAction SilentlyContinue)) { throw 'Git이 없습니다. winget install Git.Git 으로 설치하고 새 창에서 다시 실행하세요.' }
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue) -or -not (dotnet --list-sdks | Select-String '^10\.')) {
    throw '.NET 10 SDK가 없습니다. winget install Microsoft.DotNet.SDK.10 으로 설치하고 새 창에서 다시 실행하세요.'
}

$version = (Get-Upstream).tag
$source = New-WorkTree

New-Item -ItemType Directory -Force dist | Out-Null
Set-Content dist\.gitignore '*' -Encoding ascii

$archive = "dist\BetterGI_v$version.7z"
if (-not (Test-Path $archive)) {
    '공식 배포본을 내려받습니다(약 470MB).'
    # 공개 파일이라 로그인 없이 받는다. 다 받은 뒤에 이름을 바꿔, 받다 끊긴 파일이 남지 않게 한다.
    $url = "$((Get-Upstream).repo)/releases/download/$version/BetterGI_v$version.7z"
    Invoke-Checked '공식 배포본 내려받기' { curl.exe --fail --location --retry 3 --silent --show-error --output "$archive.part" $url }
    Move-Item "$archive.part" $archive
}

$work = 'dist\work'
if (Test-Path $work) { Remove-Item $work -Recurse -Force }
New-Item -ItemType Directory $work | Out-Null
Invoke-Checked '압축 풀기' { dotnet run "$PSScriptRoot\extract-7z.cs" -- (Resolve-Path $archive).Path (Resolve-Path $work).Path }
$exe = Get-ChildItem $work -Recurse -Filter BetterGI.exe | Select-Object -First 1
if (-not $exe) { throw '공식 배포본에서 BetterGI.exe를 찾지 못했습니다.' }
$app = $exe.DirectoryName

# 이전에 실행해 생긴 개인 설정이 섞이지 않도록 매번 빈 폴더에 빌드한다.
$publish = Join-Path $PWD 'dist\publish'
if (Test-Path $publish) { Remove-Item $publish -Recurse -Force }
Invoke-Checked '빌드' { dotnet publish "$source\BetterGenshinImpact\BetterGenshinImpact.csproj" -c Release -p:PublishProfile=FolderProfile "-p:Version=$version" -p:DebugType=none "-p:SatelliteResourceLanguages=ko%3Bzh-Hans" "-p:PublishDir=$publish\" -nologo -v:q -clp:ErrorsOnly }
# 원본 배포 과정과 같이 개발용 파일은 뺀다.
Get-ChildItem $publish -Recurse -Include *.pdb, *.lib, *ffmpeg*.dll | Remove-Item -Force
Copy-Item "$publish\*" $app -Recurse -Force
# 번역 파일은 빌드 결과에 빠질 수 있어 직접 넣는다.
New-Item -ItemType Directory -Force "$app\User\I18n" | Out-Null
Copy-Item overlay\BetterGenshinImpact\User\I18n\*.json "$app\User\I18n" -Force
Remove-Item $publish -Recurse -Force
Remove-UnusedFiles $app

# 설정 파일은 zip에 넣지 않는다. 이미 쓰는 폴더에 덮어써도 개인 설정이 유지되게 하기 위해서다.
# 대신 처음 한 번 실행할 설정 cmd를 넣는다.
$config = Join-Path $app 'User\config.json'
if (Test-Path $config) { Remove-Item $config -Force }
Copy-Item "$PSScriptRoot\ko-setup.ps1" $app -Force
$setup = @(
    '@echo off'
    'powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0ko-setup.ps1"'
    'echo.'
    'pause'
)
[IO.File]::WriteAllLines((Join-Path (Resolve-Path $app) '한국어로_설정.cmd'), [string[]]$setup, [Text.Encoding]::ASCII)

# 업데이트 프로그램은 원본(중국어판)을 덮어쓰므로 배포하지 않는다. 파일이 없으면 프로그램이 안내 창만 띄운다.
Remove-Item "$app\BetterGI.update.exe" -Force -ErrorAction SilentlyContinue
# 확인한 버전의 스크립트를 받는 도구. 스크립트 파일 자체는 라이선스 표시가 없어 넣지 않는다.
Copy-Item "$PSScriptRoot\ko-fetch-scripts.ps1", scripts-upstream.json $app -Force
# 기본 그룹은 User 밖에 둔다. 갱신할 때 쓰던 그룹을 덮어쓰지 않고, 받는 도구가 그룹이 없을 때만 넣는다.
Copy-Item "$PSScriptRoot\starter-groups" $app -Recurse -Force
$fetch = @(
    '@echo off'
    'powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0ko-fetch-scripts.ps1"'
    'echo.'
    'pause'
)
[IO.File]::WriteAllLines((Join-Path (Resolve-Path $app) '스크립트_받기.cmd'), [string[]]$fetch, [Text.Encoding]::ASCII)
# 갱신한 사용자가 원할 때만 작업 그룹을 새 기본 그룹으로 바꾼다.
$reset = $fetch -replace 'ko-fetch-scripts.ps1"$', 'ko-fetch-scripts.ps1" -ResetGroups -Ask'
[IO.File]::WriteAllLines((Join-Path (Resolve-Path $app) '작업그룹_새로_만들기.cmd'), [string[]]$reset, [Text.Encoding]::ASCII)
# 지도 편집기는 라이선스 표시가 없어 배포하지 않는다.
Remove-Item "$app\Assets\Map\Editor" -Recurse -Force -ErrorAction SilentlyContinue
# GPL-3.0: 라이선스 전문, 수정판 표시, 소스 위치를 함께 배포한다.
$release = "$version-ko"
# 홈의 새 버전 확인이 GitHub의 main과 비교할 커밋. 저장소 없이 만들면 적지 않는다.
$commit = if (Get-Command git -ErrorAction SilentlyContinue) { git -C $Root rev-parse HEAD 2>$null }
if ($commit) {
    $info = @{ commit = "$commit"; date = (git -C $Root show -s --format=%cs HEAD) } | ConvertTo-Json -Compress
    [IO.File]::WriteAllText((Join-Path (Resolve-Path $app) 'korean-version.json'), $info, (New-Object Text.UTF8Encoding($false)))
}
Copy-Item LICENSE $app -Force
# GPL-3.0: 수정분 소스를 함께 담는다(원본 소스는 태그 주소로 안내한다).
$mine = Join-Path $app '한국어판_소스'
New-Item -ItemType Directory -Force $mine | Out-Null
Copy-Item overlay, patches, branding, scripts $mine -Recurse -Force
Copy-Item upstream.json, scripts-upstream.json $mine -Force
Get-ChildItem $mine -Recurse -Directory -Filter __pycache__ | Remove-Item -Recurse -Force
$notice = @(
    "BetterGI 한국어판 $release"
    ''
    '처음이라면 BetterGI.exe를 켜기 전에 순서대로 하세요.'
    '  1. 한국어로_설정.cmd 실행'
    '  2. 스크립트_받기.cmd 실행(끝에 게임에 만들 파티 이름이 나옵니다)'
    '  3. 원신을 1920x1080 창 모드, HDR 끄기로 두고 파티 만들기'
    '  4. BetterGI.exe 실행'
    '자세한 안내: https://github.com/yimsemin/bettergi-ko/blob/main/docs/guide.md'
    ''
    '쓰던 폴더를 갱신할 때는 BetterGI를 끄고 User 폴더를 복사해 둔 뒤 덮어쓰고, 스크립트_받기.cmd를 실행하세요.'
    '  작업 그룹은 그대로 남습니다. 모두 지우고 새 기본 그룹으로 바꾸려면 작업그룹_새로_만들기.cmd를 실행하세요.'
    '  https://github.com/yimsemin/bettergi-ko/blob/main/docs/build.md'
    ''
    "BetterGI $version 을 수정한 비공식 판입니다. 라이선스는 GPL-3.0(LICENSE)입니다."
    "이 판에서 수정한 소스: 한국어판_소스 폴더"
    "원본 소스: https://github.com/babalae/better-genshin-impact/tree/$version"
    '스크립트 저장소 화면 소스: https://github.com/zaodonganqi/bettergi-script-web'
)
[IO.File]::WriteAllLines((Join-Path (Resolve-Path $app) '한국어판_안내.txt'), [string[]]$notice, (New-Object Text.UTF8Encoding($true)))

$zip = "dist\BetterGI_v$release.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory((Resolve-Path $app).Path, (Join-Path $PWD $zip), 'Optimal', $false, [Text.Encoding]::UTF8)
Remove-Item $work -Recurse -Force
"완성: $((Resolve-Path $zip).Path)"
