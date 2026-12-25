# 编译原生 WinForms 标签打印程序（无需 VS，Win7 SP1 自带 .NET 3.5 即可运行）
# 优先使用 .NET 3.5 的 csc（C# 3.0），找不到时退回 .NET 4.0。
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$out = Join-Path $here 'XingYeJiLabel.exe'
$config = Join-Path $here 'XingYeJiLabel.exe.config'

$candidates = @(
  'C:\Windows\Microsoft.NET\Framework\v3.5\csc.exe',
  'C:\Windows\Microsoft.NET\Framework64\v3.5\csc.exe',
  'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe',
  'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
)
$csc = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $csc) { throw '找不到 csc.exe：请先安装 .NET Framework 3.5' }

$files = @(
  (Join-Path $here 'AssemblyInfo.cs'),
  (Join-Path $here 'Json.cs'),
  (Join-Path $here 'Model.cs'),
  (Join-Path $here 'Pinyin.cs'),
  (Join-Path $here 'DataStore.cs'),
  (Join-Path $here 'License.cs'),
  (Join-Path $here 'LicenseForm.cs'),
  (Join-Path $here 'Engine.cs'),
  (Join-Path $here 'PrintService.cs'),
  (Join-Path $here 'DiyCards.cs'),
  (Join-Path $here 'MainForm.cs'),
  (Join-Path $here 'MainForm.Logic.cs'),
  (Join-Path $here 'WheelNumeric.cs'),
  (Join-Path $here 'WheelCombo.cs'),
  (Join-Path $here 'UpdateCheck.cs'),
  (Join-Path $here 'Theme.cs'),
  (Join-Path $here 'Program.cs')
)

$refs = @(
  '/r:System.dll',
  '/r:System.Drawing.dll',
  '/r:System.Windows.Forms.dll'
)

& $csc /nologo /target:winexe "/out:$out" "/win32icon:$(Join-Path $here 'app.ico')" $refs $files
if ($LASTEXITCODE -ne 0) { throw "编译失败，csc 退出码 $LASTEXITCODE" }

$configText = @'
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <startup>
    <supportedRuntime version="v4.0" sku=".NETFramework,Version=v4.0" />
    <supportedRuntime version="v2.0.50727" />
  </startup>
</configuration>
'@
[System.IO.File]::WriteAllText($config, $configText, (New-Object System.Text.UTF8Encoding($false)))

Write-Host "OK -> $out (via $csc)"
Write-Host "数据文件：$here\XingYeJiLabel-data.json"

# --- optional Authenticode signing hook (only when XINGYEJI_SIGN_* env vars are set) ---
# set XINGYEJI_SIGN_THUMBPRINT (store/smartcard mode) or XINGYEJI_SIGN_PFX + XINGYEJI_SIGN_PFX_PASS
# before running build.ps1 to get a signed exe; otherwise the build stays unsigned.
Write-Host "--- signing hook ---"
powershell -ExecutionPolicy Bypass -File (Join-Path $here 'sign.ps1')
if ($LASTEXITCODE -ne 0) { throw "signing hook failed, exit code $LASTEXITCODE" }
