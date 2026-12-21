# Bendy Cheats

A cheat menu for **Bendy and the Ink Machine** (Steam). Works in the normal game and with the
[VR mod](https://github.com/Minibattle/Bendy-and-the-Ink-Machine-VR).

Press **C** in a chapter to open it. In VR: **X** on the left controller, then point and pull the trigger.

![The cheat menu](docs/menu.png)

## Install

Get a download from the [Releases](https://github.com/AndrewCromar/Bendy-Cheats/releases) page:

- **Windows Installer**: unzip, double-click `Install.cmd`.
- **Linux Installer** (Steam with Proton): unzip, run `./install.sh`, and set the launch option it shows you.
- **Mod Only**: for a game that already has BepInEx 6 (IL2CPP), for example from the VR mod. Copy the `BepInEx`
  folder from the zip into the game's folder.

The installers find the game through Steam and add BepInEx (the mod loader) if the game doesn't have it yet.
To uninstall, run `Uninstall.cmd` or `./uninstall.sh`; only this mod is removed.

## Features

- One menu for the normal game and VR.
- Fly and no clip, with your own walk, run and jump speeds.
- Invincibility, one-hit kills, infinite ammo.
- Any weapon in any chapter.
- Spawn any character anywhere, or freeze, kill and summon the ones around you.
- Load any chapter or the archives.
- Full bright, no fog, and markers that show enemies and collectibles through walls.

Every cheat, what it does and what its options are: [docs/cheats.md](docs/cheats.md).

## Contribute

Found a bug or want a cheat added? Open an [issue](https://github.com/AndrewCromar/Bendy-Cheats/issues) and say
which cheat and what happened. Pull requests are welcome. To build: `dotnet build -c Release
-p:GameDir="/path/to/Bendy and the Ink Machine"` (needs the .NET SDK and the game started once with BepInEx).

## AI Use

- This mod was built with a lot of help from AI. There is absolutely ZERO AI generated art, sounds, assets, or visuals.
- AI (Claude by Anthropic): wrote most of the code. This project is fully open source.
- I designed the mod, picked the features, tested the changes and decided how everything should look, feel, and play.
