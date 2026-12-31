# Starcloud Minecraft Launcher 2

Starcloud Minecraft Launcher 的新一代重构项目。项目以原 Starcloud Minecraft Launcher 作为**业务母本**，重新设计进程边界、插件管理和前端宿主，目标是构建一个由 Kernel 监督、由 Zygote 管理插件、支持多语言运行时的模块化启动器。

> **项目状态：早期重构 / 架构与基础工程持续建设中。**
> 当前仓库中的工程和代码是实际实现状态；`docs/项目架构说明.md` 描述的是目标架构，其中标记为 TBD 的部分尚未形成最终决策。请勿将规划中的能力误认为已经实现。

## 项目目标

- 将插件发现、依赖解析、注册、生命周期和跨插件通信集中到 Zygote。
- 让 Kernel 保持最小化，只负责更新门禁、启动和监督 Zygote、崩溃诊断与恢复。
- 支持多种插件执行环境：C# 插件运行于 Zygote 进程内；JavaScript 和 Python 各由独立 Runtime 子进程承载。
- 将 UI 作为由 Zygote 管理的前端插件，实际界面运行在独立 UI Host 进程中。
- 通过稳定、语言无关的插件契约降低插件之间的耦合。
- 在保留原启动器成熟业务行为的前提下，逐步迁移业务能力，而不是照搬旧项目的进程和程序集边界。

## 总体架构

```text
                         Kernel
                更新检查 / 启动 / 监督 / 恢复
                           |
                           | 启动、监控、重启
                           v
                         Zygote
        插件发现 / Manifest 校验 / 依赖解析 / 生命周期
                统一通信中心 / Runtime 协调
                  /          |          \
                 /           |           \
        C# Plugin Host   JS Runtime   Python Runtime
        （同进程）        （子进程）     （子进程）

                    Frontend Plugin（UI）
                           |
                           | IPC
                           v
                         UI Host
                        （子进程）
```

### 组件职责

| 组件 | 主要职责 | 明确边界 |
|---|---|---|
| Kernel | 更新检查、启动和监督 Zygote、收集崩溃诊断、按策略重启或恢复 | 不扫描插件、不解析依赖、不管理插件生命周期 |
| Zygote | 插件发现、Manifest 校验、依赖解析、注册、生命周期、通信中心、运行时协调 | 不实现具体 UI，不把脚本加载进自身进程 |
| C# Plugin Host | 在 Zygote 进程内加载和运行 C# 插件 | C# 插件必须遵循统一插件契约 |
| JS Runtime | 在独立进程中执行多个 JavaScript 插件 | 由 Zygote 管理，不应因自身崩溃拖垮 Zygote 或 Python Runtime |
| Python Runtime | 在独立进程中执行多个 Python 插件 | 由 Zygote 管理，不应因自身崩溃拖垮 Zygote 或 JS Runtime |
| Frontend Plugin | 作为插件启动、监督 UI Host，并转发前端请求与系统事件 | 不把 Avalonia 等 UI 技术引入 Zygote 核心 |
| UI Host | 承载具体界面和用户交互 | 通过前端 IPC 契约访问系统能力，不直接访问插件内部对象 |

插件之间不直接依赖彼此的实现。跨插件服务调用和事件经由 Zygote 的统一通信中心协调；IPC 是进程间传输机制，不应与上层业务服务契约混为一谈。

### 已确认的关键行为

- C# 插件在 Zygote 进程内运行；JavaScript、Python 各使用独立 Runtime 子进程，每个 Runtime 可承载多个同语言插件。
- 插件依赖区分 Required 和 Optional，并考虑版本约束、循环检测与拓扑排序。
- 插件安装、更新、启用、禁用等状态变更采用 **Desired State / Actual State** 模型，在下一次 Zygote 启动时应用；不把热加载作为基础保证。
- **每次 Kernel 入口函数被调用时，先执行更新检查；检查完成并满足更新策略后，才允许进入 Zygote 启动流程。**
- Kernel Hotfix 必须在启动 Zygote 之前完成安装；Hotfix 未完成时不得继续启动 Zygote。

### 尚未定案的设计

