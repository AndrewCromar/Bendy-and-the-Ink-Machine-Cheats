# Bendy Cheats installer: puts the mod into Bendy and the Ink Machine's folder, and BepInEx 6 (IL2CPP), the mod
# loader it needs, if the game does not have it yet (another mod, such as the VR mod, may have brought it already).
param([string]$GameDir = "", [switch]$Uninstall)
$ErrorActionPreference = "Stop"
$payload = Join-Path $PSScriptRoot "payload"
$exeName = "Bendy and the Ink Machine.exe"

function Find-Game {
    $roots = @()
    foreach ($key in "HKCU:\Software\Valve\Steam", "HKLM:\SOFTWARE\WOW6432Node\Valve\Steam") {
        try {
            $p = (Get-ItemProperty $key -ErrorAction Stop)
            if ($p.SteamPath) { $roots += $p.SteamPath }
            if ($p.InstallPath) { $roots += $p.InstallPath }
        } catch { }
    }
    $libs = @()
    foreach ($r in ($roots | Select-Object -Unique)) {
        $libs += $r
        $vdf = Join-Path $r "steamapps\libraryfolders.vdf"
        if (Test-Path $vdf) {
            foreach ($m in [regex]::Matches((Get-Content $vdf -Raw), '"path"\s+"([^"]+)"')) { $libs += $m.Groups[1].Value -replace '\\\\', '\' }
        }
    }
    foreach ($l in ($libs | Select-Object -Unique)) {
        $d = Join-Path $l "steamapps\common\Bendy and the Ink Machine"
        if (Test-Path (Join-Path $d $exeName)) { return (Resolve-Path $d).Path }
    }
    return $null
}

if (-not $GameDir) { $GameDir = Find-Game }
if (-not $GameDir -or -not (Test-Path (Join-Path $GameDir $exeName))) {
    Write-Host "Couldn't find Bendy and the Ink Machine through Steam."
    $GameDir = (Read-Host "Paste the game's folder (the one with '$exeName')").Trim('"', ' ')
    if (-not (Test-Path (Join-Path $GameDir $exeName))) { Write-Host "That folder doesn't have $exeName. Nothing was changed."; exit 1 }
}
Write-Host "Game folder: $GameDir"

if (Get-Process -Name "Bendy and the Ink Machine" -ErrorAction SilentlyContinue) {
    Write-Host "The game is running. Close it and run this again."; exit 1
}

if ($Uninstall) {
    # Only the cheat mod goes. BepInEx stays: other mods (the VR mod) may be using it.
    foreach ($item in "BepInEx\plugins\BendyCheats", "BepInEx\config\andrewcromar.bendycheats.cfg") {
        $p = Join-Path $GameDir $item
        if (Test-Path $p) { Remove-Item $p -Recurse -Force; Write-Host "Removed $item" }
    }
    Write-Host "Bendy Cheats is uninstalled. BepInEx was left in place for your other mods; your saves are not touched."
    exit 0
}

if (Test-Path (Join-Path $GameDir "BepInEx\core")) {
    Write-Host "BepInEx is already in the game folder: adding the mod to it."
    $plugins = Join-Path $GameDir "BepInEx\plugins"
    New-Item -ItemType Directory -Force $plugins | Out-Null
    Copy-Item (Join-Path $payload "BepInEx\plugins\BendyCheats") $plugins -Recurse -Force
} else {
    # The game's own files are never replaced.
    Copy-Item (Join-Path $payload "*") $GameDir -Recurse -Force
    Write-Host "The first launch takes a minute or two longer while BepInEx prepares itself."
}
Write-Host ""
Write-Host "Bendy Cheats is installed. Launch the game from Steam; in a chapter, press C (or X on the left VR controller) for the cheat menu."
