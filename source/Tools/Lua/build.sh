#!/usr/bin/env bash
# Builds Lua 5.5 (PUC-Rio, official sources from github.com/lua/lua) as a shared library for Windows x64
# and Linux x64 and copies it to Assets/Plugins/Lua. Runs on Linux or WSL (Ubuntu):
#   sudo apt install build-essential git gcc-mingw-w64-x86-64
#   Tools/Lua/build.sh [tag]
# Determinism: the hash seed is fixed at build time (luai_makeseed), so string hashing, table layout and
# table.sort's pivot are the same on every machine and run. Never build it with a random seed.
# macOS (parked): same sources with clang -dynamiclib -DLUA_USE_MACOSX into Assets/Plugins/Lua/macOS/liblua55.dylib.
set -euo pipefail

TAG="${1:-v5.5.1}"
SEED="0x4C4C554Eu"   # fixed hash seed ("LLUN"); changing it changes table iteration order in old replays
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
OUT="$ROOT/Assets/Plugins/Lua"
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT

git clone --quiet --depth 1 --branch "$TAG" https://github.com/lua/lua.git "$WORK/src"
cd "$WORK/src"
# Known tags are pinned to their commit, so a moved tag cannot change the binary unnoticed.
declare -A PINNED=([v5.5.1]=7579fc9d7ed90240487251dfb69168f8e64e9294)
if [[ -n "${PINNED[$TAG]:-}" && "$(git rev-parse HEAD)" != "${PINNED[$TAG]}" ]]; then
  echo "Tag $TAG is $(git rev-parse HEAD), expected ${PINNED[$TAG]}: refusing to build" >&2
  exit 1
fi
# Core + standard libraries; not the stand-alone interpreter/compiler, the test library or the one-file build.
SOURCES=$(ls *.c | grep -v -E '^(lua|luac|onelua|ltests)\.c$')
FLAGS=(-O2 -std=gnu99 -fno-common -DNDEBUG "-Dluai_makeseed()=($SEED)")

x86_64-w64-mingw32-gcc "${FLAGS[@]}" -DLUA_BUILD_AS_DLL -shared -static-libgcc \
  -o "$WORK/lua55.dll" $SOURCES -Wl,--out-implib,"$WORK/liblua55.dll.a"
x86_64-w64-mingw32-strip --strip-unneeded "$WORK/lua55.dll"

gcc "${FLAGS[@]}" -DLUA_USE_POSIX -fPIC -shared -o "$WORK/liblua55.so" $SOURCES -lm
strip --strip-unneeded "$WORK/liblua55.so"

mkdir -p "$OUT/Windows/x86_64" "$OUT/Linux/x86_64"
cp "$WORK/lua55.dll" "$OUT/Windows/x86_64/lua55.dll"
cp "$WORK/liblua55.so" "$OUT/Linux/x86_64/liblua55.so"
sed -n '/^\* Copyright (C)/,/SOFTWARE\./p' lua.h | sed -E 's/^\* ?//' > "$OUT/LICENSE.txt"
echo "Lua $TAG ($(git rev-parse HEAD)) copied to $OUT"
