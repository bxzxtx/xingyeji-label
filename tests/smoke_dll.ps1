$ErrorActionPreference='Stop'
# Compile to DLL and invoke via reflection: unsigned fresh exe gets quarantined by local AV.
$here = 'E:\dayin\winforms-app\tests'
$root = 'E:\dayin\winforms-app'
$csc = 'C:\Windows\Microsoft.NET\Framework\v3.5\csc.exe'
if (-not (Test-Path $csc)) { $csc = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe' }
$refs = @('/r:System.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll')
$engineFiles = @('Json.cs', 'Model.cs', 'Pinyin.cs', 'DataStore.cs', 'Engine.cs', 'PrintService.cs') |
  ForEach-Object { Join-Path $root $_ }

$smokeDll = Join-Path $here 'sc1.dll'
$uiFiles = $engineFiles + @(
  (Join-Path $root 'MainForm.cs'),
  (Join-Path $root 'MainForm.Logic.cs'),
  (Join-Path $root 'WheelNumeric.cs'),
  (Join-Path $root 'WheelCombo.cs'),
  (Join-Path $root 'UpdateCheck.cs'),
  (Join-Path $root 'Theme.cs')
)
$log1 = & $csc /nologo /target:library ("/out:$smokeDll") $refs ($uiFiles + @((Join-Path $here 'Smoke.cs'))) 2>&1
$log1 | Out-File -Encoding utf8 (Join-Path $here 'csc_smoke_err.txt')
if ($LASTEXITCODE -ne 0 -or -not (Test-Path $smokeDll)) { $log1 | Select-Object -First 10; throw 'smoke compile failed' }
$asm = [System.Reflection.Assembly]::LoadFrom($smokeDll)
$asm.GetType('Smoke').GetMethod('Main', [System.Reflection.BindingFlags]'NonPublic,Static').Invoke($null, $null)

$uiFiles = $engineFiles + @(
  (Join-Path $root 'MainForm.cs'),
  (Join-Path $root 'MainForm.Logic.cs'),
  (Join-Path $root 'WheelNumeric.cs'),
  (Join-Path $root 'WheelCombo.cs'),
  (Join-Path $root 'UpdateCheck.cs'),
  (Join-Path $root 'Theme.cs'),
  (Join-Path $here 'SmokeUi.cs')
)
$uiDll = Join-Path $here 'smokeui.dll'
& $csc /nologo /target:library ("/out:$uiDll") $refs $uiFiles
if ($LASTEXITCODE -ne 0) { throw 'smokeui 编译失败' }
$asm2 = [System.Reflection.Assembly]::LoadFrom($uiDll)
$asm2.GetType('SmokeUi').GetMethod('Main', [System.Reflection.BindingFlags]'NonPublic,Static').Invoke($null, $null)
Write-Host 'SMOKE DLL ALL OK'
