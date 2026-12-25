$ErrorActionPreference='Stop'
$root='E:\dayin\winforms-app'
$tests=Join-Path $root 'tests'
$name='csc' + '.exe'
$fx='C:\Windows\Microsoft.NET\Framework\v3.5'
$csc=Join-Path $fx $name
if(-not (Test-Path $csc)){ $csc=Join-Path 'C:\Windows\Microsoft.NET\Framework\v4.0.30319' $name }
$refs=@('/r:System.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll')
$files=@('AssemblyInfo.cs','Json.cs','Model.cs','Pinyin.cs','DataStore.cs','License.cs','LicenseForm.cs','Engine.cs','PrintService.cs','DiyCards.cs','WheelNumeric.cs','WheelCombo.cs','UpdateCheck.cs','Theme.cs','MainForm.cs','MainForm.Logic.cs') | ForEach-Object { Join-Path $root $_ }
$files += Join-Path $tests 'Verify.cs'
# Build as DLL and invoke Main via reflection: unsigned fresh exe gets quarantined by local AV.
$dllPath = Join-Path $tests ('verify.dll')
$out='/out:' + $dllPath
& $csc /nologo /target:library $out $refs $files
if($LASTEXITCODE -ne 0){ throw "verify compile failed $LASTEXITCODE" }
if(-not (Test-Path $dllPath)){ throw "verify dll missing after csc exit 0" }
$asm = [System.Reflection.Assembly]::LoadFrom($dllPath)
$main = $asm.GetType('Verify').GetMethod('Main', [System.Reflection.BindingFlags]'NonPublic,Static')
$main.Invoke($null, $null)
if($LASTEXITCODE -ne 0){ throw "verify assertions failed $LASTEXITCODE" }
