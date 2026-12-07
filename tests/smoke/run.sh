#!/usr/bin/env bash
#
# Smoke test for Kiln.Bootstrap on Linux.
#
# Builds a miniature "Unity game" (FakeGame + UnityPlayer.so, which embeds the system's Mono
# through dlopen/dlsym exactly as the real player does), puts the bootstrap next to it and
# starts it with LD_PRELOAD. Everything is written to artifacts/smoke/.
#
#   tests/smoke/run.sh                 bootstrap only: the managed core is expected to be reported missing
#   tests/smoke/run.sh path/to/Kiln    copies that folder in as the game's Kiln/ folder first, so the
#                                      managed core is loaded for real; the "missing core" check is skipped
#
# A second copy of the game in artifacts/smoke/il2cpp/ plays an Il2Cpp title (GameAssembly.so in
# place of Mono). Its Kiln/net6 folder is filled with a test double of the managed host
# (HostDouble/), so that part checks the bootstrap's CoreCLR hosting and never the real host.
#
# Needs: cc, a Mono runtime (libmonosgen-2.0.so.1 and its class libraries; on Debian/Ubuntu
# "apt-get install mono-runtime"), the .NET SDK, and a built bootstrap:
#   dotnet build src/Kiln.Bootstrap/Kiln.Bootstrap.csproj -c Release
#
# Environment: KILN_CONFIGURATION (default Release), FAKEGAME_MONO (Mono library to load).

set -euo pipefail

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
repo="$(cd "$here/../.." && pwd)"
configuration="${KILN_CONFIGURATION:-Release}"
bootstrap="$repo/artifacts/$configuration/linux-x64/Kiln.Bootstrap.so"
game="$repo/artifacts/smoke"
kiln_folder="${1:-}"

if [ ! -f "$bootstrap" ]; then
    echo "smoke: $bootstrap does not exist; build the bootstrap first" >&2
    exit 2
fi
if [ -n "$kiln_folder" ] && [ ! -d "$kiln_folder" ]; then
    echo "smoke: '$kiln_folder' is not a folder" >&2
    exit 2
fi

failures=0
pass() { echo "  ok    $1"; }
fail() { echo "  FAIL  $1"; failures=$((failures + 1)); }
expect() { if eval "$2"; then pass "$1"; else fail "$1"; fi; }

# ---- build the fake game ---------------------------------------------------------------------

rm -rf "$game"
mkdir -p "$game"
cc -O1 -Wall -Wextra -shared -fPIC "$here/UnityPlayer.c" -o "$game/UnityPlayer.so" -ldl
cc -O1 -Wall -Wextra "$here/FakeGame.c" "$here/probe.c" -o "$game/FakeGame" \
    -L"$game" -l:UnityPlayer.so -Wl,-rpath,'$ORIGIN' -ldl
cp -r "$here/FakeGame_Data" "$game/"
cp "$bootstrap" "$game/"
if [ -n "$kiln_folder" ]; then
    cp -r "$kiln_folder" "$game/Kiln"
fi

# The Mono debugger agent listens on a port when loader.debug is on; avoid clashing with anything.
debug_port=$((20000 + RANDOM % 20000))

run_game() {
    # $1 = name of the transcript, remaining arguments = game arguments and VAR=value settings.
    # The game started is the copy in $stage.
    local transcript="$stage/$1.out"
    shift
    set +e
    (cd "$stage" && env LD_PRELOAD="$stage/Kiln.Bootstrap.so" "$@") >"$transcript" 2>&1
    status=$?
    set -e
}

stage="$game"

latest="$game/Kiln/Latest.log"

# ---- 1. a normal start -----------------------------------------------------------------------

echo "smoke: starting the game with the bootstrap preloaded"
run_game first FAKEGAME_PROBE="$game/Kiln.Bootstrap.so" ./FakeGame --kiln.debug --kiln.debugport="$debug_port"
sed 's/^/    | /' "$game/first.out"

