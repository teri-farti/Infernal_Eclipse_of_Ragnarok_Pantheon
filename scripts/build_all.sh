#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
case "$*" in
  "") package=true ;;
  --compile-only) package=false ;;
  *) echo "Usage: $0 [--compile-only]" >&2; exit 2 ;;
esac
dotnet build "$root/scripts/IEoOC.Bootstrap" -c Release
exec dotnet build "$root/InfernalEclipseEcosystem.sln" -c Release -m:1 "-p:BuildMod=$package"
