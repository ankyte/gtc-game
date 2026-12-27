#!/bin/bash
# Tools/convert.sh <folder of unpacked downloads> [id ...]   converts the models listed in models.json, three at a time
cd "$(dirname "$0")"; SRC="$1"; shift; OUT="$PWD/../ModelData"; mkdir -p "$OUT" ../Logs/convert
ids=${*:-$(python3 -c "import json;print(*json.load(open('models.json')))")}
one() { perl -e 'alarm 280; exec @ARGV' blender -b --factory-startup --python-exit-code 1 -P convert.py -- "$1" "$2" "$3" > "../Logs/convert/$3.log" 2>&1; grep -h "^OK" "../Logs/convert/$3.log" || { echo "FAIL $3"; grep -E "Error|Exception|line " "../Logs/convert/$3.log" | tail -4; }; }; export -f one
printf '%s\n' $ids | xargs -P 3 -I{} bash -c 'one "$0" "$1" "$2"' "$SRC" "$OUT" {}