expect "the game exits with code 0 (got $status)" '[ "$status" -eq 0 ]'
expect "UserData/Kiln.cfg was created with the [loader] table" 'grep -q "^\[loader\]" "$game/UserData/Kiln.cfg"'
expect "Kiln/Latest.log was created" '[ -s "$latest" ]'
expect "one dated log exists in Kiln/Logs" '[ "$(ls "$game/Kiln/Logs" | wc -l)" -eq 1 ]'
expect "the player's dlsym import was redirected" 'grep -q "Redirected the player.s import of dlsym" "$latest"'
expect "mono_jit_init_version was answered with the bootstrap's own" 'grep -q "look-up of mono_jit_init_version" "$latest"'
expect "the Mono debugger option was injected" 'grep -q "Mono JIT option added: --debugger-agent=.*:$debug_port,suspend=n" "$latest"'
expect "the attempt to close stdout was stopped" 'grep -q "Kept the player from closing a standard stream" "$latest"'
expect "every probe check passed" '! grep -q "^probe: FAIL" "$game/first.out" && [ "$(grep -c "^probe: ok" "$game/first.out")" -ge 12 ]'
expect "the log file contains no escape sequences" '! grep -q $'"'"'\x1b'"'"' "$latest"'
expect "an untagged line is written without brackets" 'grep -Eq "^\[[0-9:.]{12}\] probe line without a tag$" "$latest"'
expect "escape sequences inside a message are stripped" 'grep -Eq "^\[[0-9:.]{12}\] \[Probe\] probe red and plain$" "$latest"'
if [ -z "$kiln_folder" ]; then
    expect "the missing managed core is reported" 'grep -q "The managed core was not found at .*/Kiln/net35/Kiln.dll" "$latest"'
else
    expect "the managed core was found" '! grep -q "The managed core was not found" "$latest"'
fi

# ---- 2. the player log is mirrored on request ------------------------------------------------

echo "smoke: starting the game with --kiln.captureplayerlogs"
run_game capture ./FakeGame --kiln.captureplayerlogs
expect "the game exits with code 0 (got $status)" '[ "$status" -eq 0 ]'
expect "the engine's log file appears in Kiln's log" 'grep -Eq "^\[[0-9:.]{12}\] \[Unity\] Initialize engine version" "$latest"'
expect "the engine's console output appears in Kiln's log" 'grep -Eq "^\[[0-9:.]{12}\] \[Unity\] UnityPlayer: scripting runtime ready$" "$latest"'
expect "each engine line is mirrored once" '[ "$(grep -c "\[Unity\] Mono domain created" "$latest")" -eq 1 ]'
expect "the engine's own Player.log is still written" 'grep -q "Mono domain created" "$game/FakeGame_Data/Player.log"'
expect "a second dated log exists" '[ "$(ls "$game/Kiln/Logs" | wc -l)" -eq 2 ]'

# ---- 3. the ways of staying out of the way ---------------------------------------------------

rm -f "$latest"
run_game disabled ./FakeGame --no-mods
expect "--no-mods: the game runs (code $status) and nothing is logged" '[ "$status" -eq 0 ] && [ ! -e "$latest" ]'

run_game claimed KILN_ACTIVE=1 ./FakeGame
expect "KILN_ACTIVE set: the game runs (code $status) and nothing is logged" '[ "$status" -eq 0 ] && [ ! -e "$latest" ]'

run_game foreign /bin/true
expect "a program that is not a game is left alone (code $status)" '[ "$status" -eq 0 ] && [ ! -s "$game/foreign.out" ]'

# ---- 4. housekeeping -------------------------------------------------------------------------

run_game pruned ./FakeGame --kiln.maxlogs=2
run_game pruned ./FakeGame --kiln.maxlogs=2
expect "--kiln.maxlogs=2 keeps two dated logs" '[ "$(ls "$game/Kiln/Logs" | wc -l)" -eq 2 ]'

