#!/usr/bin/env bash
# Removes Bendy Cheats from Bendy and the Ink Machine's folder. BepInEx and saves are not touched.
exec "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/install.sh" --uninstall "$@"
