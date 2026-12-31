#!/usr/bin/env bash
# Linux 维护脚本：构建、单元测试、shell 部署脚本与仓库约束检查。 KernelEntry 进程验证由共享 .NET 测试跨平台执行。
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"

pass() { printf '  [PASS] %s\n' "$1"; }
fail() { printf '  [FAIL] %s\n' "$1"; exit 1; }

echo "== 1. 构建 =="
dotnet build Starcloud-Minecraft-Launcher.slnx -c Debug --nologo -v q
pass "dotnet build 成功"

echo "== 1.1 C# 格式检查 =="
dotnet format whitespace Starcloud-Minecraft-Launcher.slnx --verify-no-changes --no-restore
pass "解决方案 C# 格式检查通过"

echo "== 1.2 测试工程登记检查 =="
bash scripts/check-test-scope.sh
pass "测试工程全部登记在 Solution"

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

echo
 echo "KernelEntry 跨平台进程生命周期验证由 Starcloud.KernelCore.Tests 统一执行。"
echo "全部验证通过。"
