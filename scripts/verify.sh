#!/usr/bin/env bash
# Cross-platform verification, mirroring CI: build, run every core check, compile the Godot client.
# Usage: scripts/verify.sh [--core-only] [--coverage]
set -euo pipefail
cd "$(dirname "$0")/.."

core_only=0
coverage=()
for arg in "$@"; do
  case "$arg" in
    --core-only) core_only=1 ;;
    --coverage) coverage=(-- --coverage --coverage-output-format cobertura) ;;
    *) echo "Unknown option: $arg" >&2; exit 2 ;;
  esac
done

export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 TESTINGPLATFORM_TELEMETRY_OPTOUT=1

dotnet build Ghost.slnx --configuration Release
dotnet test --solution Ghost.slnx --configuration Release --no-build "${coverage[@]}"
if [[ $core_only -eq 0 ]]; then
  dotnet build prototypes/Ghost.Desktop/Ghost.Desktop.csproj
fi
echo "GHOST verification passed."
