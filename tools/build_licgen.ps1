# 编译 LicenseGen.exe（发码工具，不随程序分发）
$ErrorActionPreference='Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$candidates = @(
  "$env:WINDIR\Microsoft.NET\Framework\v3.5\csc.exe",
  "$env:WINDIR\Microsoft.NET\Framework64\v3.5\csc.exe",
  "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe",
  "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
)
$csc = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $csc) { throw '找不到 csc.exe' }
& $csc /nologo /target:exe /platform:anycpu /out:"$here\LicenseGen.exe" "$here\LicenseGen.cs" /r:System.dll
if ($LASTEXITCODE -ne 0) { throw 'LicenseGen 编译失败' }
Write-Host "LICGEN OK -> $here\LicenseGen.exe"
