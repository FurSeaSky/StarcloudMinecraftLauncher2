<!--
PR 标题必须遵循仓库提交信息格式：
[type](change part)-message
示例：[feat](Kernel)-实现入口更新检查
-->

## 目的

<!-- 解决什么问题，关联哪个 Issue（例如 Closes #1）。 -->

## 方案

<!-- 关键实现思路，以及为什么符合现有架构。 -->

## 影响面

<!-- 涉及哪些进程、工程、公共契约和用户可见行为。 -->

## 验证

<!-- 写明实际执行的命令和结果；未执行的项说明原因。 -->

- [ ] `dotnet build Starcloud-Minecraft-Launcher.slnx -c Debug`
- [ ] `dotnet test Starcloud-Minecraft-Launcher.slnx -c Debug`
- [ ] `bash scripts/verify.sh`（涉及 Kernel 启动门禁或验证脚本时）
- 其他验证：

## 风险与回滚

<!-- 兼容性、安全、更新、数据迁移和回滚影响。 -->

## 文档与 ADR

<!-- 是否同步更新 README、架构说明、契约文档或 ADR。 -->

## 检查清单

- [ ] PR 标题符合 `[type](change part)-message` 格式。
- [ ] 改动范围与任务目标一致，没有无关重构。
- [ ] 没有破坏 Kernel / Zygote / Runtime / UI Host 的职责边界。
- [ ] 公共契约和协议变更已评估兼容性。
- [ ] 新增或修改的关键行为有测试覆盖。
- [ ] 已运行适用的构建和测试；未运行的项目已说明原因。
- [ ] 架构决策已更新 ADR，TBD 没有被擅自当作已确认方案。
- [ ] 涉及架构边界、安全模型、IPC 协议、插件 API、更新机制或数据格式时，已有对应 ADR。
- [ ] 没有提交密钥、凭据、个人数据或构建产物。
