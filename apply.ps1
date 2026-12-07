param(
    [string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Biofactory Playtest'
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$managed = Join-Path $GameDir 'Biofactory_Data\Managed'
$bin = Join-Path $root 'dist\bin'
$persistent = Join-Path $env:USERPROFILE 'AppData\LocalLow\Bioreactor Studios\Biofactory'

if (-not (Test-Path $managed)) { throw "Game folder not found: $managed" }
if (-not (Test-Path (Join-Path $bin 'Patcher.exe'))) { throw 'Run .\build.ps1 first' }

function Backup-File([string]$path) {
    $bak = "$path.vanilla.bak"
    if (-not (Test-Path $bak)) { Copy-Item -LiteralPath $path -Destination $bak -Force }
}

Write-Host 'Backing up vanilla DLLs...' -ForegroundColor Cyan
Backup-File (Join-Path $managed 'Biofactory.Data.dll')
Backup-File (Join-Path $managed 'Biofactory.Tools.dll')

Write-Host 'Patching Biofactory.Data.dll (mod loader)...' -ForegroundColor Cyan
& (Join-Path $bin 'Patcher.exe') (Join-Path $managed 'Biofactory.Data.dll') (Join-Path $managed 'Biofactory.Data.dll')
if ($LASTEXITCODE -ne 0) { throw 'Data patcher failed (is this the vanilla 0.0.53 DLL?)' }

Write-Host 'Patching Biofactory.Tools.dll (selection limit)...' -ForegroundColor Cyan
& (Join-Path $bin 'PatchTools.exe') (Join-Path $managed 'Biofactory.Tools.dll') (Join-Path $managed 'Biofactory.Tools.dll') 255
if ($LASTEXITCODE -ne 0) { throw 'Tools patcher failed' }

Write-Host 'Installing mod files...' -ForegroundColor Cyan
Copy-Item (Join-Path $root 'dist\TerraformToolTiers.dll') $managed -Force
New-Item -ItemType Directory -Force -Path $persistent | Out-Null
Copy-Item (Join-Path $root 'dist\cursor.png') $persistent -Force

Write-Host 'Installed. Launch the game via Steam.' -ForegroundColor Green
Write-Host "Rollback: restore *.vanilla.bak files or verify integrity in Steam."
