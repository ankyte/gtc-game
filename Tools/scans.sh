#!/bin/bash
# Tools/scans.sh   ground, plaster and clouds from the photo scans in Map/photos/scans. Run it after Tools/map.sh, then ./build.sh bake
cd "$(dirname "$0")/../Map"; "$(command -v blender || echo /Applications/Blender.app/Contents/MacOS/Blender)" -b --factory-startup -P scans.py 2>&1 | grep -E "^ground|^clouds|Error|line"
