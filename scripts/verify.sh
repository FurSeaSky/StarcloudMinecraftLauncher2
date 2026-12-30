#!/usr/bin/env bash
# 可复现验证脚本：构建 + 单元测试 + 真实 KernelEntry 进程的启动门禁端到端验证。
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"

pass() { printf '  [PASS] %s\n' "$1"; }
fail() { printf '  [FAIL] %s\n' "$1"; exit 1; }

echo "== 1. 构建 =="
dotnet build Starcloud-Minecraft-Launcher.slnx -c Debug --nologo -v q
pass "dotnet build 成功"

echo "== 1.1 C# 格式检查 =="
dotnet format whitespace Starcloud-Minecraft-Launcher.slnx --verify-no-changes --no-restore --include test/Starcloud.Zygote.Core.Tests/PluginIpcEndToEndTests.cs
pass "新增 IPC 集成测试格式检查通过"

echo "== 2. 单元测试 =="
timeout --signal=TERM --kill-after=10s 180s dotnet test Starcloud-Minecraft-Launcher.slnx -c Debug --no-build --nologo
pass "dotnet test 全部通过"

echo "== 2.1 插件 Manifest 生成与部署脚本测试 =="
bash scripts/tests/plugin-manifest-scripts.test.sh
pass "插件 Manifest 脚本测试完成"

echo "== 2.2 插件 dotnet publish 与实际部署集成测试 =="
bash scripts/tests/deploy-plugin.test.sh
pass "插件 publish 与部署集成测试完成"

echo "== 3. Issue #11：用户级 IDE 配置未跟踪且被忽略 =="
if git ls-files -- '*.user' '*.DotSettings.user' '*.suo' '.vs/*' | grep -q .; then
  fail "仍有跟踪的用户级 IDE 配置文件"
fi
pass "git ls-files 无用户级 IDE 配置"
for f in foo.user foo.DotSettings.user foo.suo .vs/x; do
  git check-ignore -q "$f" || fail ".gitignore 未忽略 $f"
done
pass ".gitignore 忽略 *.user / *.DotSettings.user / *.suo / .vs/"

echo "== 4. Issue #13：KernelCore 不引用 Zygote 实现工程 =="
if grep -q 'Starcloud.Zygote.csproj' src/Starcloud.KernelCore/Starcloud.KernelCore.csproj; then
  fail "KernelCore.csproj 仍引用 Starcloud.Zygote"
fi
pass "KernelCore.csproj 无 Starcloud.Zygote 项目引用"

echo "== 5. Issue #12：README 不再引用已删除工程 =="
for stale in 'Starcloud.UI.Host' 'ServiceZygote' 'Frontend.Abstractions'; do
  if grep -q "$stale" README.md; then
    fail "README.md 仍提到已删除工程 $stale"
  fi
done
pass "README.md 不引用已删除工程"

echo "== 6. Issue #1：真实 KernelEntry 进程端到端门禁 =="
KERNEL_DLL="$ROOT/src/Starcloud.KernelEntry/bin/Debug/net10.0/Starcloud.KernelEntry.dll"
[ -f "$KERNEL_DLL" ] || fail "找不到 $KERNEL_DLL"
TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT
HELPER="$ROOT/test/Starcloud.KernelCore.Tests.Helper/bin/Debug/net10.0/Starcloud.KernelCore.Tests.Helper"
[ -f "$HELPER" ] || fail "找不到 helper：$HELPER"
printf '#!/bin/sh\nexec "%s" exits-after-ready "$@"\n' "$HELPER" > "$TMP/zygote-ok.sh"
printf '#!/bin/sh\nexec "%s" crash-after-ready "$@"\n' "$HELPER" > "$TMP/zygote-crash.sh"
chmod +x "$TMP/zygote-ok.sh" "$TMP/zygote-crash.sh"

run_kernel() {
  local name="$1"; shift
  local log="$TMP/$name.log"
  set +e
  HTTPS_PROXY=http://127.0.0.1:1 HTTP_PROXY=http://127.0.0.1:1 \\\n  https_proxy=http://127.0.0.1:1 http_proxy=http://127.0.0.1:1 \\\n    timeout --signal=TERM --kill-after=5s 20s dotnet "$KERNEL_DLL" "$@" >"$log" 2>&1
  CODE=$?
  set -e
  cat "$log"
}

echo "-- 6a 正常放行（检查失败按 ContinueLaunch，Zygote 就绪后退出 0）"
run_kernel a --data-root "$TMP/a-data" --zygote "$TMP/zygote-ok.sh"
[ "$CODE" -eq 0 ] || fail "期望退出码 0，实际 $CODE"
grep -q 'Zygote 已正常退出' "$TMP/a.log" || fail "日志缺少正常退出记录"
pass "放行路径退出码 0"

echo "-- 6b 意外退出传播"
run_kernel b --data-root "$TMP/b-data" --zygote "$TMP/zygote-crash.sh"
[ "$CODE" -eq 32 ] || fail "期望退出码 32，实际 $CODE"
pass "Zygote 意外退出映射为 32"

echo "-- 6c 启动失败传播"
run_kernel c --data-root "$TMP/c-data" --zygote "$TMP/does-not-exist"
[ "$CODE" -eq 30 ] || fail "期望退出码 30，实际 $CODE"
pass "Zygote 启动失败映射为 30"

echo "-- 6d 已确认强制更新未安装时阻断（即使更新检查失败）"
mkdir -p "$TMP/d-data/update"
cat > "$TMP/d-data/update/pending-mandatory.json" <<'JSON'
{
  "Manifest": {
    "version": "9.9.9",
    "component": "Kernel",
    "severity": "Hotfix",
    "minimumAllowedVersion": "0.1.0",
    "downloadUrl": "https://starcloudfur.cn/downloads/definitely-missing.zip",
    "sha256": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
    "size": 100,
    "notes": "pending",
    "targetPlatform": "any"
  },
  "RecordedAt": "2026-01-01T00:00:00+00:00"
}
JSON
HTTPS_PROXY=http://127.0.0.1:1 HTTP_PROXY=http://127.0.0.1:1 \
  run_kernel d --data-root "$TMP/d-data" --zygote "$TMP/zygote-ok.sh"
[ "$CODE" -eq 20 ] || fail "期望退出码 20，实际 $CODE"
grep -q '更新门禁阻止启动 Zygote' "$TMP/d.log" || fail "日志缺少门禁阻断记录"
[ -f "$TMP/d-data/update/pending-mandatory.json" ] || fail "强制更新门禁记录被错误清除"
pass "强制更新未安装时阻断并保留门禁记录"

echo
echo "全部验证通过。"
