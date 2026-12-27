#!/bin/bash
# Tools/map.sh   builds the map in Blender and writes Map/export, in three parts at once (about 3 minutes). Then run ./build.sh bake
cd "$(dirname "$0")/../Map"; mkdir -p ../Logs/map; B="$(command -v blender || echo /Applications/Blender.app/Contents/MacOS/Blender)"; rm -rf export   # only ever holds generated files
for i in 0 1 2; do "$B" -b --factory-startup -P build.py -- --export --shard $i/3 > ../Logs/map/$i.log 2>&1 & done; wait
grep -hE "Error|^  File|NO SITE" ../Logs/map/?.log && exit 1; ls export
