# 无界面冒烟测试：数据模型 / GDI 引擎 / WinForms 逻辑
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$root = Split-Path -Parent $here
$csc = 'C:\Windows\Microsoft.NET\Framework\v3.5\csc.exe'
if (-not (Test-Path $csc)) { $csc = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe' }
$refs = @('/r:System.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll')

$engineFiles = @('Json.cs', 'Model.cs', 'Pinyin.cs', 'DataStore.cs', 'Engine.cs', 'PrintService.cs') |
  ForEach-Object { Join-Path $root $_ }
& $csc /nologo /target:exe "/out:$here\smoke.exe" $refs ($engineFiles + @((Join-Path $here 'Smoke.cs')))
if ($LASTEXITCODE -ne 0) { throw 'smoke 编译失败' }
& "$here\smoke.exe"

$uiFiles = $engineFiles + @(
  (Join-Path $root 'Theme.cs'),
  (Join-Path $root 'MainForm.cs'),
  (Join-Path $root 'MainForm.Logic.cs'),
  (Join-Path $root 'WheelNumeric.cs'),
  (Join-Path $root 'WheelCombo.cs'),
  (Join-Path $root 'UpdateCheck.cs'),
  (Join-Path $here 'SmokeUi.cs')
)
& $csc /nologo /target:exe "/out:$here\smokeui.exe" $refs $uiFiles
if ($LASTEXITCODE -ne 0) { throw 'smokeui 编译失败' }
& "$here\smokeui.exe"

Remove-Item (Join-Path $here 'smoke.exe'), (Join-Path $here 'smokeui.exe') -ErrorAction SilentlyContinue
Remove-Item (Join-Path $root 'XingYeJiLabel-data.json') -ErrorAction SilentlyContinue
Write-Host 'SMOKE ALL OK'
