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
# It needs a .NET 6 runtime: the one DOTNET_ROOT points at, else the private one that
# tools/net6-runtime.sh assembles under artifacts/dotnet6.
#
# With a Kiln folder, a third copy in artifacts/smoke/full/ plays a whole session on Mono. That game
# has a managed engine (the test double in FakeEngine/, installed as FakeGame_Data/Managed/UnityEngine.dll),
# the example plugin and mod from examples/, and a small plugin of the test's own (SmokeWatch/) that
# counts the warnings and errors logged. The fake player drives scenes, frames and a quit through
# it, so every link is exercised in one process: bootstrap, core, plugins, the start trigger, mods,
# Kiln.Engine.Mono, frame and scene events, coroutines, settings and shutdown.
#
# Needs: cc, a Mono runtime (libmonosgen-2.0.so.1 and its class libraries; on Debian/Ubuntu
# "apt-get install mono-runtime"), the .NET SDK, and a built bootstrap:
#   dotnet build src/Kiln.Bootstrap/Kiln.Bootstrap.csproj -c Release
#
# Environment: KILN_CONFIGURATION (default Release), FAKEGAME_MONO (Mono library to load),
# KILN_SMOKE_EXTRA_MODS (a folder; every *.dll in it is added to the Mods of the whole-session game).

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

# in_order FILE PATTERN...  succeeds when every pattern matches a line of FILE and the first
# matches come one after the other, top to bottom.
in_order() {
    local file="$1" last=0 line pattern
    shift
    for pattern in "$@"; do
        line="$(grep -En -m1 -- "$pattern" "$file" | cut -d: -f1)"
        if [ -z "$line" ] || [ "$line" -le "$last" ]; then
            return 1
        fi
        last="$line"
    done
}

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
    # The game started is the copy in $stage. DOTNET_ROOT is taken away so that each run states
    # for itself where a .NET runtime may be found.
    local transcript="$stage/$1.out"
    shift
    set +e
    (cd "$stage" && env -u DOTNET_ROOT LD_PRELOAD="$stage/Kiln.Bootstrap.so" "$@") >"$transcript" 2>&1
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
il2cpp="FAKEGAME_IL2CPP=$stage/GameAssembly.so"

run_game bare "$il2cpp" ./FakeGame --kiln.debug
expect "without the managed host the game still runs (code $status)" '[ "$status" -eq 0 ]'
expect "il2cpp_init was answered with the bootstrap's own" 'grep -q "look-up of il2cpp_init" "$latest"'
expect "the missing host files are reported" 'grep -q "/Kiln/net6/Kiln.NativeHost.runtimeconfig.json. is missing" "$latest"'

dotnet build "$here/HostDouble/HostDouble.csproj" -c Release -o "$stage/Kiln/net6" --nologo -v quiet >"$stage/hostdouble-build.out" 2>&1 \
    || { cat "$stage/hostdouble-build.out"; fail "the host double builds"; }

dotnet6="${DOTNET_ROOT:-}"
if [ ! -d "$dotnet6/shared/Microsoft.NETCore.App" ] || ! ls "$dotnet6/shared/Microsoft.NETCore.App" | grep -q '^6\.'; then
    dotnet6="$("$repo/tools/net6-runtime.sh" 2>"$stage/net6-runtime.out" || true)"
fi
expect "a .NET 6 runtime is available for the hosting checks ('$dotnet6')" '[ -n "$dotnet6" ] && [ -d "$dotnet6/host/fxr" ]'

run_game hosted "$il2cpp" DOTNET_ROOT="$dotnet6" ./FakeGame --kiln.debug
sed 's/^/    | /' "$stage/hosted.out"
expect "with the host double the game exits with code 0 (got $status)" '[ "$status" -eq 0 ]'
expect "the runtime named by DOTNET_ROOT was used and the log says so" 'grep -q "\[Kiln.Bootstrap\] .NET runtime: .$dotnet6. (from the DOTNET_ROOT variable)" "$latest"'
expect "the host was booted on .NET 6 and could call back into the bootstrap" 'grep -Eq "\[HostDouble\] booted on .NET 6; the configuration is [1-9][0-9]* characters long$" "$latest"'
expect "the host was told to start exactly once, after booting" '[ "$(grep -c "\[HostDouble\] told to start$" "$latest")" -eq 1 ] && [ "$(grep -n "HostDouble" "$latest" | tail -1 | grep -c "told to start")" -eq 1 ]'
expect "every engine invocation still reached the game" 'grep -q "UnityPlayer: 3 methods invoked" "$stage/hosted.out"'

