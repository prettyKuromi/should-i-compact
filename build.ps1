$ErrorActionPreference='Stop'
$fw="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
Set-Location $PSScriptRoot
& "$fw\csc.exe" /nologo /target:winexe /win32icon:ShouldICompact.ico /optimize+ /out:ShouldICompact.exe /r:System.Web.Extensions.dll *.cs
if ($LASTEXITCODE) { throw 'Compilation failed' }
