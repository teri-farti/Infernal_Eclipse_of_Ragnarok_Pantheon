#!/usr/bin/env bash
set -euo pipefail
case "$(uname -s)" in
    Linux) export LD_LIBRARY_PATH="${TMODLOADER_PATH:?}/Libraries/Native/Linux${LD_LIBRARY_PATH:+:$LD_LIBRARY_PATH}" ;;
    Darwin) export DYLD_LIBRARY_PATH="${TMODLOADER_PATH:?}/Libraries/Native/OSX${DYLD_LIBRARY_PATH:+:$DYLD_LIBRARY_PATH}" ;;
esac
exec python3 "$(dirname "$0")/build_release.py"