run_game refused "$il2cpp" DOTNET_ROOT="$dotnet6" FAKEHOST_REFUSE=1 ./FakeGame
expect "a host that refuses to boot is reported and the game runs on (code $status)" '[ "$status" -eq 0 ] && grep -q "The managed host did not start (code 7)" "$latest" && ! grep -q "told to start" "$latest"'

run_game elsewhere "$il2cpp" DOTNET_ROOT="$dotnet6" ./FakeGame --kiln.hostfxr=/nowhere/at/all
expect "a wrong loader.hostfxr_path is reported and the search continues" 'grep -q "loader.hostfxr_path is set to ./nowhere/at/all." "$latest" && grep -q "told to start" "$latest"'

run_game chosen "$il2cpp" ./FakeGame --kiln.hostfxr="$dotnet6"
expect "--kiln.hostfxr=<installation folder> is honoured" 'grep -q "\.NET runtime: .$dotnet6. (from loader.hostfxr_path)" "$latest" && grep -q "told to start" "$latest"'

hostfxr="$(ls "$dotnet6"/host/fxr/*/libhostfxr.so 2>/dev/null | tail -1)"
run_game chosen-file "$il2cpp" ./FakeGame --kiln.hostfxr="$hostfxr"
expect "--kiln.hostfxr=<path of libhostfxr.so> is honoured" 'grep -q "(from loader.hostfxr_path)" "$latest" && grep -q "told to start" "$latest"'

# A runtime shipped with the game needs no variable or setting at all.
ln -s "$dotnet6" "$stage/dotnet"
run_game portable "$il2cpp" ./FakeGame
expect "a runtime in <game>/dotnet is found by itself" 'grep -q "\.NET runtime: .$stage/dotnet. (from the game folder)" "$latest" && grep -q "told to start" "$latest"'
rm "$stage/dotnet"

# Only a machine without .NET 6 of its own can show what the user is told when it is missing.
if ! dotnet --list-runtimes 2>/dev/null | grep -q "^Microsoft.NETCore.App 6\."; then
    run_game absent "$il2cpp" ./FakeGame
    expect "without .NET 6 the game runs on (code $status) and the log says what to install" \
        '[ "$status" -eq 0 ] && grep -q "needs the .NET 6 runtime" "$latest" && grep -q "https://dotnet.microsoft.com/download/dotnet/6.0" "$latest" && ! grep -q "HostDouble" "$latest"'
fi

# ---- 6. a whole session on Mono, from the bootstrap to quitting ----------------------------------

