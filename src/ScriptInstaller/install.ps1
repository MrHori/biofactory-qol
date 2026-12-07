param(
    [string]$GameDir
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path

function Find-Game {
    $candidates = @()
    try {
        $steam = (Get-ItemProperty 'HKCU:\Software\Valve\Steam' -ErrorAction SilentlyContinue).SteamPath
        if ($steam) {
            $candidates += (Join-Path $steam 'steamapps\common\Biofactory Playtest')
            $vdf = Join-Path $steam 'steamapps\libraryfolders.vdf'
            if (Test-Path $vdf) {
                foreach ($line in Get-Content $vdf) {
                    if ($line -match '"path"\s+"(.+?)"') {
                        $candidates += (Join-Path ($matches[1] -replace '\\\\', '\') 'steamapps\common\Biofactory Playtest')
                    }
                }
            }
        }
    } catch { }

    foreach ($drive in 'C', 'D', 'E', 'F') {
        $candidates += "${drive}:\Program Files (x86)\Steam\steamapps\common\Biofactory Playtest"
        $candidates += "${drive}:\SteamLibrary\steamapps\common\Biofactory Playtest"
        $candidates += "${drive}:\Steam\steamapps\common\Biofactory Playtest"
        $candidates += "${drive}:\Games\Steam\steamapps\common\Biofactory Playtest"
    }

    foreach ($c in ($candidates | Select-Object -Unique)) {
        if (Test-Path (Join-Path $c 'Biofactory.exe')) { return $c }
    }
    return $null
}

function Test-Writable($path) {
    try {
        $fs = [System.IO.File]::Open($path, 'Open', 'Write', 'ReadWrite')
        $fs.Close()
        return $true
    } catch { return $false }
}

Write-Host "=== Biofactory QoL installer (script) ===" -ForegroundColor Cyan
Write-Host ""

if (-not $GameDir) { $GameDir = Find-Game }
while (-not $GameDir -or -not (Test-Path $GameDir)) {
    Write-Host "Игра не найдена."
    $GameDir = (Read-Host "Вставь путь к папке Biofactory Playtest").Trim('"')
}

$managed = Join-Path $GameDir 'Biofactory_Data\Managed'
if (-not (Test-Path (Join-Path $managed 'Biofactory.Data.dll'))) {
    Write-Host "В этой папке нет Biofactory.Data.dll — проверь путь." -ForegroundColor Red
    exit 1
}

# self-elevate when the Steam folder is not writable
$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin -and -not (Test-Writable (Join-Path $managed 'Biofactory.Data.dll'))) {
    Write-Host "Нужны права администратора — запрашиваю..." -ForegroundColor Yellow
    Start-Process -FilePath 'powershell.exe' -Verb RunAs -ArgumentList @(
        '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$PSCommandPath`"", '-GameDir', "`"$GameDir`""
    )
    exit
}

Write-Host "Игра: $GameDir"
Write-Host ""

# load the IL patcher (bytes, so no CAS / zone issues)
$bin = Join-Path $root 'bin'
try {
    [void][System.Reflection.Assembly]::Load([System.IO.File]::ReadAllBytes((Join-Path $bin 'Mono.Cecil.dll')))
    $core = [System.Reflection.Assembly]::Load([System.IO.File]::ReadAllBytes((Join-Path $bin 'PatchCore.dll')))
} catch {
    Write-Host "Не удалось загрузить патчер: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}

Write-Host "[1/3] Патчу DLL игры..." -ForegroundColor Cyan
try {
    $invokeArgs = New-Object 'object[]' 1; $invokeArgs[0] = [string]$managed; $result = [string]$core.GetType('PatchCore').GetMethod('PatchAll').Invoke($null, $invokeArgs)
    foreach ($line in ($result -split "`r?`n")) { Write-Host "      $line" }
} catch {
    $msg = $_.Exception.InnerException
    if ($msg) { $msg = $msg.Message }
    Write-Host "Ошибка патча: $msg" -ForegroundColor Red
    exit 1
}

Write-Host "[2/3] Ставлю TerraformToolTiers.dll..." -ForegroundColor Cyan
Copy-Item (Join-Path $root 'mod\TerraformToolTiers.dll') $managed -Force

Write-Host "[3/3] Ставлю курсор..." -ForegroundColor Cyan
$persistent = Join-Path $env:USERPROFILE 'AppData\LocalLow\Bioreactor Studios\Biofactory'
New-Item -ItemType Directory -Force -Path $persistent | Out-Null
Copy-Item (Join-Path $root 'mod\cursor.png') $persistent -Force

Write-Host ""
Write-Host "Готово. Запускай игру через Steam." -ForegroundColor Green
Write-Host "Откат: удалить TerraformToolTiers.dll и восстановить *.vanilla.bak,"
Write-Host "либо Steam -> Проверить целостность файлов игры."
