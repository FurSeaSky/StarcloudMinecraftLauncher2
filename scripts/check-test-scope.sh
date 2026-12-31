#!/usr/bin/env bash
set -Eeuo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"

mapfile -t discovered < <(
  find test -type f -name '*.Tests.csproj' -print | sed 's#^\./##' | sort
)
mapfile -t registered < <(
  grep -oE 'Path="[^"]+\.Tests\.csproj"' Starcloud-Minecraft-Launcher.slnx |
    sed -E 's/^Path="([^"]+)"$/\1/' |
    sort
)

if (( ${#discovered[@]} == 0 )); then
  echo "[FAIL] No test projects found under test/." >&2
  exit 1
fi

if ! diff -u <(printf '%s\n' "${discovered[@]}") <(printf '%s\n' "${registered[@]}"); then
  echo "[FAIL] Every *.Tests.csproj must be registered in Starcloud-Minecraft-Launcher.slnx." >&2
  exit 1
fi

printf '[PASS] All %s test projects are registered in the solution.\n' "${#discovered[@]}"
