#!/usr/bin/env bash
#
# Tests Kiln's MelonLoader compatibility layer (src/Kiln.MelonCompat) against real MelonLoader mods.
#
#   1. Builds the sample melons in this folder against a real MelonLoader build - never against Kiln.
#   2. Binary compatibility: binds every reference those files make into MelonLoader.dll against the
#      layer (tools/ApiDiff refs). LegacyMod is the control: it uses API the layer omits on purpose,
#      and the check must fail on it.
#   3. Behaviour: runs the harness, which installs Kiln and the layer into a throwaway game folder
#      and loads the melons through Kiln's own addon loader, on .NET 6 and, where a Mono runtime is
#      installed, the .NET Framework 3.5 build on Mono.
#
# Needs: the .NET SDK; a built Kiln and layer
#     dotnet build src/Kiln/Kiln.csproj -c Release
#     dotnet build src/Kiln.MelonCompat/Kiln.MelonCompat.csproj -c Release
# and a MelonLoader 0.7.x build to compile the melons against. By default that is the copy kept in
# third_party/MelonLoaderReference; any release archive's MelonLoader folder works:
#     MELONLOADER_REFERENCE=/path/to/MelonLoader tests/MelonCompat/run.sh
#
# Environment: KILN_CONFIGURATION (default Release), KILN_RID (default: this machine's),
# DOTNET_ROOT (a .NET 6 runtime; default the private one tools/net6-runtime.sh assembles).

set -euo pipefail

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
repo="$(cd "$here/../.." && pwd)"
configuration="${KILN_CONFIGURATION:-Release}"

case "$(uname -s)" in Linux) os=linux ;; Darwin) os=osx ;; *) os=win ;; esac
case "$(uname -m)" in aarch64|arm64) arch=arm64 ;; *) arch=x64 ;; esac
rid="${KILN_RID:-$os-$arch}"

kiln="$repo/artifacts/$configuration/$rid/Kiln"
out="$repo/artifacts/tests/MelonCompat"
apidiff="$repo/artifacts/tools/ApiDiff/ApiDiff.dll"
reference="${MELONLOADER_REFERENCE:-$repo/third_party/MelonLoaderReference}"
failed=0

for needed in "$kiln/net6/Extensions/MelonLoader.dll" "$kiln/net35/Extensions/MelonLoader.dll" "$reference/net35/MelonLoader.dll" "$reference/net6/MelonLoader.dll"; do
    if [ ! -f "$needed" ]; then
        echo "Missing $needed - see the header of this script for what to build first." >&2
        exit 2
    fi
done

quiet_build() {
    if ! dotnet build "$1" -c "$configuration" -nologo -v quiet "${@:2}" > "$out/build.log" 2>&1; then
        cat "$out/build.log"
        echo "Build failed: $1" >&2
        exit 2
    fi
}

mkdir -p "$out"
echo "== Building"
quiet_build "$repo/tools/ApiDiff/ApiDiff.csproj"
for melon in SampleMod SamplePlugin ToolkitMod OtherGameMod LegacyMod; do
    quiet_build "$here/$melon/$melon.csproj" "-p:MelonLoaderReferenceDir=$reference/"
done
quiet_build "$here/Harness/Harness.csproj" "-p:KilnRid=$rid"
echo "  sample melons compiled against $reference"

# ---- binary compatibility ---------------------------------------------------------------------

packages="${NUGET_PACKAGES:-$HOME/.nuget/packages}"
framework35="$(ls -d "$packages"/microsoft.netframework.referenceassemblies.net35/*/build/.NETFramework/v3.5 2>/dev/null | tail -n 1 || true)"
framework6="$(ls -d "$packages"/microsoft.netcore.app.ref/6.0.*/ref/net6.0 2>/dev/null | tail -n 1 || true)"

bind() { # melon, framework folder of the melon, Kiln runtime folder, framework reference folder
    dotnet "$apidiff" refs --consumer "$out/$1/$2/$1.dll" --shim "$kiln/$3/Extensions/MelonLoader.dll" \
        --search "$kiln/$3" ${4:+--search "$4"}
}

echo
echo "== Binary compatibility: references into MelonLoader.dll, bound against the layer"
for melon in SampleMod SamplePlugin ToolkitMod OtherGameMod; do
    bind "$melon" net35 net35 "$framework35" || failed=1
    bind "$melon" net6.0 net6 "$framework6" || failed=1
done

echo
echo "== Control: a mod using API the layer omits must NOT bind"
if bind LegacyMod net35 net35 "$framework35"; then
    echo "  FAIL  the check accepted LegacyMod, so it is not checking anything"
    failed=1
else
    echo "  ok    the check rejected LegacyMod"
fi

# ---- behaviour --------------------------------------------------------------------------------

echo
echo "== Behaviour on .NET 6"
if [ -z "${DOTNET_ROOT:-}" ]; then
    # Harmony and MonoMod, as shipped with Kiln, only work on .NET 6.
    DOTNET_ROOT="$("$repo/tools/net6-runtime.sh")"
fi
DOTNET_ROOT="$DOTNET_ROOT" "$DOTNET_ROOT/dotnet" "$out/Harness/net6.0/MelonCompat.Harness.dll" "$kiln/net6" "$out/" || failed=1

echo
if command -v mono > /dev/null 2>&1; then
    echo "== Behaviour of the .NET Framework 3.5 build, on Mono"
    mono "$out/Harness/net35/MelonCompat.Harness.exe" "$kiln/net35" "$out/" || failed=1
else
    echo "== Behaviour of the .NET Framework 3.5 build: skipped, no mono on the PATH"
fi

echo
if [ "$failed" -ne 0 ]; then
    echo "MelonLoader compatibility: FAILED"
    exit 1
fi
echo "MelonLoader compatibility: all passed"
