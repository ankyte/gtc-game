#!/bin/bash
# Tools/sounds.sh [folder]   cuts ../sounds into Assets/Resources/Audio, with the single effects from ../sounds/effects.  Tools/sounds.sh "" effects   only those,  "" horns   only the horns,  "" songs   only the radio. Drop another song in that folder and run it again to add it to the radio.
cd "$(dirname "$0")"; PY=$(ls /Applications/Blender.app/Contents/Resources/*/python/bin/python3* | head -1); "$PY" -I sounds.py "${1:-$PWD/../../sounds}" "$PWD/../Assets/Resources/Audio" ${2:+"$2"}
