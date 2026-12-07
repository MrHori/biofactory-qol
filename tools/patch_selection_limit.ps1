# Biofactory: bigger Copy / Cut selection, patched locally (no DLL download)
#
# The vanilla game clamps the copy-tool drag box to "int num = 31" (63x63 cells).
# The compiled instruction is "ldc.i4.s 31" = bytes 1F 1F at file offset 0x6A18.
# This script changes the operand to 0x7F (127) -> max 255x255 cells.
#
# Run it in PowerShell (right click -> "Run with PowerShell" or from an admin console).

$ErrorActionPreference = 'Stop'

$Dll          = 'C:\Program Files (x86)\Steam\steamapps\common\Biofactory Playtest\Biofactory_Data\Managed\Biofactory.Tools.dll'
$VanillaHash  = 'B247A27740A53420A381E7D47BB43EB36BDE4B11694191BBDE3E5FFEFD950A93'
$Offset       = 0x6A18
$NewOperand   = 0x7F   # 127

if (-not (Test-Path $Dll)) {
    Write-Host "Game file not found:" -ForegroundColor Red
    Write-Host "  $Dll"
    exit 1
}

$bytes  = [System.IO.File]::ReadAllBytes($Dll)
$hash   = (Get-FileHash -Path $Dll -Algorithm SHA256).Hash
Write-Host "File:    $Dll"
Write-Host "SHA-256: $hash"

if ($bytes[$Offset + 1] -eq $NewOperand) {
    Write-Host "Already patched - nothing to do." -ForegroundColor Yellow
    exit 0
}

if ($hash -ne $VanillaHash) {
    Write-Host ""
    Write-Host "This is not the expected vanilla 0.0.53 file." -ForegroundColor Red
    Write-Host "Expected SHA-256: $VanillaHash"
    Write-Host "Patch aborted, the file was NOT modified."
    exit 2
}

if ($bytes[$Offset] -ne 0x1F -or $bytes[$Offset + 1] -ne 0x1F) {
    Write-Host "Unexpected bytes at the patch offset - aborting." -ForegroundColor Red
    exit 3
}

$backup = "$Dll.bak"
if (-not (Test-Path $backup)) {
    Copy-Item -LiteralPath $Dll -Destination $backup
    Write-Host "Backup:  $backup"
}

$bytes[$Offset + 1] = $NewOperand
[System.IO.File]::WriteAllBytes($Dll, $bytes)

Write-Host ""
Write-Host "Patched: limit 31 -> 127 (max selection 63x63 -> 255x255)" -ForegroundColor Green
Write-Host ("New SHA-256: " + (Get-FileHash -Path $Dll -Algorithm SHA256).Hash)
