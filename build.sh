#!/usr/bin/env bash
#
# Builds Kiln into artifacts/<configuration>/<system>/, ready to copy into a game folder.
#
#   ./build.sh                      everything, for this machine
#   ./build.sh --test               ... then run the unit tests
#   ./build.sh --smoke              ... then start the loader inside a stand-in game (Linux only)
#   ./build.sh -r win-x64           the managed parts for another system
#
# Options:
#   -c, --configuration <name>   Release (default) or Debug
#   -r, --rid <rid>              win-x64, win-x86, linux-x64, osx-x64 or osx-arm64
#       --managed-only           compile the bootstrap but do not link the native library
#       --link                   link the native library even when building for another system
#                                (Windows from Linux needs -p:AcceptVSBuildToolsLicense=true as well)
#       --test                   build and run the tests
#       --smoke                  run tests/smoke/run.sh against the result
#       --clean                  delete artifacts/ first
#   -h, --help                   show this text
#
# Anything else is handed to "dotnet build" unchanged.

set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cd "$root"

configuration=Release
rid=
managed_only=false
force_link=false
run_tests=false
run_smoke=false
clean=false
extra=()

while [ $# -gt 0 ]; do
    case "$1" in
        -c|--configuration) configuration="$2"; shift 2 ;;
        -r|--rid) rid="$2"; shift 2 ;;
        --managed-only) managed_only=true; shift ;;
        --link) force_link=true; shift ;;
        --test) run_tests=true; shift ;;
        --smoke) run_smoke=true; shift ;;
        --clean) clean=true; shift ;;
        -h|--help) sed -n '2,/^$/p' "$0" | sed 's/^# \{0,1\}//'; exit 0 ;;
        *) extra+=("$1"); shift ;;
    esac
done

case "$(uname -s)" in
    Linux) host_os=linux ;;
    Darwin) host_os=osx ;;
    MINGW*|MSYS*|CYGWIN*) host_os=win ;;
    *) echo "build: unsupported system $(uname -s)" >&2; exit 1 ;;
esac
case "$(uname -m)" in
    x86_64|amd64) host_arch=x64 ;;
    aarch64|arm64) host_arch=arm64 ;;
    i?86) host_arch=x86 ;;
    *) echo "build: unsupported architecture $(uname -m)" >&2; exit 1 ;;
esac
[ -n "$rid" ] || rid="$host_os-$host_arch"
target_os="${rid%%-*}"

# The native library can normally only be linked on the system it is for.
if [ "$target_os" != "$host_os" ] && ! $force_link; then
    managed_only=true
fi

if $clean; then
    rm -rf "$root/artifacts"
fi

common=(-c "$configuration" "-p:KilnRid=$rid" --nologo -v minimal)

build() {
    echo
    echo "== $1"
    dotnet build "$1" "${common[@]}" "${@:2}" ${extra[@]+"${extra[@]}"}
}

build src/Kiln/Kiln.csproj
build src/Kiln.NativeHost/Kiln.NativeHost.csproj
build src/Kiln.Engine.Mono/Kiln.Engine.Mono.csproj
build src/Kiln.Engine.Il2Cpp/Kiln.Engine.Il2Cpp.csproj
build src/Kiln.Il2CppGenerator/Kiln.Il2CppGenerator.csproj
build src/Kiln.MelonCompat/Kiln.MelonCompat.csproj
if $managed_only; then
    build src/Kiln.Bootstrap/Kiln.Bootstrap.csproj -p:KilnCompileOnly=true
else
    build src/Kiln.Bootstrap/Kiln.Bootstrap.csproj
fi
build examples/ExampleMod/ExampleMod.csproj
build examples/ExamplePlugin/ExamplePlugin.csproj

dist="$root/artifacts/$configuration/$rid"
echo
if $managed_only; then
    echo "Built the managed parts for $rid in $dist (native bootstrap not linked)."
else
    echo "Built Kiln for $rid in $dist."
fi

if $run_tests; then
    if [ "$rid" != "$host_os-$host_arch" ]; then
        echo "build: tests only run for this machine's own system" >&2
        exit 1
    fi

    # The tests need the runtime the loader is written for. Use an installed .NET 6 when there is
    # one, otherwise assemble a private copy.
    runner=(dotnet)
    if ! dotnet --list-runtimes | grep -q '^Microsoft.NETCore.App 6\.'; then
        private="$("$root/tools/net6-runtime.sh")"
        export DOTNET_ROOT="$private"
        runner=("$private/dotnet")
    fi

    build tests/Kiln.Tests/Kiln.Tests.csproj
    build tests/Il2CppGenerator.Tests/Il2CppGenerator.Tests.csproj
    for suite in Kiln.Tests Kiln.Il2CppGenerator.Tests; do
        echo
        echo "== running $suite"
        "${runner[@]}" "$root/artifacts/tests/$suite/$suite.dll"
    done

    # Real MelonLoader mods, loaded through the compatibility layer.
    echo
    echo "== MelonLoader compatibility"
    compat_env=(KILN_CONFIGURATION="$configuration" KILN_RID="$rid")
    if [ -n "${DOTNET_ROOT:-}" ]; then
        compat_env+=(DOTNET_ROOT="$DOTNET_ROOT")
    else
        # The real installation folder, not the folder of a symbolic link to the launcher.
        launcher="$(command -v dotnet)"
        launcher="$(readlink -f "$launcher" 2>/dev/null || echo "$launcher")"
        compat_env+=(DOTNET_ROOT="$(dirname "$launcher")")
    fi
    env "${compat_env[@]}" "$root/tests/MelonCompat/run.sh"
fi

if $run_smoke; then
    if [ "$host_os" != linux ] || $managed_only; then
        echo "build: the smoke test needs a Linux build with the native bootstrap" >&2
        exit 1
    fi
    echo
    echo "== smoke test"
    # A mod written for MelonLoader rides along when the compatibility tests have built one.
    sample="$root/artifacts/tests/MelonCompat/SampleMod/net35"
    if [ -f "$sample/SampleMod.dll" ]; then
        export KILN_SMOKE_EXTRA_MODS="$sample"
    fi
    KILN_CONFIGURATION="$configuration" "$root/tests/smoke/run.sh" "$dist/Kiln"
fi
