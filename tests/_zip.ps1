$ErrorActionPreference='Stop'
$dist = 'E:\dayin\dist-winforms'
$tests = 'E:\dayin\winforms-app\tests'
$zip = Join-Path $dist 'XingYeJiLabel-win7-green.zip'
$stage = Join-Path $tests '_zipstage2'
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Path $stage | Out-Null
Copy-Item (Join-Path $dist 'XingYeJiLabel.exe') $stage -Force
Copy-Item (Join-Path $dist 'XingYeJiLabel.exe.config') $stage -Force
Copy-Item (Join-Path $dist 'README.md') $stage -Force
# 注意：公开下载包不带 XingYeJiLabel-data.json —— 那是本机实时数据（打印历史/队列），
# 首次运行程序会用 AppData.CreateDefault() 自动生成 42 个内置预设 + 日常清单。
Remove-Item $zip -Force
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip -Force
Remove-Item $stage -Recurse -Force
Write-Host 'ZIP REBUILT'
