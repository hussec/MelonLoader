#!/bin/bash
#
# Starts a macOS Steam game with Kiln inserted.
#
# Steam opens a .app bundle through LaunchServices, and a process started that way does not
# receive DYLD_INSERT_LIBRARIES from its parent. This script runs the executable inside the
# bundle directly instead, so the variable is inherited in the ordinary way.
#
# Expected layout:
#
#     <steamapps>/common/<Game>/
#         <Game>.app/
#         Kiln.Bootstrap.dylib
#         kiln-launch.sh
#         Kiln/
#
# Steam launch options for the game:
#
#     "/absolute/path/to/kiln-launch.sh" %command%
#
# The path has to be absolute: on macOS Steam does not resolve launch options against the game
# folder, so "./kiln-launch.sh" fails with an unhelpful launch error.
#
# Nothing needs editing per game. The bundle next to this script is found automatically and its
# executable is read from CFBundleExecutable in Info.plist.
#
# Set KILN_NO_TERMINAL=1 to stop the script opening a Terminal window that follows the log.

set -e

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
BOOTSTRAP="$HERE/Kiln.Bootstrap.dylib"

single_quoted() {
    printf "'%s'" "$(printf "%s" "$1" | sed "s/'/'\\\\''/g")"
}

# A game started from Steam has no terminal, so one is opened to follow Kiln/Latest.log. The
# follower is a throwaway .command file because that is the only thing "open -a Terminal" will
# run; it deletes itself once the game has gone.
open_log_window() {
    if [ "${KILN_NO_TERMINAL:-0}" = "1" ]; then
        return
    fi

    if ! command -v open >/dev/null 2>&1; then
        return
    fi

    local log_file="$HERE/Kiln/Latest.log"
    local window_title="Kiln - $(basename "$APP" .app)"
    local scratch follower
    scratch="$(mktemp "${TMPDIR:-/tmp}/kiln-log-window.XXXXXX")" || return
    follower="$scratch.command"
    mv "$scratch" "$follower" || {
        rm -f "$scratch"
        return
    }

    local log_file_quoted window_title_quoted
    log_file_quoted="$(single_quoted "$log_file")"
    window_title_quoted="$(single_quoted "$window_title")"

    # $$ is expanded here, not in the follower: exec below keeps the process id, so it is the
    # game's by the time the follower looks at it.
    cat > "$follower" <<EOF
#!/bin/bash
LOG_FILE=$log_file_quoted
WINDOW_TITLE=$window_title_quoted
GAME_PID=$$

printf '\\033]0;%s\\007' "\$WINDOW_TITLE"
clear
echo "\$WINDOW_TITLE"
echo "Waiting for the Kiln log..."
echo

while [ ! -f "\$LOG_FILE" ] && kill -0 "\$GAME_PID" 2>/dev/null; do
    sleep 0.2
done

if [ -f "\$LOG_FILE" ]; then
    tail -n +1 -F "\$LOG_FILE" &
    TAIL_PID=\$!
    while kill -0 "\$GAME_PID" 2>/dev/null; do
        sleep 1
    done
    kill "\$TAIL_PID" 2>/dev/null || true
    wait "\$TAIL_PID" 2>/dev/null || true
else
    echo "The game exited without Kiln writing a log."
fi

rm -f "\$0"
echo
echo "The game has exited. This window can be closed."
EOF

    chmod +x "$follower"
    open -a Terminal "$follower" >/dev/null 2>&1 || true
}

# Whenever something is not as expected the game is started untouched rather than not at all.

shopt -s nullglob
BUNDLES=("$HERE"/*.app)
shopt -u nullglob
if [ ${#BUNDLES[@]} -ne 1 ]; then
    echo "kiln-launch: expected exactly one .app bundle in $HERE but found ${#BUNDLES[@]}; starting the game without Kiln" >&2
    exec "$@"
fi
APP="${BUNDLES[0]}"

EXECUTABLE_NAME=$(/usr/libexec/PlistBuddy -c "Print CFBundleExecutable" "$APP/Contents/Info.plist" 2>/dev/null || true)
EXECUTABLE="$APP/Contents/MacOS/$EXECUTABLE_NAME"

if [ -z "$EXECUTABLE_NAME" ] || [ ! -x "$EXECUTABLE" ] || [ ! -f "$BOOTSTRAP" ]; then
    echo "kiln-launch: the game executable ($EXECUTABLE) or the bootstrap library ($BOOTSTRAP) is missing; starting the game without Kiln" >&2
    exec "$@"
fi

# Steam may pass the bundle itself as the command. Swap it for the executable inside; both
# sides are resolved to absolute paths first so that "./Game.app" matches too.
if [ -d "${1:-}" ] && [ "${1%.app}" != "$1" ]; then
    FIRST_ARGUMENT="$(cd "$1" && pwd)"
    if [ "$FIRST_ARGUMENT" = "$APP" ]; then
        shift
        set -- "$EXECUTABLE" "$@"
    fi
fi

# The managed core loads Kiln.Bootstrap.dylib by bare file name, which only works if the folder
# holding it is on the library search path.
export DYLD_LIBRARY_PATH="$HERE"

# Steam inserts libraries of its own (the overlay among them). The bootstrap goes in front of
# those instead of replacing them so the overlay keeps working.
if [ -n "$STEAM_DYLD_INSERT_LIBRARIES" ]; then
    export DYLD_INSERT_LIBRARIES="$BOOTSTRAP:$STEAM_DYLD_INSERT_LIBRARIES"
else
    export DYLD_INSERT_LIBRARIES="$BOOTSTRAP"
fi

open_log_window

exec "$@"
