$ErrorActionPreference='Stop'
$src  = 'E:\dayin\winforms-app'
$dist = 'E:\dayin\dist-winforms'
$tests = Join-Path $src 'tests'
$exeName = 'XingYeJiLabel' + '.exe'
$cfgName = 'XingYeJiLabel.exe.config'

# 1) 备份 dist 旧 exe
$exeDist = Join-Path $dist $exeName
if (Test-Path $exeDist) { Copy-Item $exeDist (Join-Path $dist ($exeName + '.bak')) -Force }

# 2) 同步新 exe / config 到 dist（含 -latest 别名）
Copy-Item (Join-Path $src $exeName) $exeDist -Force
Copy-Item (Join-Path $src $exeName) (Join-Path $dist 'XingYeJiLabel-latest.exe') -Force
Copy-Item (Join-Path $src $cfgName) (Join-Path $dist $cfgName) -Force

# 3) 重建绿色 zip
$zip = Join-Path $dist 'XingYeJiLabel-win7-green.zip'
if (Test-Path $zip) { Copy-Item $zip (Join-Path $dist 'XingYeJiLabel-win7-green.zip.bak') -Force }
$stage = Join-Path $tests '_zipstage'
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Path $stage | Out-Null
Copy-Item $exeDist $stage -Force
Copy-Item (Join-Path $dist $cfgName) $stage -Force
Copy-Item (Join-Path $dist 'XingYeJiLabel-data.json') $stage -Force
Copy-Item (Join-Path $dist 'README.md') $stage -Force
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip -Force
Remove-Item $stage -Recurse -Force

# 4) 校验哈希一致
$h1 = (Get-FileHash (Join-Path $src $exeName) -Algorithm MD5).Hash
$h2 = (Get-FileHash $exeDist -Algorithm MD5).Hash
$h3 = (Get-FileHash (Join-Path $dist 'XingYeJiLabel-latest.exe') -Algorithm MD5).Hash
Write-Host ('srcMD5=' + $h1.Substring(0,8) + ' distMD5=' + $h2.Substring(0,8) + ' latestMD5=' + $h3.Substring(0,8))
Write-Host ('zipSize=' + (Get-Item $zip).Length)
