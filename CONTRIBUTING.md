# 贡献指南

本文定义 Starcloud Minecraft Launcher 2 的分支、提交和 Pull Request 协作流程。代码与架构要求见根目录 [AGENTS.md](AGENTS.md)；目标架构见 [docs/项目架构说明.md](docs/项目架构说明.md)。

## 1. 开始修改前

1. 确认当前工作位于 `FurSeaSky/StarcloudMinecraftLauncher2`，不要把业务母本仓库当作新项目的开发目标。
2. 阅读 AGENTS.md 和与任务相关的架构/契约文档。
3. 检查工作区和目标分支状态，避免覆盖他人未提交的改动。
4. 对跨进程、公共契约、安全、更新或架构边界变更，先建立 Issue 或在现有 Issue 中明确范围、方案和验收条件。
5. 对仍为 TBD 的事项，先提出决策，不要在实现中悄悄定案。

## 2. 分支约定

默认分支为 `master`。除文档拼写等极小且仓库明确允许直接提交的维护操作外，建议通过短期分支提交变更并发起 Pull Request。

建议分支前缀：

| 前缀 | 用途 | 示例 |
|---|---|---|
| `feat/` | 新功能 | `feat/plugin-manifest-validation` |
| `fix/` | 缺陷修复 | `fix/zygote-startup-timeout` |
| `docs/` | 文档 | `docs/architecture-readme` |
| `refactor/` | 不改变外部行为的重构 | `refactor/plugin-registry` |
| `test/` | 测试 | `test/ipc-contract-cases` |
| `chore/` | 工具链或维护任务 | `chore/update-sdk` |

分支名使用小写英文和连字符，避免空格及无意义的个人标识。一个分支尽量只处理一个主题。

## 3. Commit 规范

建议采用 Conventional Commits：

```text
<type>(<scope>): <简短描述>
```

常用 type：

- `feat`：新增功能。
- `fix`：修复缺陷。
- `docs`：文档变更。
- `refactor`：重构，不改变预期外部行为。
- `test`：测试新增或调整。
- `build`：构建系统或依赖配置。
- `ci`：CI 工作流。
- `chore`：其他维护工作。
- `perf`：性能优化。

示例：

```text
feat(zygote): validate required plugin dependencies
fix(kernel): block startup when hotfix installation fails
docs(architecture): clarify runtime process boundaries
test(ipc): cover protocol version mismatch
```

要求：

- 使用祈使式或清晰动作描述，避免“update”“修改一下”等模糊信息。
- 一个 commit 尽量表达一个完整、可理解的逻辑改动。
- 不提交构建产物、临时文件、密钥、Token 或本地环境配置。
- 不通过 amend、force push 或重写共享历史影响他人工作，除非维护者明确同意。

## 4. Pull Request

PR 应包含：

- **目的**：解决什么问题，关联哪个 Issue。
- **方案**：关键实现思路，以及为什么符合现有架构。
- **影响面**：涉及哪些进程、工程、公共契约和用户可见行为。
- **验证**：实际执行的构建、测试和人工验证命令及结果。
- **风险**：兼容性、安全、更新、数据迁移和回滚影响。
- **文档**：是否同步更新 README、架构说明、契约文档或 ADR。

PR 检查清单：

- [ ] 改动范围与任务目标一致，没有无关重构。
- [ ] 没有破坏 Kernel / Zygote / Runtime / UI Host 的职责边界。
- [ ] 公共契约和协议变更已评估兼容性。
- [ ] 新增或修改的关键行为有测试覆盖。
- [ ] 已运行适用的构建和测试；未运行的项目已说明原因。
- [ ] 架构决策已更新 ADR，TBD 没有被擅自当作已确认方案。
- [ ] 没有提交密钥、凭据、个人数据或构建产物。

涉及架构边界、安全模型、IPC 协议、插件 API、更新机制或数据格式的 PR，必须先有对应 ADR（Proposed 也可用于评审；合并前应明确其最终状态）。

## 5. 合并与发布

- 未通过必要构建/测试的变更不应合并，除非维护者明确记录例外原因。
- 不把未经验证的跨平台能力写成已支持。
- 版本号、发布渠道、变更日志、签名和发布产物流程尚未在本仓库定案；在正式发布规范建立前，不要自行宣称某个分支或标签具有正式发布含义。
- 发布、推送到受保护分支、覆盖发布产物和改写历史等操作，必须遵循仓库权限和维护者明确授权。

## 6. 规范优先级

发生冲突时：

1. 安全与数据完整性要求；
2. 已接受的架构决策记录（ADR）；
3. 根目录 AGENTS.md；
4. 项目架构说明与具体契约文档；
5. 本贡献指南；
6. 一般代码风格偏好。

如果发现上述内容相互矛盾，应先提出问题并修正文档，不要选择最方便实现的一条默默执行。
