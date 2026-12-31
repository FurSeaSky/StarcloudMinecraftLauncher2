#!/usr/bin/env bash
set -Eeuo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"

tmp_dir="$(mktemp -d)"
trap 'rm -rf "$tmp_dir"' EXIT

find test -type f -name '*.Tests.csproj' -print | LC_ALL=C sort > "$tmp_dir/discovered"
grep -oE 'Path="[^"]+\.Tests\.csproj"' Starcloud-Minecraft-Launcher.slnx |
  sed -E 's/^Path="([^"]+)"$/\1/' |
  LC_ALL=C sort > "$tmp_dir/registered" || true

if [[ ! -s "$tmp_dir/discovered" ]]; then
  echo "[FAIL] No test projects found under test/." >&2
  exit 1
fi

if [[ ! -s "$tmp_dir/registered" ]]; then
  echo "[FAIL] No test projects are registered in Starcloud-Minecraft-Launcher.slnx." >&2
  exit 1
fi

if ! diff -u "$tmp_dir/discovered" "$tmp_dir/registered"; then
  echo "[FAIL] Every *.Tests.csproj must be registered in Starcloud-Minecraft-Launcher.slnx." >&2
  exit 1
fi

count="$(wc -l < "$tmp_dir/discovered" | tr -d '[:space:]')"
printf '[PASS] All %s test projects are registered in the solution.\n' "$count"