IPC 传输技术与序列化格式、插件 Manifest 最终 Schema、插件包格式、签名与权限策略、C# 插件隔离策略、UI/CLI 共存规则、运行时重启与恢复细节等仍以架构文档中的 TBD 为准。不要在实现或文档中擅自把候选方案写成最终决定。

## 当前仓库结构

以下是当前解决方案（`Starcloud-Minecraft-Launcher.slnx`）中已经登记的工程与实际目录结构。仓库仍处于早期重构阶段，多数工程只是骨架或占位，不代表目标架构已经全部实现：

```text
.
├── docs/
│   ├── 项目架构说明.md
│   └── decisions/
│       ├── README.md
│       ├── 0001-process-boundaries.md
│       ├── 0002-kernel-update-gate.md
│       └── 0003-ipc-socket-transport.md
├── src/
│   ├── Starcloud.KernelCore/          # 逻辑 Kernel：更新检查门禁、Zygote 进程启动监督、恢复
│   ├── Starcloud.KernelEntry/         # Kernel 可执行入口（当前启动入口）
│   ├── Starcloud.Ipc/                 # Unix Domain Socket + 长度前缀 JSON IPC 传输层
│   ├── Starcloud.Zygote/              # Zygote 可执行程序：插件发现/校验/依赖解析/生命周期/通信中心
│   ├── Starcloud.Zygote.Contracts/    # Kernel↔Zygote 版本化进程控制协议（握手、关闭）
│   ├── Starcloud.Plugin.Abstractions/ # 插件契约：清单、生命周期、服务、事件、IPC
│   ├── Starcloud.Plugin.BasePlugin/   # 插件基类（生命周期状态与默认日志
│   ├── Starcloud.Plugin.TestPlugin/   # 可运行的 C# 示例/回归测试插件
│   ├── Starcloud.Updater/             # 独立更新器（等待 Kernel 退出后替换文件、失败回滚、重启）
│   ├── Starcloud.Updater.Contracts/   # 独立更新器进程参数、结果与协议
│   ├── Starcloud.Plugin.UI.Front/     # 前端 UI 插件骨架（Avalonia 入口，未接入 Zygote）
│   └── depends/
│       ├── Starcloud.Dialog/          # Avalonia 对话框工具
│       └── Starcloud.Logger/          # 控制台/文件日志
├── test/
│   ├── Starcloud.KernelCore.Tests/    # Kernel 更新门禁、进程监督、更新器与架构边界测试
│   ├── Starcloud.KernelCore.Tests.Helper/ # 测试用模拟 Zygote 进程（socket 控制协议）
│   ├── Starcloud.Zygote.Core.Tests/   # Zygote 插件系统、Ipc 传输与协议测试
│   └── Starcloud.Zygote.Core.Tests.HelperPlugin/ # 测试用 C# 插件
├── Starcloud-Minecraft-Launcher.slnx
├── Directory.Packages.props
└── global.json
```

说明：

- 解决方案当前只登记上述工程。部分历史源码目录（例如 `src/Starcloud.Kernel/`）仍可能留存，但不属于当前构建目标，也不应作为新架构实现依据。旧的未登记测试工程已清理；测试工程范围以 [测试套件范围](docs/testing-scope.md) 为准。
- `Starcloud.KernelCore` 不直接引用 `Starcloud.Zygote` 实现工程，跨进程契约通过 `Starcloud.Zygote.Contracts` / `Starcloud.Updater.Contracts` 传递；详见 ADR-0001。
- Kernel 更新检查、强制门禁与独立更新器事务的当前实现边界见 ADR-0002；Kernel↔Zygote 与插件 IPC 的传输与协议决策见 ADR-0003（Unix Domain Socket + 长度前缀 JSON 帧）。尚未实现的 TBD 内容（离线缓存策略、完整监督重启、JS/Python Runtime、前端接入等）不在本文档中描述为已完成。

目录和工程会随着重构推进而变化。新增工程前先判断它属于监督层、插件管理核心、公共契约、Runtime、前端插件还是 Host，避免仅按技术类型堆叠项目。

## 技术栈

当前工程文件体现的主要技术选择：

