#!/usr/bin/env bash
set -Eeuo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
GENERATOR="$ROOT/scripts/gen-json.sh"
DEPLOYER="$ROOT/scripts/deploy-plugin-manifest.sh"
TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT
command -v jq >/dev/null 2>&1 || {
    echo "[FAIL] jq 未安装，无法执行 Manifest 脚本测试。" >&2
    exit 1
}
pass() { printf '[PASS] %s\n' "$1"; }
fail() { printf '[FAIL] %s\n' "$1" >&2; exit 1; }

mkdir -p "$TMP/generated"
printf 'generated.test\nGenerated Test\n1.0.0\n\n\n1\nTest.dll\nn\nn\nn\n' |
    "$GENERATOR" "$TMP/generated" >/dev/null
jq -e '.id == "generated.test" and .apiVersion == "1" and .runtime.entry == "Test.dll"' "$TMP/generated/plugin.json" >/dev/null ||
    fail "Manifest 生成内容不正确"
pass "生成器默认 API 版本与运行时契约一致"

mkdir -p "$TMP/bad-api"
if printf 'bad.api\nBad API\n1.0.0\n1.0\nDescription\n1\nPlugin.dll\n' |
    "$GENERATOR" "$TMP/bad-api" >/dev/null 2>&1; then
    fail "生成器接受了不支持的 API 版本"
fi
[[ ! -e "$TMP/bad-api/plugin.json" ]] || fail "无效 API 版本仍生成了文件"
pass "生成器拒绝不支持的 API 版本"

mkdir -p "$TMP/bad-dependency"
if printf 'valid.plugin\nValid\n1.0.0\n1\nDescription\n1\nPlugin.dll\ny\nBAD ID\n' |
    "$GENERATOR" "$TMP/bad-dependency" >/dev/null 2>&1; then
    fail "生成器接受了非法依赖 ID"
fi
[[ ! -e "$TMP/bad-dependency/plugin.json" ]] || fail "非法依赖 ID 仍生成了文件"
pass "生成器拒绝非法依赖 ID"

mkdir -p "$TMP/bad-dependency-range"
if printf 'valid.plugin\nValid\n1.0.0\n1\nDescription\n1\nPlugin.dll\ny\ndep.plugin\n>=oops\n' |
    "$GENERATOR" "$TMP/bad-dependency-range" >/dev/null 2>&1; then
    fail "生成器接受了非法依赖版本范围"
fi
[[ ! -e "$TMP/bad-dependency-range/plugin.json" ]] || fail "非法依赖版本范围仍生成了文件"
pass "生成器拒绝非法依赖版本范围"

mkdir -p "$TMP/project"
cp "$ROOT/src/Starcloud.Plugin.TestPlugin/plugin.json" "$TMP/project/plugin.json"
"$DEPLOYER" "$TMP/project" "$TMP/plugins" >/dev/null
DEST="$TMP/plugins/starcloud.test-plugin/plugin.json"
[[ -f "$DEST" ]] || fail "部署目标文件不存在"
cmp -s "$TMP/project/plugin.json" "$DEST" || fail "部署内容与项目 Manifest 不一致"
pass "部署脚本按插件 ID 安装项目 Manifest"

printf 'keep-me\n' > "$TMP/project/plugin.json"
if "$DEPLOYER" "$TMP/project" "$TMP/plugins" >/dev/null 2>&1; then
    fail "部署脚本默认覆盖已有 Manifest"
fi
jq -e '.id == "starcloud.test-plugin"' "$DEST" >/dev/null || fail "拒绝覆盖后目标文件损坏"
pass "部署脚本默认拒绝覆盖"

if "$DEPLOYER" "$TMP/project" "$TMP/plugins" --force >/dev/null 2>&1; then
    fail "部署脚本接受了无效 JSON"
fi
cp "$ROOT/src/Starcloud.Plugin.TestPlugin/plugin.json" "$TMP/project/plugin.json"
jq '.description = "updated"' "$TMP/project/plugin.json" > "$TMP/project/updated.json"
mv "$TMP/project/updated.json" "$TMP/project/plugin.json"
"$DEPLOYER" "$TMP/project" "$TMP/plugins" --force >/dev/null
jq -e '.description == "updated"' "$DEST" >/dev/null || fail "--force 未更新目标 Manifest"
pass "部署脚本 --force 替换已有 Manifest"

jq '.id = "../escape"' "$TMP/project/plugin.json" > "$TMP/project/invalid.json"
mv "$TMP/project/invalid.json" "$TMP/project/plugin.json"
if "$DEPLOYER" "$TMP/project" "$TMP/plugins" --force >/dev/null 2>&1; then
    fail "部署脚本接受了路径穿越插件 ID"
fi
[[ ! -e "$TMP/escape/plugin.json" ]] || fail "非法插件 ID 写出了插件根目录"
pass "部署脚本拒绝路径穿越插件 ID"

# 不允许将插件 ID 对应目录通过符号链接导出插件根目录。
cp "$ROOT/src/Starcloud.Plugin.TestPlugin/plugin.json" "$TMP/project/plugin.json"
mkdir -p "$TMP/symlink-root" "$TMP/outside"
ln -s "$TMP/outside" "$TMP/symlink-root/starcloud.test-plugin"
if "$DEPLOYER" "$TMP/project" "$TMP/symlink-root" >/dev/null 2>&1; then
    fail "部署脚本接受了符号链接插件目录"
fi
pass "部署脚本拒绝符号链接插件目录"

# API 版本必须与当前运行时支持范围一致。
jq '.apiVersion = "1.0"' "$TMP/project/plugin.json" > "$TMP/project/invalid.json"
mv "$TMP/project/invalid.json" "$TMP/project/plugin.json"
if "$DEPLOYER" "$TMP/project" "$TMP/plugins" --force >/dev/null 2>&1; then
    fail "部署脚本接受了不支持的 API 版本"
fi
pass "部署脚本拒绝不支持的 API 版本"

echo "Manifest 脚本测试全部通过。"
