# Builds the distribution archive: exe + short user-facing readme.
# Usage: powershell -ExecutionPolicy Bypass -File pack.ps1

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$version = '1.3.2'
$out = Join-Path $root 'artifacts'
$zip = Join-Path $out "CampaignHelperOverlay-v$version-win-x64.zip"

Write-Host 'publishing...'
dotnet publish (Join-Path $root 'CampaignHelperOverlay.csproj') -c Release -o (Join-Path $root 'dist') -v q | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'publish failed' }

New-Item -ItemType Directory -Force -Path $out | Out-Null
if (Test-Path $zip) { Remove-Item $zip -Force }

$staging = Join-Path $out 'staging'
if (Test-Path $staging) { Remove-Item $staging -Recurse -Force }
New-Item -ItemType Directory -Path $staging | Out-Null

Copy-Item (Join-Path $root 'dist\CampaignHelperOverlay.exe') $staging
Copy-Item (Join-Path $root 'pack\README.txt') $staging

Compress-Archive -Path (Join-Path $staging '*') -DestinationPath $zip -CompressionLevel Optimal
Remove-Item $staging -Recurse -Force

Write-Host "ready: $zip"
Get-Item $zip | Select-Object Name, @{n = 'MB'; e = { [math]::Round($_.Length / 1MB, 1) } } | Format-Table -AutoSize