- **.NET**：目标框架为 .NET 10（`net10.0`）。
- **SDK**：由根目录 `global.json` 指定 .NET SDK 10.0.100，并允许向更高主版本滚动（`latestMajor`）。
- **依赖版本管理**：根目录 `Directory.Packages.props` 集中管理包版本（Central Package Management）。
- **UI 相关**：`Starcloud.KernelEntry`、`Starcloud.Plugin.UI.Front`、`depends/Starcloud.Dialog` 当前引用 Avalonia 12.1.6。
- **测试**：`test/Starcloud.KernelCore.Tests` 与 `test/Starcloud.Zygote.Core.Tests` 使用 xunit 2.9.2 与 Microsoft.NET.Test.Sdk 17.11.1。

`Directory.Packages.props` 中仍保留部分尚未接入当前工程的包版本声明，实际使用情况以各 `.csproj` 为准。依赖版本以项目文件为准；不要仅为追新而无理由升级核心依赖。

## 快速开始

### 环境要求

- 安装 .NET 10 SDK；具体 SDK 选择规则见根目录 `global.json`。
- 使用支持 .NET 10 的 IDE 或命令行环境。
- 首次构建需要能够访问配置的 NuGet 包源。

### 构建

在仓库根目录执行：

```bash
dotnet restore Starcloud-Minecraft-Launcher.slnx
dotnet build Starcloud-Minecraft-Launcher.slnx -c Debug
```

### 测试

```bash
dotnet test Starcloud-Minecraft-Launcher.slnx -c Debug
```

### 一键验证（构建 + 测试 + 真实进程门禁）

```bash
bash scripts/verify.sh
```

脚本在 Linux 上依次执行：构建、单元测试、Issue #11 的跟踪文件/忽略规则检查、Issue #13 的 KernelCore 依赖检查、Issue #12 的 README 旧工程检查，以及真实 `Starcloud.KernelEntry` 进程的四条端到端路径（正常放行退出码 0、Zygote 意外退出 32、Zygote 启动失败 30、已确认强制更新未安装时阻断 20 并保留门禁文件）。

### 启动 Kernel（当前入口）

```bash
dotnet build Starcloud-Minecraft-Launcher.slnx -c Debug
dotnet src/Starcloud.KernelEntry/bin/Debug/net10.0/Starcloud.KernelEntry.dll \
  --zygote src/Starcloud.Zygote/bin/Debug/net10.0/Starcloud.Zygote
```

当前 Kernel 会先执行更新检查与门禁判断，满足条件后启动 `--zygote` 指定的 `Starcloud.Zygote` 可执行程序，并通过 Unix Domain Socket 完成 `kernel.hello`/`zygote.ready` 握手；Zygote 随即扫描 `<data-root>/plugins` 下各插件目录的 `plugin.json`，校验 Manifest、解析依赖并启动 C# 插件，同时监听插件 IPC 端点（默认 `<data-root>/ipc/plugin-ipc.sock`（路径超过平台长度上限时回退临时目录，可通过 `--plugin-ipc-endpoint` 覆盖）；环境变量 `STARCLOUD_PLUGIN_IPC_ENDPOINT`、`STARCLOUD_PLUGIN_IPC_TOKEN`、`STARCLOUD_PLUGIN_IPC_TRANSPORT` 分别暴露插件端点、认证令牌和传输方式）。插件握手携带认证令牌，支持 socket 或共享内存高性能通道、断线重连以及幂等操作在重连后的未完成请求重试。C# 插件通过 `Starcloud.Plugin.BasePlugin` 继承并实现 `OnInitializeAsync`/`OnStartAsync`/`OnStopAsync`，插件间的服务调用与事件经由 Zygote 通信中心路由；Kernel 启动 Zygote 时传入 `--no-log-file`，将 Zygote 与插件的 stdout/stderr 聚合进 Kernel 的日志 `<data-root>/logs/yyyy-MM-dd.log` 并同时输出到控制台（见 [ADR-0005](docs/decisions/0005-kernel-log-aggregation.md)）；Zygote 单独运行时仍会自行写该日志文件。启动参数与环境变量（`--data-root`、`--channel`、`--zygote`、`--updater`、`STARCLOUD_DATA_ROOT`、`STARCLOUD_ZYGOTE_PATH`、`STARCLOUD_UPDATER_PATH`）见 `Starcloud.KernelCore/Update/KernelStartupOptions.cs`。

