#!/usr/bin/env bash
# Cross-compile the PinVolLink VPX plugin for Windows x64 with Zig (pip install ziglang) and run its
# message tests on this machine. Output: plugin/dist/pinvollink/.
set -euo pipefail
cd "$(dirname "$0")/../plugin"
OUT=dist/pinvollink
rm -rf dist && mkdir -p "$OUT"

# the message builder, tested here (native build)
python3 -m ziglang c++ -std=c++20 -O1 -Wall -o dist/messages-test src/MessagesTest.cpp
./dist/messages-test
rm -f dist/messages-test

python3 -m ziglang c++ -target x86_64-windows-gnu -std=c++20 -O2 -shared \
  -Iinclude -Wall -Wno-missing-field-initializers -Wno-unused-function \
  -o "$OUT/plugin-pinvollink64.dll" src/PinVolLink.cpp -luser32 -lkernel32
rm -f "$OUT"/*.pdb "$OUT"/*.lib
cp plugin.cfg LICENSE README.md "$OUT/"
echo "built plugin/$OUT/plugin-pinvollink64.dll"
