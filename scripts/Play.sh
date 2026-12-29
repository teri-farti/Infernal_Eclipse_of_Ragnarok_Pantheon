#!/usr/bin/env bash
set -eu
root="$(cd "$(dirname "$0")" && pwd)"
tml="${TMODLOADER_PATH:-}"
args=("$@")
for ((i=0; i<$#; i++)); do
    if [[ "${args[i]}" == --tml ]]; then tml="${args[i+1]}"; fi
done
if [[ -z "$tml" ]]; then
    for steam in "$HOME/.local/share/Steam" "$HOME/.steam/steam" "$HOME/Library/Application Support/Steam"; do
        if [[ -f "$steam/steamapps/common/tModLoader/tModLoader.dll" ]]; then
            tml="$steam/steamapps/common/tModLoader"
            break
        fi
    done
fi
if [[ ! -x "$tml/dotnet/dotnet" ]]; then
    echo 'Start tModLoader once via Steam, close it, then run bash Play.sh --tml "/path/to/tModLoader".' >&2
    exit 1
fi
case "$(uname -s)" in
    Linux) export LD_LIBRARY_PATH="$tml/Libraries/Native/Linux${LD_LIBRARY_PATH:+:$LD_LIBRARY_PATH}" ;;
    Darwin) export DYLD_LIBRARY_PATH="$tml/Libraries/Native/OSX${DYLD_LIBRARY_PATH:+:$DYLD_LIBRARY_PATH}" ;;
esac
exec "$tml/dotnet/dotnet" "$root/Launcher/Launcher.dll" "$@"
