# Authenticode signing for XingYeJiLabel.exe
# ============================================================
# Usage scenarios:
#   1. PFX file mode:
#        powershell -ExecutionPolicy Bypass -File sign.ps1 -PfxPath "mycert.pfx" -PfxPassword "xxx"
#   2. Cert store / Certum SimplySign virtual smartcard mode:
#        powershell -ExecutionPolicy Bypass -File sign.ps1 -Thumbprint "<SHA1 thumbprint>"
#
# Optional build.ps1 integration (only signs when configured):
#        $env:XINGYEJI_SIGN_THUMBPRINT = "<thumbprint>"   # mode 2
#   or   $env:XINGYEJI_SIGN_PFX          = "path\to.pfx"
#        $env:XINGYEJI_SIGN_PFX_PASS     = "<password>"
#
# Notes:
#   - Since 2023-06 all code signing certs are hardware/cloud backed
#     (USB token or cloud HSM, e.g. Certum SimplySign virtual smartcard).
#     PFX file mode only works for legacy file-based certs.
#   - Timestamp server makes the signature valid after cert expiry.
#   - Verify: signtool verify /pa /all XingYeJiLabel.exe
# ============================================================
param(
  [string]$Target = "",
  [string]$PfxPath = "",
  [string]$PfxPassword = "",
  [string]$Thumbprint = "",
  [string]$TimestampUrl = "http://timestamp.digicert.com"
)

$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
if (-not $Target) { $Target = Join-Path $here 'XingYeJiLabel.exe' }
if (-not (Test-Path $Target)) { throw "target not found: $Target" }

# fallback to env vars when params omitted (build.ps1 hook path)
if (-not $Thumbprint -and $env:XINGYEJI_SIGN_THUMBPRINT) { $Thumbprint = $env:XINGYEJI_SIGN_THUMBPRINT }
if (-not $PfxPath -and $env:XINGYEJI_SIGN_PFX)           { $PfxPath = $env:XINGYEJI_SIGN_PFX }
if (-not $PfxPassword -and $env:XINGYEJI_SIGN_PFX_PASS)  { $PfxPassword = $env:XINGYEJI_SIGN_PFX_PASS }

if (-not $Thumbprint -and -not $PfxPath) {
  Write-Host "SKIP: no signing config (set -Thumbprint or -PfxPath, or XINGYEJI_SIGN_* env vars)"
  exit 0
}

# locate signtool (Windows SDK)
$signtool = $null
$kits = Get-ChildItem 'C:\Program Files (x86)\Windows Kits\10\bin' -Directory -ErrorAction SilentlyContinue |
  Sort-Object Name -Descending
foreach ($k in $kits) {
  foreach ($arch in @('x64','x86')) {
    $p = Join-Path $k.FullName ("{0}\signtool.exe" -f $arch)
    if (Test-Path $p) { $signtool = $p; break }
  }
  if ($signtool) { break }
}
if (-not $signtool) { $signtool = (Get-Command signtool.exe -ErrorAction SilentlyContinue).Source }
if (-not $signtool) { throw 'signtool.exe not found: install Windows SDK, or put signtool on PATH' }

Write-Host "signtool : $signtool"
Write-Host "target   : $Target"
Write-Host "timestamp: $TimestampUrl"

if ($Thumbprint) {
  # store / smartcard mode (Certum SimplySign: cert shows up in user cert store once client is running)
  & $signtool sign /fd SHA256 /tr $TimestampUrl /td SHA256 /sha1 $Thumbprint $Target
} else {
  # legacy PFX file mode
  if (-not (Test-Path $PfxPath)) { throw "pfx not found: $PfxPath" }
  & $signtool sign /fd SHA256 /tr $TimestampUrl /td SHA256 /f $PfxPath /p $PfxPassword $Target
}
if ($LASTEXITCODE -ne 0) { throw "signing failed, signtool exit code $LASTEXITCODE" }

# verify signature chain + timestamp
& $signtool verify /pa /all $Target
if ($LASTEXITCODE -ne 0) { throw "signature verification failed" }

Write-Host "SIGNED OK -> $Target"
