#!/usr/bin/env bash
# Assembles a private .NET 6 runtime under artifacts/dotnet6 out of the runtime pack on NuGet.
#
# Kiln's CoreCLR half targets .NET 6, and the patching libraries it carries do not work on newer
# runtimes. Machines that only have a newer SDK (and cannot reach the .NET download servers) can
# use this to run the tests and the smoke test on the runtime the loader is really meant for:
#
#     tools/net6-runtime.sh            # prints the folder it prepared
#     DOTNET_ROOT=artifacts/dotnet6 artifacts/dotnet6/dotnet artifacts/tests/Kiln.Tests/Kiln.Tests.dll
#
# Linux and macOS only. On Windows, install the .NET 6 runtime instead.
set -euo pipefail

version="${KILN_NET6_VERSION:-6.0.36}"
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
target="$root/artifacts/dotnet6"

case "$(uname -s)" in
    Linux) os=linux; fxr=libhostfxr.so ;;
    Darwin) os=osx; fxr=libhostfxr.dylib ;;
    *) echo "Unsupported system: $(uname -s)" >&2; exit 1 ;;
esac
case "$(uname -m)" in
    x86_64|amd64) arch=x64 ;;
    aarch64|arm64) arch=arm64 ;;
    *) echo "Unsupported architecture: $(uname -m)" >&2; exit 1 ;;
esac
rid="$os-$arch"

shared="$target/shared/Microsoft.NETCore.App/$version"
if [ -f "$shared/System.Private.CoreLib.dll" ] && [ -x "$target/dotnet" ]; then
    echo "$target"
    exit 0
fi

muxer="$(command -v dotnet)"
muxer="$(readlink -f "$muxer" 2>/dev/null || echo "$muxer")"

# Restoring a self-contained project is the simplest way to have NuGet fetch the runtime pack.
scratch="$(mktemp -d)"
trap 'rm -rf "$scratch"' EXIT
cat > "$scratch/Fetch.csproj" <<PROJECT
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net6.0</TargetFramework>
    <RuntimeIdentifier>$rid</RuntimeIdentifier>
    <SelfContained>true</SelfContained>
    <RuntimeFrameworkVersion>$version</RuntimeFrameworkVersion>
    <NoWarn>NETSDK1138</NoWarn>
  </PropertyGroup>
</Project>
PROJECT
cp "$root/NuGet.config" "$scratch/NuGet.config"
dotnet restore "$scratch/Fetch.csproj" --packages "$scratch/packages" -v quiet >&2

pack="$scratch/packages/microsoft.netcore.app.runtime.$rid/$version/runtimes/$rid"
if [ ! -d "$pack" ]; then
    echo "The runtime pack for $rid $version was not restored." >&2
    exit 1
fi

rm -rf "$target"
mkdir -p "$shared" "$target/host/fxr/$version"
cp "$pack"/lib/net6.0/* "$shared/"
cp "$pack"/native/* "$shared/"
mv "$shared/$fxr" "$target/host/fxr/$version/"
cp "$muxer" "$target/dotnet"
chmod +x "$target/dotnet"

echo "$target"
