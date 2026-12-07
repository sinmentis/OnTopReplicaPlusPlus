# Packs src\BrowserExtension for the Chrome Web Store / Edge Add-ons.
# The stores assign their own extension ID, so the manifest "key" is removed.
param([string]$Output = "dist\WindowRelay_extension.zip")

$ErrorActionPreference = 'Stop'
$src = Join-Path $PSScriptRoot '..\src\BrowserExtension'
$stage = Join-Path ([IO.Path]::GetTempPath()) ("windowrelay-ext-" + [guid]::NewGuid())
Copy-Item $src $stage -Recurse

$manifestPath = Join-Path $stage 'manifest.json'
$manifest = Get-Content $manifestPath -Raw | ConvertFrom-Json
$manifest.PSObject.Properties.Remove('key')
[IO.File]::WriteAllText($manifestPath, ($manifest | ConvertTo-Json -Depth 10))

New-Item -ItemType Directory -Force (Split-Path $Output -Parent) | Out-Null
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $Output -Force
Remove-Item $stage -Recurse -Force
Write-Host "Packed $Output (version $($manifest.version))"
