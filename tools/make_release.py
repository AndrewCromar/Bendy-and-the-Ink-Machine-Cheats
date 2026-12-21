#!/usr/bin/env python3
"""
Builds the three downloads into release/ (X.Y.Z is Plugin.Version):

  Bendy Cheats X.Y.Z - Windows Installer.zip   Install.cmd: finds the game, installs the mod (and BepInEx if missing)
  Bendy Cheats X.Y.Z - Linux Installer.zip     install.sh: the same, for Steam with Proton
  Bendy Cheats X.Y.Z - Mod Only.zip            just the mod, for a game that already has BepInEx 6 (IL2CPP)

The installers carry BepInEx as it is installed in the game folder (without the machine-specific parts: interop,
cache, logs, settings) and the mod as last built. Run after `dotnet build -c Release`:

    python3 tools/make_release.py ["/path/to/Bendy and the Ink Machine"]
"""
import os, re, sys, zipfile

repo = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
game = sys.argv[1] if len(sys.argv) > 1 else os.path.expanduser("~/storage/Games/steamapps/common/Bendy and the Ink Machine")
version = re.search(r'Version = "([^"]+)"', open(os.path.join(repo, "src/Plugin.cs")).read()).group(1)
mod = os.path.join(repo, "bin/Release/BendyCheats.dll")
if not os.path.isfile(mod):
    sys.exit("bin/Release/BendyCheats.dll is missing: run `dotnet build -c Release` first.")

# (file on disk, path inside the payload). BepInEx as it sits in the game folder, then the mod.
payload = []
for name in ("winhttp.dll", "doorstop_config.ini", ".doorstop_version"):
    payload.append((os.path.join(game, name), name))
for folder in ("dotnet", "BepInEx/core", "BepInEx/unity-libs"):
    for root, _, files in os.walk(os.path.join(game, folder)):
        for f in files:
            full = os.path.join(root, f)
            payload.append((full, os.path.relpath(full, game)))
for full, _ in payload:
    if not os.path.isfile(full):
        sys.exit(f"{full} is missing: is BepInEx installed in the game folder?")
mod_entry = (mod, "BepInEx/plugins/BendyCheats/BendyCheats.dll")
payload.append(mod_entry)


def make_zip(name, entries, runnable=()):
    """entries: (file on disk, path in the zip). Files in `runnable` are marked executable, for Linux."""
    out = os.path.join(repo, "release", name)
    os.makedirs(os.path.dirname(out), exist_ok=True)
    with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as z:
        for full, inside in entries:
            info = zipfile.ZipInfo.from_file(full, inside)
            info.compress_type = zipfile.ZIP_DEFLATED
            info.external_attr = (0o100755 if inside in runnable else 0o100644) << 16
            with open(full, "rb") as f:
                z.writestr(info, f.read())
    print(f"{out}  ({os.path.getsize(out) / 1e6:.1f} MB)")


inst = os.path.join(repo, "installer")
top = "Bendy Cheats"
make_zip(f"Bendy Cheats {version} - Windows Installer.zip",
         [(os.path.join(inst, "windows", f), f"{top}/{f}") for f in ("Install.cmd", "Uninstall.cmd", "README.txt")]
         + [(os.path.join(inst, "windows/install.ps1"), f"{top}/files/install.ps1")]
         + [(full, f"{top}/files/payload/{inside}") for full, inside in payload])
make_zip(f"Bendy Cheats {version} - Linux Installer.zip",
         [(os.path.join(inst, "linux", f), f"{top}/{f}") for f in ("install.sh", "uninstall.sh", "README.txt")]
         + [(full, f"{top}/files/payload/{inside}") for full, inside in payload],
         runnable=(f"{top}/install.sh", f"{top}/uninstall.sh"))
make_zip(f"Bendy Cheats {version} - Mod Only.zip",
         [(os.path.join(inst, "manual/README.txt"), "README.txt"), mod_entry])