if [ -n "$kiln_folder" ]; then
    echo "smoke: playing a whole session with a managed engine, a plugin and a mod"
    stage="$game/full"
    mkdir -p "$stage/Plugins" "$stage/Mods"
    cp -r "$game/FakeGame" "$game/UnityPlayer.so" "$game/Kiln.Bootstrap.so" "$here/FakeGame_Data" "$stage/"
    cp -r "$kiln_folder" "$stage/Kiln"
    latest="$stage/Kiln/Latest.log"
    session="$stage/session.out"

    build() {
        # $1 = what is being built, for the report; remaining arguments go to dotnet build.
        local what="$1"
        shift
        dotnet build "$@" -c "$configuration" --nologo -v quiet >"$stage/build.out" 2>&1 \
            || { cat "$stage/build.out"; fail "$what builds"; }
    }

    build "the fake engine" "$here/FakeEngine/FakeEngine.csproj" -o "$stage/FakeGame_Data/Managed"
    build "the watch plugin" "$here/SmokeWatch/SmokeWatch.csproj" -o "$stage/Plugins" \
        -p:KilnFolder="$(cd "$kiln_folder" && pwd)"

    for example in ExamplePlugin ExampleMod; do
        built="$repo/artifacts/examples/$configuration/$example/net35/$example.dll"
        if [ ! -f "$built" ]; then
            build "$example" "$repo/examples/$example/$example.csproj"
        fi
        case "$example" in
            *Plugin) cp "$built" "$stage/Plugins/" ;;
            *) cp "$built" "$stage/Mods/" ;;
        esac
    done

    extra_mods=0
    if [ -n "${KILN_SMOKE_EXTRA_MODS:-}" ]; then
        for extra in "$KILN_SMOKE_EXTRA_MODS"/*.dll; do
            if [ -f "$extra" ]; then
                cp "$extra" "$stage/Mods/"
                extra_mods=$((extra_mods + 1))
            fi
        done
        echo "smoke: $extra_mods extra mod file(s) from $KILN_SMOKE_EXTRA_MODS"
    fi

    run_game session ./FakeGame --kiln.debug --kiln.debugport="$debug_port"
    sed 's/^/    | /' "$session"

    expect "the game exits with code 0 (got $status)" '[ "$status" -eq 0 ]'
    expect "the plugin is loaded before the engine starts, and the engine before the mod" \
        'in_order "$session" "\[Example Plugin\] Loaded before the game\." "^UnityPlayer: managed session starting$" "\[Example Mod\] Loaded into .* \(Mono\)\.$"'
    expect "the plugin sees each start-up stage in turn" \
        'in_order "$latest" "\[Example Plugin\] Loaded before the game\. Launch options seen: [0-9]+\.$" "\[Example Plugin\] All plugins are in\.$" "\[Example Plugin\] The engine is up\.$" "\[Example Plugin\] Mods are about to load from $stage/Mods\.$" "\[Example Mod\] Loaded into "'
    expect "the engine module is connected once the mod is in" \
        'in_order "$latest" "\[Example Mod\] Loaded into " "\[Kiln\] Engine module connected: Kiln\.Engine\.Mono\.dll$"'
    expect "Kiln can write to the engine's own log" 'grep -q "^UnityPlayer: \[log\] This game is running with mods loaded by Kiln" "$session"'
    expect "both scenes are announced to the mod, in order" \
        'in_order "$latest" "\[Example Mod\] Hello, Boot \(scene 0\)\.$" "\[Example Mod\] Hello, Menu \(scene 1\)\.$"'
    expect "the first frame is announced exactly once, after the first scene" \
        '[ "$(grep -c "\[Example Mod\] First frame\.$" "$latest")" -eq 1 ] && in_order "$latest" "Hello, Boot" "\[Example Mod\] First frame\.$" "Hello, Menu"'
    expect "the mod's coroutine ticks three times and stops" \
        '[ "$(grep -c "\[Example Mod\] Coroutine tick " "$latest")" -eq 3 ] && in_order "$latest" "Coroutine tick 1 of 3\.$" "Coroutine tick 2 of 3\.$" "Coroutine tick 3 of 3\.$"'

    frames_played="$(sed -n 's/^UnityPlayer: \([0-9][0-9]*\) frames played.*/\1/p' "$session")"
    frames_seen="$(sed -n 's/.*\[Example Mod\] Saw \([0-9][0-9]*\) frames\. Goodbye\.$/\1/p' "$latest")"
    expect "the mod says goodbye on quit, having seen every frame the player ran (${frames_seen:-none} of ${frames_played:-none})" \
        '[ -n "$frames_seen" ] && [ "$frames_seen" -gt 0 ] && [ "$frames_seen" = "$frames_played" ]'
    expect "Kiln's object outlives the scene change and is served last" \
        'grep -Eq "^UnityPlayer: objects alive at quit, in serving order: MenuCanvas, Kiln$" "$session"'
    expect "the session runs to its end and the game shuts down normally" \
        'in_order "$session" "Goodbye\.$" "^UnityPlayer: managed session over$" "^FakeGame: exiting normally$"'
    expect "UserData/KilnSettings.cfg was written with the mod's section" \
        'grep -q "^\[ExampleMod\]$" "$stage/UserData/KilnSettings.cfg" && grep -q "^Ticks = 3$" "$stage/UserData/KilnSettings.cfg"'
    expect "no exception appears in the log or on the console" '! grep -q "Exception" "$latest" "$session"'
    expect "no line was logged as an error" 'grep -Eq "\[Smoke Watch\] Session over: 0 error\(s\) and [0-9]+ warning\(s\) were logged\.$" "$latest"'
    if [ "$extra_mods" -eq 0 ]; then
        # Mods brought in from outside may have things to warn about; Kiln and its examples do not.
        expect "no line was logged as a warning" 'grep -q "\[Smoke Watch\] Session over: 0 error(s) and 0 warning(s) were logged\.$" "$latest"'
    fi
fi

echo
if [ "$failures" -ne 0 ]; then
    echo "smoke: $failures check(s) failed; see $game"
    exit 1
fi
echo "smoke: all checks passed"
echo "smoke: log of the last run: $latest"
