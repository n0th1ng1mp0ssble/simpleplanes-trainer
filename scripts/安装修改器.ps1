param([string]$GameDir = "D:\steam\steamapps\common\SimplePlanes", [string]$Target = "")
$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent $MyInvocation.MyCommand.Path
if (-not $Target) { $Target = Join-Path $Root "SimplePlanesTrainer" }

Write-Host "== SimplePlanes Trainer installer ==" -ForegroundColor Cyan
Write-Host "game : $GameDir"
Write-Host "copy : $Target"

if (-not (Test-Path "$GameDir\SimplePlanes.exe")) { throw "SimplePlanes.exe not found in $GameDir" }
if (-not (Test-Path $Target)) { New-Item -ItemType Directory -Force -Path $Target | Out-Null }

Write-Host "copying game (hard links where possible)..."
$rc = Start-Process robocopy.exe -ArgumentList @("`"$GameDir`"", "`"$Target`"", "/E", "/NFL", "/NDL", "/NJH", "/NJS", "/NP", "/XX") -Wait -PassThru -NoNewWindow
if ($rc.ExitCode -ge 8) { throw "robocopy failed: $($rc.ExitCode)" }

$bep = Join-Path $Root "downloads\bepinex"
if (-not (Test-Path "$bep\winhttp.dll")) {
    Write-Host "BepInEx package missing; downloading..." -ForegroundColor Yellow
    New-Item -ItemType Directory -Force (Join-Path $Root "downloads") | Out-Null
    Invoke-WebRequest -Uri "https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.6/BepInEx_win_x64_5.4.23.6.zip" -OutFile (Join-Path $Root "downloads\bepinex.zip")
    New-Item -ItemType Directory -Force $bep | Out-Null
    tar.exe -xf (Join-Path $Root "downloads\bepinex.zip") -C $bep
}
Copy-Item "$bep\winhttp.dll" $Target -Force
Copy-Item "$bep\doorstop_config.ini" $Target -Force
Copy-Item "$bep\.doorstop_version" $Target -Force
Copy-Item "$bep\BepInEx" "$Target\BepInEx" -Recurse -Force
New-Item -ItemType Directory -Force "$Target\BepInEx\plugins\SpTrainer" | Out-Null
Copy-Item "$Root\bin\SpTrainer.dll" "$Target\BepInEx\plugins\SpTrainer\SpTrainer.dll" -Force
Copy-Item "$bep\BepInEx\core\0Harmony.dll" "$Target\BepInEx\plugins\SpTrainer\0Harmony.dll" -Force

Write-Host ""
Write-Host "done." -ForegroundColor Green
Write-Host "launch: $Target\SimplePlanes.exe"
Write-Host "menu key: F10"
Write-Host "your Steam install was not modified."
