#!/usr/bin/env bash
# Bendy Cheats installer for Linux (Steam with Proton): puts the mod into Bendy and the Ink Machine's folder, and
# BepInEx 6 (IL2CPP), the mod loader it needs, if the game does not have it yet (another mod, such as the VR mod,
# may have brought it already). Usage: ./install.sh [game folder]   or   ./install.sh --uninstall [game folder]
set -euo pipefail

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
payload="$here/files/payload"
exe="Bendy and the Ink Machine.exe"
launch='WINEDLLOVERRIDES="winhttp=n,b" %command%'

uninstall=0
game=""
for a in "$@"; do
    case "$a" in
        --uninstall|-u) uninstall=1 ;;
        *) game="$a" ;;
    esac
done

find_game() {
    local roots=(
        "$HOME/.steam/steam"
        "$HOME/.steam/root"
        "$HOME/.local/share/Steam"
        "$HOME/.var/app/com.valvesoftware.Steam/.local/share/Steam"
        "$HOME/snap/steam/common/.local/share/Steam"
    )
    local libs=() r vdf p d
    for r in "${roots[@]}"; do
        [ -d "$r" ] || continue
        libs+=("$r")
        vdf="$r/steamapps/libraryfolders.vdf"
        if [ -f "$vdf" ]; then
            while IFS= read -r p; do libs+=("$p"); done < <(sed -n 's/^[[:space:]]*"path"[[:space:]]*"\(.*\)"[[:space:]]*$/\1/p' "$vdf")
        fi
    done
    for r in "${libs[@]}"; do
        d="$r/steamapps/common/Bendy and the Ink Machine"
        if [ -f "$d/$exe" ]; then (cd "$d" && pwd); return 0; fi
    done
    return 1
}

if [ -z "$game" ]; then game="$(find_game || true)"; fi
if [ -z "$game" ] || [ ! -f "$game/$exe" ]; then
    echo "Couldn't find Bendy and the Ink Machine through Steam."
    read -r -p "Paste the game's folder (the one with '$exe'): " game
    game="${game%\"}"; game="${game#\"}"; game="${game%\'}"; game="${game#\'}"
    if [ ! -f "$game/$exe" ]; then echo "That folder doesn't have $exe. Nothing was changed."; exit 1; fi
fi
echo "Game folder: $game"

if pgrep -f "Bendy and the Ink Machine.exe" >/dev/null 2>&1; then
    echo "The game is running. Close it and run this again."; exit 1
fi

if [ "$uninstall" = 1 ]; then
    # Only the cheat mod goes. BepInEx stays: other mods (the VR mod) may be using it.
    for item in BepInEx/plugins/BendyCheats BepInEx/config/andrewcromar.bendycheats.cfg; do
        if [ -e "$game/$item" ]; then rm -rf "${game:?}/$item"; echo "Removed $item"; fi
    done
    echo "Bendy Cheats is uninstalled. BepInEx was left in place for your other mods; your saves are not touched."
    exit 0
fi

if [ -d "$game/BepInEx/core" ]; then
    echo "BepInEx is already in the game folder: adding the mod to it."
    mkdir -p "$game/BepInEx/plugins"
    cp -rf "$payload/BepInEx/plugins/BendyCheats" "$game/BepInEx/plugins/"
    echo ""
    echo "Bendy Cheats is installed."
else
    # The game's own files are never replaced.
    cp -rf "$payload/." "$game/"
    echo ""
    echo "Bendy Cheats is installed."
    echo ""
    echo "One more step, once: in Steam, right-click Bendy and the Ink Machine > Properties > General, and put this"
    echo "in Launch Options (it lets Proton load BepInEx):"
    echo ""
    echo "    $launch"
    echo ""
    echo "The first launch takes a minute or two longer while BepInEx prepares itself."
fi
echo "Launch the game from Steam; in a chapter, press C (or X on the left VR controller) for the cheat menu."
