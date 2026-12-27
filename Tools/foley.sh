#!/bin/bash
# Tools/foley.sh   cuts ../sounds/realism into Assets/Resources/Audio
cd "$(dirname "$0")"; PY=$(ls /Applications/Blender.app/Contents/Resources/*/python/bin/python3* | head -1); "$PY" -I foley.py "$PWD/../../sounds/realism" "$PWD/../Assets/Resources/Audio"
