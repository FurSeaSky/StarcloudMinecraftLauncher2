# ADR-0005: Kernel 聚合 Kernel、Zygote 与插件日志

- 状态：Accepted
- 日期：2026-12-30
- 关联 Issue：无
- 替代 / 被替代：补充 [ADR-0003](0003-ipc-socket-transport.md) 中 stdout/stderr 仅用于诊断的说明，不替代任何既有决策。

## 背景

Kernel、Zygote 与插件各自输出日志：Kernel 入口只写控制台（`WriteToFile=false`），Zygote 写 `<data-root>/logs/yyyy-MM-dd.log` 并输出控制台，插件通过 Zygote 的 `IZygoteLogger` 链输出。Kernel 启动 Zygote 时把子进程 stdout 和 stderr 重定向后丢弃（仅保留 stderr 截断缓存用于启动失败诊断），导致同一次启动的日志分散在不同终端/文件，调试时无法串联 Kernel、Zygote 与插件的事件。

## 决策驱动因素

- 一次 Kernel 启动的全部日志（Kernel 自身、Zygote、插件）应进入同一个文件并能同时在控制台看到。
- Kernel 是唯一监督进程，也是唯一知道 `<data-root>` 与子进程生命周期的组件，适合作为聚合点。
- Zygote 仍需支持脱离 Kernel 单独运行并自行写文件日志。
- 不能改变 Kernel↔Zygote 的 IPC 握手协议（socket 承载控制消息，不承载日志）。
- KernelCore 不得引用 Zygote 实现工程（ADR-0001），聚合只能基于 `Starcloud.Zygote.Contracts` 中的启动参数和输出行契约。

## 考虑过的方案

### 方案 A：Kernel 统一聚合（采用）

- Kernel 入口在解析参数后配置 `Logger` 同时写控制台和 `<data-root>/logs/yyyy-MM-dd.log`，运行结束前 `FlushAsync()`。
- Kernel 启动 Zygote 时追加 `--no-log-file`（`ZygoteProcessProtocol.NoLogFileOption`），Zygote 据此设置 `WriteToFile=false`，仅向控制台输出。
- `ZygoteProcessSupervisor` 构造时接受可选的 `Action<ZygoteProcessOutputLine>` 回调，把 Zygote 的 stdout/stderr 每一行（`ZygoteProcessOutputLine(Text, IsStandardError)`）转发给调用方；Kernel 通过 `Logger.LogRaw` 写入同一 Logger（stdout 记为 Info，stderr 记为 Error）。
- 插件日志经 Zygote 的 `IZygoteLogger`/`PluginLoggerAdapter` 输出到控制台，再由 Kernel 转发进聚合日志；Zygote 单独运行时仍写自己的文件日志。

### 方案 B：Zygote 通过 IPC 上报日志给 Kernel

需要扩展控制协议、处理日志消息大小/背压/握手前日志丢失，并让 Zygote 在 Kernel 断连时阻塞；收益与复杂度不成比例。不采用。

### 方案 C：保持各进程各自写文件

无法串联一次启动的日志，也不满足控制台与文件同时看到所有输出的调试需求。不采用。

## 决策

- `Starcloud.Zygote.Contracts` 新增 `ZygoteProcessProtocol.NoLogFileOption = "--no-log-file"` 与 `ZygoteProcessOutputLine(string Text, bool IsStandardError)` 记录；`ZygoteProcessSupervisor` 新增带可选输出回调的构造函数，stdout/stderr 的排空逻辑在保留原有诊断缓存的同时逐行调用回调。
- `ZygoteStartupOptions` 新增 `WriteLogFile`（默认 `true`），解析 `--no-log-file` 时设为 `false`；Zygote 入口据此配置 `Logger` 的 `WriteToFile`。
- `KernelLauncher.CreateDefault` 接受可选 `zygoteOutput` 回调并传入 `ZygoteProcessSupervisor`，同时在启动参数中附加 `--no-log-file`。
- `Starcloud.Logger.Logger` 新增 `LogRaw(LogLevel, string)` 供转发已带级别文本的 Zygote 输出行；`LoggerOptions` 不变。
- Kernel 入口在解析参数前仅输出控制台（此时尚无 dataRoot），解析成功后重新 `Configure` 为写入 `<data-root>/logs` 并保留控制台输出，退出前 `FlushAsync()`。

## 后果

- Kernel 启动的 Zygote 不再写 `<data-root>/logs`，日志全部由 Kernel 写入 `<data-root>/logs/yyyy-MM-dd.log`；Zygote 单独启动（未带 `--no-log-file`）行为不变。
- Zygote 的 stdout 行以 Info、stderr 行以 Error 进入 Kernel 日志，可能丢失 Zygote 内部日志级别的细分（Zygote 日志文本已自带 `[INFO]` 等前缀）。
- `ZygoteProcessSupervisor` 的 stdout 不再被丢弃，stdout/stderr 读取仍在后台异步排空，不会阻塞子进程管道。
- 转发回调在排空线程同步调用，回调实现须快速返回，不得阻塞或抛异常导致排空中断（Kernel 中实现为 `Logger.LogRaw`）。
- 更新调用 `ZygoteProcessSupervisor` 构造函数的已有测试与 `KernelLauncher.CreateDefault` 调用方保持兼容（可选参数）。

## 验证与后续工作

- 已实现测试：`test/Starcloud.KernelCore.Tests` 新增 `StartAsync_ForwardsStdoutAndStderrLines`（辅助进程 `exit-before-ready` 同时输出 stdout/stderr，验证回调收到 `stdout-before-ready`（非 stderr）与 `boom`（stderr））；`test/Starcloud.Zygote.Core.Tests` 新增 `NoLogFileFlagDisablesZygoteFileLogging`、`WriteLogFileIsEnabledByDefault`。
- 构建与测试：`dotnet build Starcloud-Minecraft-Launcher.slnx -c Debug`、`dotnet test Starcloud-Minecraft-Launcher.slnx -c Debug`、`bash scripts/verify.sh`。
- 后续：日志格式、轮转、敏感字段脱敏、关联 ID 与诊断包仍按 AGENTS.md 13.6 保持 TBD；JS/Python Runtime 接入后需复用同一转发链路。
