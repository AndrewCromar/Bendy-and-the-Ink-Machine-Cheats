Bendy Cheats - cheat menu for Bendy and the Ink Machine (Steam), Linux version.
Works in the normal game and with the VR mod. Needs the Steam (Windows) version of the game, run through Proton.

Install
  1. Close the game.
  2. Open a terminal in this folder and run:   ./install.sh
     (or: bash install.sh). It finds the game in your Steam library and copies the mod in, along with BepInEx 6
     (the mod loader) if the game doesn't have it yet. If it can't find the game, it asks for the game's folder.
  3. Once only, unless the VR mod already had you do it: in Steam, right-click Bendy and the Ink Machine >
     Properties > General, and set Launch Options to
         WINEDLLOVERRIDES="winhttp=n,b" %command%
     Without it, Proton doesn't load BepInEx and the game starts without the mod.
  4. Launch the game from Steam. The first launch with BepInEx takes a minute or two longer.

Use: in a chapter, press C to open the cheat menu. In VR: X on the left controller, then point and pull the trigger.

Update: run install.sh from a newer download. Your cheat settings are kept.
Uninstall: run ./uninstall.sh. It removes only this mod; BepInEx and your saves are not touched.
