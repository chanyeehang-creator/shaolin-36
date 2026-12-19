#!/usr/bin/env bash
# Runs every check Claude Code runs: data check, the core rule tests and the brand check.
set -euo pipefail
cd "$(dirname "$0")/.."
dotnet run --project tools/DataCheck -- game/data
dotnet test Shaolin36.sln -nologo
# The brand check (scripts/brand_check.py): the copied tokens match the brand folder, and no new colour is typed into the game.
PY=python; "$PY" -c "" 2>/dev/null || PY=python3
"$PY" scripts/brand_check.py
