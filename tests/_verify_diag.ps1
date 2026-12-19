$root='E:\dayin\winforms-app'
$tests=Join-Path $root 'tests'
$name='csc' + '.exe'
$fx='C:\Windows\Microsoft.NET\Framework\v3.5'
$csc=Join-Path $fx $name
if(-not (Test-Path $csc)){ $csc=Join-Path 'C:\Windows\Microsoft.NET\Framework\v4.0.30319' $name }
$refs=@('/r:System.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll')
$files=@('AssemblyInfo.cs','Json.cs','Model.cs','Pinyin.cs','DataStore.cs','Engine.cs','PrintService.cs','WheelNumeric.cs','WheelCombo.cs','UpdateCheck.cs','MainForm.cs','MainForm.Logic.cs') | ForEach-Object { Join-Path $root $_ }
$files += Join-Path $tests 'Verify.cs'
$out='/out:' + (Join-Path $tests ('verify' + '.exe'))
$log = & $csc /nologo /target:exe $out $refs $files 2>&1
$log | Out-File -Encoding utf8 (Join-Path $tests 'csc_err.txt')
Write-Output ('CSC EXIT=' + $LASTEXITCODE)
Get-Content (Join-Path $tests 'csc_err.txt') -Encoding UTF8 | Select-Object -First 15
