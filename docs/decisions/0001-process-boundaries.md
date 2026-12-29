# ADR-0001: Kernel 与 Zygote 的进程边界与启动契约

- 状态：Accepted
- 日期：2026-12-27
- 关联 Issue：#13
- 替代 / 被替代：就绪握手部分被 [ADR-0003](0003-ipc-socket-transport.md) 替代；其余进程边界与依赖方向决策仍有效。

## 背景

`fc33825` 清理旧实现后，`Starcloud.KernelCore` 仍然直接 `ProjectReference` `Starcloud.Zygote` 工程，Kernel 与 Zygote 的进程边界没有实际落地：Kernel 可以在进程内编译引用 Zygote 的类型，而不是通过可执行文件路径和进程协议启动 Zygote。同时 Kernel 尚未具备对 Zygote 启动失败、超时和意外退出的检测与明确处理。

架构硬约束要求 Kernel 保持最小监督进程，不承载插件管理逻辑；Kernel 与 Zygote 跨进程共享的内容只能放在稳定契约/协议层，不得引用 Zygote 内部实现。

## 决策驱动因素

- KernelCore 不得直接引用 Zygote 实现工程，避免进程边界在编译期被绕过。
- Kernel 只能通过可执行文件路径、启动参数和进程协议启动 Zygote。
- 需要检测并区分启动失败、启动超时、就绪前退出、启动后意外退出、正常退出和取消。
- 契约必须可版本化，接收端校验就绪握手内容。
- 需要自动化检查防止 Kernel 重新引用 Zygote 实现层。
- 命名与完整监督/重启策略仍有 TBD，但当前最小边界必须可验证。

## 考虑过的方案

### 方案 A：KernelCore 直接引用 Zygote 工程（原状）

实现简单，但类型可在进程内直接共享，进程边界无法在编译期约束，也容易让 Kernel 逐渐依赖 Zygote 内部实现。不采用。

### 方案 B：共享代码放在独立契约工程，Kernel 通过进程启动与握手监督 Zygote

新增 `Starcloud.Zygote.Contracts` 承载最小进程协议，Kernel 通过 `ProcessStartInfo` 启动 Zygote 可执行文件，并在标准输出上等待就绪握手。代价是需要显式维护启动参数、握手版本和进程状态机，但边界清晰、可测试。采用。

### 方案 C：把进程协议放进 Zygote 工程，Kernel 仅引用其契约命名空间

仍会产生对 Zygote 实现工程的项目引用，无法通过依赖检查约束。不采用。

## 决策

- `Starcloud.Zygote` 是独立可执行程序（`Exe`）；当前仅实现进程就绪握手，插件系统尚未实现。
- 新增 `Starcloud.Zygote.Contracts` 工程，定义版本化契约 `ZygoteProcessProtocol`：
  - 协议版本常量 `Version = 1`；
  - 就绪行 `STARCLOUD_ZYGOTE_READY 1`（`ReadyMarker` + 版本）输出到 Zygote 标准输出并刷新；
  - 启动参数 `--data-root` 传递数据目录；
  - 提供 `ReadyLine` 与 `IsReadyLine` 供双方校验。
- `Starcloud.KernelCore` 移除对 `Starcloud.Zygote` 的 `ProjectReference`，改为引用 `Starcloud.Zygote.Contracts`、`Starcloud.Updater.Contracts` 和 `depends/Starcloud.Logger`。
- `Starcloud.KernelEntry` 作为 Kernel 可执行入口，依赖 `KernelCore`、`depends/Starcloud.Dialog`、`depends/Starcloud.Logger` 和 Avalonia 包；它不引用 Zygote 实现工程。
- Kernel 侧新增 `Starcloud.KernelCore.Supervision`：
  - `ZygoteStartOptions` 描述可执行文件路径、参数、工作目录和启动超时（默认 15 秒）；
  - `ZygoteProcessSupervisor.StartAsync` 启动 Zygote 子进程并逐行读取标准输出，直到匹配就绪行；标准错误和后续标准输出由后台任务持续排空，避免管道阻塞；
  - 结果状态区分 `Running`、`LaunchFailed`、`StartupTimedOut`、`ExitedBeforeReady`；
  - 超时或外部取消时终止子进程树；`ZygoteProcessHandle` 提供退出等待、退出码和强制终止；
  - Kernel 运行结果通过 `KernelRunOutcome` 与 `KernelExitCodes` 区分：正常退出、更新交接、被更新门禁阻止、启动失败、启动超时、意外退出和取消。
- `Starcloud.Updater` 是独立可执行程序；`Starcloud.Updater.Contracts` 定义 `UpdaterRequest`、`UpdaterResult`、`UpdaterProtocol`（版本化选项与退出码）及 `UpdaterResultFile`。两者均不引用 Kernel 或 Zygote 实现工程。
- 依赖方向约束更新为：`KernelCore → Zygote.Contracts`（进程启动与监督协议）、`KernelCore → Updater.Contracts`、`Updater → Updater.Contracts`。`KernelCore` 不得引用 `Starcloud.Zygote` 实现工程，也不得编译引用 `Starcloud.Zygote` 实现命名空间。
- 新增架构测试 `ArchitectureBoundaryTests` 防止回退：检查 `Starcloud.KernelCore.csproj` 不引用 `Starcloud.Zygote`、KernelCore 源码不导入 Zygote 实现命名空间、Updater/Contracts 工程不引用 Kernel 或 Zygote 实现。
- 未选择：在 Kernel 进程内加载 Zygote；让 KernelCore 引用 Zygote 的运行时类型；在本次变更中确定完整 Zygote 监督重启策略。

## 后果

- Kernel 与 Zygote 之间只通过进程边界交互，跨进程共享仅限版本化契约。
- Kernel 能在启动阶段检测启动失败、超时和就绪前退出，并在启动后观测退出码。
- 跨进程启动参数与就绪握手需要随协议演进维护版本；协议变更必须升级版本并保留兼容策略。
- 当前仅实现就绪握手，没有跨进程业务 IPC；完整 IPC 协议 TBD。
- Zygote 崩溃后的重启策略（最大重试、退避、连续崩溃、安全模式）仍为 TBD，当前 Kernel 在 Zygote 非正常退出后返回失败并以非零退出码结束，不实现无限快速重启。
- 文档中的 Kernel 项目名仍为 TBD；当前实现使用 `Starcloud.KernelCore` / `Starcloud.KernelEntry`。

## 验证与后续工作

- 已实现测试：`ZygoteProcessSupervisorTests` 覆盖缺失/空可执行路径、就绪前退出（退出码与 stderr）、启动超时、就绪后运行与退出码、外部取消；`KernelLauncherOutcomeTests` 覆盖正常退出、意外退出、启动失败和超时；`ArchitectureBoundaryTests` 覆盖依赖方向和命名空间检查。
- 构建与测试：`dotnet build Starcloud-Minecraft-Launcher.slnx -c Debug`、`dotnet test Starcloud-Minecraft-Launcher.slnx -c Debug`。
- 后续：Issue #10（Kernel → Zygote 多进程启动集成测试）、Kernel 完整监督/崩溃重启/诊断策略（独立 Issue）、Zygote 插件系统实现、跨进程业务 IPC 协议与版本策略 TBD。
