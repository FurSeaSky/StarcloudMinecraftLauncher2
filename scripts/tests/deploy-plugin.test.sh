#!/usr/bin/env bash
set -Eeuo pipefail
ROOT="$(cd "$(dirname "\${BASH_SOURCE[0]}")/../.." && pwd)"
TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT
PLUGINS="$TMP/plugins"
DEPLOY="$ROOT/scripts/deploy-plugin.sh"
PROJECT="$ROOT/src/Starcloud.Plugin.TestPlugin"
fail() { echo "[FAIL] $*" >&2; exit 1; }
pass() { echo "[PASS] $*"; }
echo "== TestPlugin publish + deployment script integration =="
bash "$DEPLOY" "$PROJECT" "$PLUGINS" --configuration Release
TARGET="$PLUGINS/starcloud.test-plugin"
[[ -f "$TARGET/plugin.json" ]] || fail "plugin.json missing"
[[ -f "$TARGET/Starcloud.Plugin.TestPlugin.dll" ]] || fail "entry assembly missing"
[[ -f "$TARGET/Starcloud.Plugin.BasePlugin.dll" ]] || fail "BasePlugin dependency missing"
compgen -G "$TARGET/*.deps.json" >/dev/null || fail ".deps.json missing"
jq -e '.id == "starcloud.test-plugin" and .runtime.entry == "Starcloud.Plugin.TestPlugin.dll"' "$TARGET/plugin.json" >/dev/null || fail "deployed manifest does not match TestPlugin"
pass "publish output, manifest and transitive BasePlugin dependency deployed"
if bash "$DEPLOY" "$PROJECT" "$PLUGINS" --configuration Release >/dev/null 2>&1; then
  fail "deployment unexpectedly overwrote an existing plugin without --force"
fi
pass "existing plugin is protected by default"
bash "$DEPLOY" "$PROJECT" "$PLUGINS" --configuration Release --force
[[ -f "$TARGET/Starcloud.Plugin.TestPlugin.dll" ]] || fail "entry assembly missing after --force replacement"
[[ -f "$TARGET/plugin.json" ]] || fail "manifest missing after --force replacement"
[[ "$(find "$PLUGINS" -mindepth 1 -maxdepth 1 -type d | wc -l | tr -d ' ')" == "1" ]] || fail "unexpected extra plugin/staging directories remain"
pass "--force replacement completed without leaving staging/backup directories"
echo "Deployment integration tests passed."