# ---- 5. an Il2Cpp game -----------------------------------------------------------------------

echo "smoke: starting the Il2Cpp variant of the game"
stage="$game/il2cpp"
mkdir -p "$stage"
cp -r "$game/FakeGame" "$game/UnityPlayer.so" "$game/Kiln.Bootstrap.so" "$here/FakeGame_Data" "$stage/"
cc -O1 -Wall -Wextra -shared -fPIC "$here/GameAssembly.c" -o "$stage/GameAssembly.so"
latest="$stage/Kiln/Latest.log"

run_game bare FAKEGAME_IL2CPP="$stage/GameAssembly.so" ./FakeGame --kiln.debug
expect "without the managed host the game still runs (code $status)" '[ "$status" -eq 0 ]'
expect "il2cpp_init was answered with the bootstrap's own" 'grep -q "look-up of il2cpp_init" "$latest"'
expect "the missing host files are reported" 'grep -q "/Kiln/net6/Kiln.NativeHost.runtimeconfig.json. is missing" "$latest"'

dotnet build "$here/HostDouble/HostDouble.csproj" -c Release -o "$stage/Kiln/net6" --nologo -v quiet >"$stage/hostdouble-build.out" 2>&1 \
    || { cat "$stage/hostdouble-build.out"; fail "the host double builds"; }

run_game hosted FAKEGAME_IL2CPP="$stage/GameAssembly.so" ./FakeGame --kiln.debug
sed 's/^/    | /' "$stage/hosted.out"
expect "with the host double the game exits with code 0 (got $status)" '[ "$status" -eq 0 ]'
expect "a .NET runtime was found and named in the log" 'grep -q "\[Kiln.Bootstrap\] .NET runtime: " "$latest"'
expect "the host was booted and could call back into the bootstrap" 'grep -Eq "\[HostDouble\] booted on .NET [0-9]+; the configuration is [1-9][0-9]* characters long$" "$latest"'
expect "the host was told to start exactly once, after booting" '[ "$(grep -c "\[HostDouble\] told to start$" "$latest")" -eq 1 ] && [ "$(grep -n "HostDouble" "$latest" | tail -1 | grep -c "told to start")" -eq 1 ]'
expect "every engine invocation still reached the game" 'grep -q "UnityPlayer: 3 methods invoked" "$stage/hosted.out"'

run_game refused FAKEGAME_IL2CPP="$stage/GameAssembly.so" FAKEHOST_REFUSE=1 ./FakeGame
expect "a host that refuses to boot is reported and the game runs on (code $status)" '[ "$status" -eq 0 ] && grep -q "The managed host did not start (code 7)" "$latest" && ! grep -q "told to start" "$latest"'

run_game elsewhere FAKEGAME_IL2CPP="$stage/GameAssembly.so" ./FakeGame --kiln.debug --kiln.hostfxr=/nowhere/at/all
expect "a wrong loader.hostfxr_path is reported and the search continues" 'grep -q "loader.hostfxr_path is set to ./nowhere/at/all." "$latest" && grep -q "told to start" "$latest"'

# A runtime shipped with the game takes precedence over the machine's. The SDK's own installation
# doubles as that runtime here.
dotnet_root="$(dirname "$(readlink -f "$(command -v dotnet)")")"
if [ -d "$dotnet_root/host/fxr" ]; then
    ln -s "$dotnet_root" "$stage/dotnet"
    run_game portable FAKEGAME_IL2CPP="$stage/GameAssembly.so" ./FakeGame
    expect "a runtime in <game>/dotnet is preferred" 'grep -q "\.NET runtime: .$stage/dotnet. (from the game folder)" "$latest" && grep -q "told to start" "$latest"'
    rm "$stage/dotnet"
fi

echo
if [ "$failures" -ne 0 ]; then
    echo "smoke: $failures check(s) failed; see $game"
    exit 1
fi
echo "smoke: all checks passed"
echo "smoke: log of the last run: $latest"
