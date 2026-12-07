param(
    [Parameter(Mandatory = $true)]
    [string]$GameDir
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$out = Join-Path $root 'dist\bin'
New-Item -ItemType Directory -Force -Path $out | Out-Null

Write-Host "Game assemblies: $GameDir" -ForegroundColor Cyan

dotnet build (Join-Path $root 'src\TerraformToolTiers') -c Release -p:GameDir="$GameDir" -o $out
if ($LASTEXITCODE -ne 0) { throw 'TerraformToolTiers build failed' }

dotnet build (Join-Path $root 'src\Patcher') -c Release -o $out
if ($LASTEXITCODE -ne 0) { throw 'Patcher build failed' }

dotnet build (Join-Path $root 'src\PatchTools') -c Release -o $out
if ($LASTEXITCODE -ne 0) { throw 'PatchTools build failed' }

Copy-Item (Join-Path $out 'TerraformToolTiers.dll') (Join-Path $root 'dist\TerraformToolTiers.dll') -Force
Write-Host 'Done: dist\bin' -ForegroundColor Green
