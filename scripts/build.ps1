# 컴파일 확인: 원본 + 내 수정분을 .cache\work 에 조립해 Debug 빌드한다. 프로그램은 실행하지 않는다.
. "$PSScriptRoot\upstream.ps1"
$work = New-WorkTree
Invoke-Checked '빌드' { dotnet msbuild "$work\BetterGenshinImpact.sln" -restore -p:Configuration=Debug -nologo -tl:off -clp:ErrorsOnly }
'빌드 성공'
