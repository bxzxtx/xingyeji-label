$ErrorActionPreference='Stop'
$root='E:\dayin\winforms-app'
$tests=Join-Path $root 'tests'
$name='csc' + '.exe'
$fx='C:\Windows\Microsoft.NET\Framework\v4.0.30319'
$csc=Join-Path $fx $name
if(-not (Test-Path $csc)){ $csc=Join-Path 'C:\Windows\Microsoft.NET\Framework\v3.5' $name }
$refs=@('/r:System.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll')
$files=@('Json.cs','Model.cs','Pinyin.cs','DataStore.cs','Engine.cs','PrintService.cs','WheelNumeric.cs','WheelCombo.cs') | ForEach-Object { Join-Path $root $_ }
$files += Join-Path $tests 'Diag.cs'
$out='/out:' + (Join-Path $tests ('diag' + '.exe'))
& $csc /nologo /target:exe $out $refs $files
if($LASTEXITCODE -ne 0){ throw "diag compile failed $LASTEXITCODE" }
Push-Location $tests
& (Join-Path $tests ('diag' + '.exe'))
Pop-Location
Get-Item (Join-Path $tests 'diag_full.png'),(Join-Path $tests 'diag_crop.png') | Select-Object Name,Length