前端插件骨架可通过以下工程单独构建/查看（尚未接入 Zygote）：

```bash
dotnet build src/Starcloud.Plugin.UI.Front/Starcloud.Plugin.UI.Front.csproj
```

以上命令是基于当前解决方案和工程文件给出的入口。随着启动链、进程监督和 Runtime 工程完善，完整启动方式可能调整。若某个平台或命令尚未验证，应明确记录验证环境与结果，不要把“可编译”描述为“已完成跨平台运行验证”。

## 原项目与本仓库的关系

- **本仓库是唯一的主开发目标**：所有新架构设计、代码修改、测试和 Issue 均以本仓库为准。
- **原仓库是业务母本**：仅在需要理解旧业务行为、旧插件接口、旧数据格式或迁移兼容性时参考。
- 原仓库的项目边界、类名和职责不能直接视为新架构的设计依据。尤其旧项目的 `Starcloud.Kernel` 曾承担插件内核职责，而新架构中的 Kernel 是监督进程，插件管理职责归 Zygote。
- 迁移优先保留已经验证的业务行为，再通过适配层迁移接口；不得为了复用旧代码而破坏新架构的进程边界和依赖方向。

业务母本：[xingmiaobjm/Starcloud-Minecraft-Launcher](https://github.com/xingmiaobjm/Starcloud-Minecraft-Launcher)

## 文档

- [项目架构说明](docs/项目架构说明.md)：目标架构、进程边界、组件职责、插件生命周期和 TBD 清单。
- [AGENTS.md](AGENTS.md)：适用于人类开发者和代码 Agent 的硬性工程约束与架构规范。
- [CONTRIBUTING.md](CONTRIBUTING.md)：分支、Commit、Pull Request 与合并流程。
- [测试套件范围](docs/testing-scope.md)：CI 实际执行的测试工程、Helper 工程和平台专项测试约束。
- [架构决策记录（ADR）](docs/decisions/README.md)：重要架构决策的记录方式与模板。
  - [ADR-0001: Kernel 与 Zygote 的进程边界与启动契约](docs/decisions/0001-process-boundaries.md)
  - [ADR-0002: Kernel 更新检查门禁与独立更新器事务](docs/decisions/0002-kernel-update-gate.md)
  - [ADR-0003: 使用 Unix Domain Socket 承载 Kernel↔Zygote 与插件 IPC](docs/decisions/0003-ipc-socket-transport.md)

## 开发原则

- 先确认职责和依赖边界，再实现功能。
- 优先做可验证的最小改动，不夹带无关重构。
- 不用假数据、空实现或吞异常制造“已完成”的假象。
- 公共契约变更必须同步考虑兼容性、调用方和测试。
- 关键行为必须有自动化测试；无法自动化验证的部分要说明人工验证步骤。
- 发现设计文档与代码不一致时，先确认是实现落后还是设计已变更，再同步更新文档。

## 许可证

本项目采用 [MIT License](LICENSE)。

## 插件 Manifest 生成与部署

C# 插件项目应在项目目录中维护唯一的 `plugin.json`。使用生成器创建 Manifest：

```bash
bash scripts/gen-json.sh src/MyPlugin
```

生成器按当前 Zygote 校验契约检查插件 ID、插件版本、API 版本、依赖 ID 和依赖版本范围。当前支持的插件 API 版本为 `1`。

将项目 Manifest 安装到 Zygote 插件根目录：

```bash
bash scripts/deploy-plugin-manifest.sh src/MyPlugin /path/to/data/plugins
```

脚本根据 Manifest 中的插件 ID 写入 `<plugins-root>/<plugin-id>/plugin.json`。默认拒绝覆盖已有文件；更新时显式传入 `--force`：

```bash
bash scripts/deploy-plugin-manifest.sh src/MyPlugin /path/to/data/plugins --force
```

该脚本只部署 Manifest，不构建或复制插件程序集及其依赖。对于 .NET 插件，仍需将构建/发布输出部署到同一插件目录，并确保 `runtime.entry` 指向实际 DLL。脚本测试由 `bash scripts/tests/plugin-manifest-scripts.test.sh` 执行，并已纳入 `scripts/verify.sh`。

