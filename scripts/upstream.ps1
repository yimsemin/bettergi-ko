# 원본 소스를 받고 내 수정분을 얹는 공통 함수. 다른 스크립트가 `. "$PSScriptRoot\upstream.ps1"`로 불러 쓴다.
# 원본은 .cache 에만 두고 .git 을 지운다. 원격이 없으므로 원본에 보낼 수 없다.
$ErrorActionPreference = 'Stop'
$Root = (Resolve-Path "$PSScriptRoot\..").Path
# 저장소 루트의 packages 를 NuGet 캐시로 쓴다(프로젝트 폴더 밖에 설치하지 않는다).
$env:NUGET_PACKAGES = Join-Path $Root 'packages'

function Invoke-Checked([string]$what, [scriptblock]$command) {
    & $command
    if ($LASTEXITCODE -ne 0) { throw "$what 실패 (종료 코드 $LASTEXITCODE)" }
}

function Get-Upstream { Get-Content "$Root\upstream.json" -Raw -Encoding UTF8 | ConvertFrom-Json }

# upstream.json 의 태그를 받는다. 커밋이 다르면 멈춘다.
function Get-UpstreamSource {
    $pin = Get-Upstream
    $dir = Join-Path $Root ".cache\upstream\$($pin.tag)"
    $marker = Join-Path $dir '.fetched-commit'
    if ((Test-Path $marker) -and (Get-Content $marker) -eq $pin.commit) { return $dir }

    if (Test-Path $dir) { Remove-Item $dir -Recurse -Force }
    Invoke-Checked '원본 받기' { git -c core.autocrlf=false -c advice.detachedHead=false clone --quiet --depth 1 --branch $pin.tag "$($pin.repo).git" $dir }
    $actual = git -C $dir rev-parse HEAD
    if ($actual -ne $pin.commit) { throw "태그 $($pin.tag)의 커밋이 upstream.json과 다릅니다: $actual" }
    Remove-Item "$dir\.git" -Recurse -Force
    Set-Content $marker $pin.commit -Encoding ascii
    return $dir
}

# 프로그램이 쓰지 않는 파일을 배포 폴더에서 뺀다. 원본은 글자 인식에 V6 모델만 쓰고, 한국어판은 V5 한국어 모델을 더 쓴다.
function Remove-UnusedFiles([string]$App) {
    $ocr = Join-Path $App 'Assets\Model\PaddleOCR'
    $unused = @("$ocr\Det\V4", "$ocr\Det\V5", "$ocr\Rec\V4", "$App\DirectML.Debug.dll")
    $unused += @(Get-ChildItem "$ocr\Rec\V5" -Directory -ErrorAction SilentlyContinue | Where-Object Name -notlike 'korean_*' | ForEach-Object FullName)
    $unused += @(Get-ChildItem "$App\Microsoft.Web.WebView2.*.xml" -ErrorAction SilentlyContinue | ForEach-Object FullName)
    foreach ($path in $unused) {
        if (Test-Path $path) { Remove-Item $path -Recurse -Force }
    }
}

# 원본 사본에 overlay 와 patches 를 얹어 .cache\work 를 새로 만든다.
function New-WorkTree {
    $source = Get-UpstreamSource
    $work = Join-Path $Root '.cache\work'
    if (Test-Path $work) { Remove-Item $work -Recurse -Force }
    robocopy $source $work /E /NFL /NDL /NJH /NJS /NP | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "원본 복사 실패 (robocopy $LASTEXITCODE)" }
    robocopy "$Root\overlay" $work /E /NFL /NDL /NJH /NJS /NP | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "overlay 복사 실패 (robocopy $LASTEXITCODE)" }
    # 앱 아이콘은 이진 파일이라 patch 로 바꿀 수 없어 원본 그림 자리에 덮어쓴다.
    Copy-Item "$Root\branding\logo.png", "$Root\branding\logo.ico" "$work\BetterGenshinImpact\Resources\Images" -Force

    # 상위 저장소를 찾지 못하게 해 git apply 가 일반 patch 도구로 동작하게 한다.
    $env:GIT_CEILING_DIRECTORIES = Join-Path $Root '.cache'
    try {
        Push-Location $work
        Get-ChildItem "$Root\patches\*.patch" | Sort-Object Name | ForEach-Object {
            $patch = $_.FullName
            Invoke-Checked "patch 적용($($_.Name))" { git apply --ignore-whitespace $patch }
        }
    } finally {
        Pop-Location
        Remove-Item Env:GIT_CEILING_DIRECTORIES
    }
    # patch 가 조용히 건너뛰어지지 않았는지 확인한다.
    if (-not (Select-String -Path "$work\BetterGenshinImpact\App.xaml.cs" -Pattern 'KoreanTextPatcher' -Quiet)) {
        throw 'patch 가 반영되지 않았습니다.'
    }
    return $work
}
