#!/bin/bash
# ./build.sh          build macOS .app     ./build.sh win     build Windows .exe     ./build.sh bake    re-import Blender export first      ./build.sh hero    re-import player/backpack/parachute
cd "$(dirname "$0")"; U=/Applications/Unity/Hub/Editor/6000.7.1f1/Unity.app/Contents/MacOS/Unity; mkdir -p Logs
[ "$1" = bake ] && { "$U" -batchmode -quit -projectPath "$PWD" -executeMethod GheeTown.EditorTools.WorldBaker.Bake -logFile Logs/bake.log; grep -hE '^BAKE OK|error CS|^[A-Za-z]*Exception' Logs/bake.log | sort -u; grep -q '^BAKE OK' Logs/bake.log || exit 1; }
[ "$1" = hero ] && { "$U" -batchmode -quit -projectPath "$PWD" -executeMethod GheeTown.EditorTools.HeroBaker.Bake -logFile Logs/bake.log; grep -hE '^HERO OK|error CS|^[A-Za-z]*Exception' Logs/bake.log | sort -u; grep -q '^HERO OK' Logs/bake.log || exit 1; }
METHOD=GheeTown.EditorTools.BuildTool.Mac; [ "$1" = win ] && METHOD=GheeTown.EditorTools.BuildTool.Windows
"$U" -batchmode -quit -projectPath "$PWD" -executeMethod "$METHOD" -logFile Logs/build.log; grep -hE '^BUILD|error CS' Logs/build.log | sort -u; grep -q '^BUILD.*Succeeded' Logs/build.log
