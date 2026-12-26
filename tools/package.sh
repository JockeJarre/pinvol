#!/usr/bin/env bash
# PinVol (Ltek) release: checks the version everywhere, runs the tests, builds PinVol.exe and the
# PinVolLink plugin, and writes release/PinVol-Ltek-<version>.zip (+ PinVol-Ltek-latest.zip, the same file).
#
#   tools/package.sh            # version from PinVol/Properties/AssemblyInfo.cs
set -euo pipefail
cd "$(dirname "$0")/.."
export PATH="$HOME/.dotnet:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1

V=$(sed -n 's/^\[assembly: AssemblyVersion("\([0-9.]*\)")\]/\1/p' PinVol/Properties/AssemblyInfo.cs | tr -d '\r')
[ -n "$V" ] || { echo "no AssemblyVersion in AssemblyInfo.cs"; exit 1; }
[[ "$V" =~ ^20[0-9]{2}\.[0-9]{2}\.[0-9]{2}\.[0-9]+$ ]] || { echo "version $V is not YYYY.MM.DD.BUILD"; exit 1; }
grep -q "AssemblyFileVersion(\"$V\")" PinVol/Properties/AssemblyInfo.cs || { echo "AssemblyFileVersion is not $V"; exit 1; }
grep -q "AssemblyInformationalVersion(\"$V " PinVol/Properties/AssemblyInfo.cs || { echo "AssemblyInformationalVersion is not $V"; exit 1; }
grep -q "^version = \"$V\"" plugin/plugin.cfg || { echo "plugin/plugin.cfg version is not $V"; exit 1; }
grep -q "#define PINVOLLINK_VERSION \"$V\"" plugin/src/PinVolLink.cpp || { echo "PINVOLLINK_VERSION is not $V"; exit 1; }
first=$(grep -m1 '^## v' CHANGELOG.md | tr -d '\r')
[ "$first" = "## v$V" ] || { echo "CHANGELOG.md's newest entry is '$first', not '## v$V'"; exit 1; }
if grep -qiE '^(current build|version:? v?20[0-9]{2}\.)' README.md; then echo "README.md carries a version line"; exit 1; fi
echo "version $V"

dotnet test PinVol.Tests/PinVol.Tests.csproj -c Release --nologo -v q 2>&1 | grep -E 'Passed!|Failed!|error' || true
dotnet test PinVol.Tests/PinVol.Tests.csproj -c Release --nologo -v q --no-build >/dev/null
dotnet build PinVol.Ltek.csproj -c Release --nologo -v q -warnaserror
./tools/build-plugin.sh
if command -v pwsh >/dev/null; then pwsh -NoProfile -File tools/test-scripts.ps1; else echo "pwsh not found: script tests skipped"; fi

STAGE=release/stage
rm -rf "$STAGE" && mkdir -p "$STAGE/PinVol"
cp bin/Release/PinVol.exe bin/Release/PinVol.exe.config "$STAGE/PinVol/"
cp LICENSE.txt "$STAGE/PinVol/LICENSE.txt"
cp -r plugin/dist/pinvollink "$STAGE/pinvollink"
cp tools/install-pinvol.ps1 tools/get-pinvol.ps1 tools/pinvol-send-msg.ps1 tools/update-pinvol.ps1 tools/pinvol-common.ps1 tools/run-me.bat tools/use-with-vpin-studio.ps1 tools/install-plugin.ps1 "$STAGE/"
cp README.md CHANGELOG.md "$STAGE/"
ZIP="release/PinVol-Ltek-$V.zip"
rm -f "$ZIP"
(cd "$STAGE" && zip -qr "../$(basename "$ZIP")" .)
cp "$ZIP" release/PinVol-Ltek-latest.zip
rm -rf "$STAGE"
echo "wrote $ZIP"
