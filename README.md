# Bendy Cheats

A cheat menu for **Bendy and the Ink Machine** (Steam). Works in the normal game and with the
[VR mod](https://github.com/Minibattle/Bendy-and-the-Ink-Machine-VR).

Press **C** in a chapter to open it. In VR: **X** on the left controller, then point and pull the trigger.

## Install

Get a download from the [Releases](https://github.com/AndrewCromar/Bendy-Cheats/releases) page:

- **Windows Installer**: unzip, double-click `Install.cmd`.
- **Linux Installer** (Steam with Proton): unzip, run `./install.sh`, and set the launch option it shows you.
- **Mod Only**: for a game that already has BepInEx 6 (IL2CPP), for example from the VR mod. Copy the `BepInEx`
  folder from the zip into the game's folder.

The installers find the game through Steam and add BepInEx (the mod loader) if the game doesn't have it yet.
To uninstall, run `Uninstall.cmd` or `./uninstall.sh`; only this mod is removed.

## Cheats

Click a cheat to switch it on. Ones with an arrow have a slider; click the number to type any value you like.

| Column | Cheats |
|---|---|
| Movement | Walk Speed, Run Speed, Jump Power, Infinite Jump, No Slow In Ink, Fly, No Clip, Save Spot, Go To Spot, Go To Save Station |
| Player | Invincible, No Fall Damage, One-Hit Kill, Enemies Ignore You, Infinite Ammo, Heal, Give Weapon, Drop Weapon |
| World | Game Speed, Freeze Enemies, Kill Enemies, Bring Enemies To Me, Summon, Spawn New, Delete Looked-At, Undo Delete, Unlock Doors, Open Doors, Skip Story Step |
| Game | Load Chapter (1 to 5 and the archives), Unlock All Chapters, Unlock Achievements |
| Render | Never Fade Out, Seeing Tool, No Culling, No Fog, No Effects, Full Bright, FOV, Hide HUD, Enemy ESP, Collectible ESP |

A few notes:

- **Give Weapon** has the axe, Gent pipe, tommy gun, plunger, wrench and ink tool in every chapter.
- **Summon** brings a character that is already in the chapter. **Spawn New** makes a fresh copy of any character in
  the game, in any chapter.
- **Load Chapter** starts the chapter from its beginning and replaces the save's progress in that chapter.
- **Unlock Achievements** is permanent on your Steam account. It asks twice.
- **Fly / No Clip** in VR: left stick to move, left trigger up, left grip down.
- If the game did not quit properly, every cheat starts switched off the next time, in case one of them crashed it.

## Build it yourself

Needs the .NET SDK, and the game started once with BepInEx so that `BepInEx/interop` exists.

    dotnet build -c Release -p:GameDir="/path/to/Bendy and the Ink Machine"

This builds `BendyCheats.dll` and copies it into the game. `python3 tools/make_release.py "<game folder>"` then
makes the three downloads in `release/`.

For developers: the running game takes test commands from `BepInEx/config/bendycheats.cmd` and answers in
`BepInEx/LogOutput.log`; the commands are listed at the top of `src/TestDriver.cs`.

The old version (a replaced `Assembly-CSharp.dll`, for the game before it moved to IL2CPP) is at the git tag
`legacy-dll-swap`.
