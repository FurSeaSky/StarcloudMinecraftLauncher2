# ADR-0003: 使用 Unix Domain Socket 承载 Kernel↔Zygote 与插件 IPC

- 状态：Accepted
- 日期：2026-12-28
- 关联 Issue：无
- 替代 / 被替代：替代 [ADR-0001](0001-process-boundaries.md) 中“标准输出就绪行握手”的部分；Kernel/Zygote 进程边界与依赖方向仍按 ADR-0001 执行。

## 背景

ADR-0001 的握手通过 Zygote 标准输出上的 `STARCLOUD_ZYGOTE_READY 1` 行实现，并明确业务 IPC 协议为 TBD。标准输出是单向、无关联 ID、无消息结构的流式通道，只适合一次性就绪信号，无法承载后续控制请求、插件服务调用、事件转发、错误映射和断连检测；按字节流读写也容易混入普通日志输出。

现在需要落地 Zygote 控制通道和插件 IPC，并要求不使用基于 `Stream` 的 io 管道/管道读写，改用 socket 或共享内存一类结构化传输。

## 决策驱动因素

- 消息必须可版本化、有类型、有关联 ID、有大小上限，能区分协议错误与传输故障。
- 需要检测对端断开、握手超时、取消和进程退出。
- 插件不得绕过通信中心；外部 Runtime/插件通过 Zygote 统一通信中心交互。
- 序列化与传输必须与语言无关，便于后续 JS/Python Runtime 接入。
- Zygote 只依赖插件抽象，不反向污染抽象层；跨进程共享只放在契约/公共工程。
- 实现应可在 Linux 开发环境验证，同时不把 Windows 行为描述为已验证。

## 考虑过的方案

### 方案 A：标准输入/输出文本协议或自定义 Stream 管道

沿用进程管道，按行或长度前缀读写。实现简单，但标准输出会与日志混杂，标准输入/输出是单向且缺少连接生命周期语义，错误映射和超时取消需要自行包一层脆弱的状态机；旧实现中的 `StreamIpcChannel` 正是这类做法。不采用。

### 方案 B：共享内存

共享内存吞吐高，但需要自行设计同步原语、头部布局、并发访问协议、进程崩溃后的恢复与跨语言实现，安全权限和生命周期也更难验证。首阶段未作为默认传输采用；后续作为**插件可选的高性能通道**实现：通过 socket 控制连接完成握手与传输协商（`plugin.hello` 声明 `transport=shared-memory`），Zygote 回传共享内存文件路径后插件改用共享内存环形缓冲区收发消息，socket 连接保留作为连接存活检测。共享内存通道为每个插件会话独立创建并在会话结束时删除文件。

### 方案 C：Unix Domain Socket + 长度前缀 JSON 帧（采用）

新增 `Starcloud.Ipc` 工程实现传输层，Zygote 与插件/外部 Runtime 均通过它通信：

- `IpcSocketServer` 监听 Unix Domain Socket（非 Windows 上设置 `UserRead|UserWrite` 权限，新建端点所在目录设为 `UserRead|UserWrite|UserExecute`），`IpcSocketClient` 连接；端点路径位于临时目录或数据目录，进程退出时清理。
- `IpcSocketConnection` 使用 4 字节大端长度 + UTF-8 JSON 的帧格式，单条消息上限 `MaxMessageBytes = 1 MiB`；发送串行化，接收对空帧、超长帧、非法 JSON 抛出 `IpcProtocolException`，对端中途关闭抛出 `IpcConnectionClosedException`，传输错误映射为 `IpcTransportException`。
- `IpcEnvelope(ProtocolVersion, Type, CorrelationId, Source, Target, Payload)` 为统一消息信封；`IpcMessageCodec` 校验协议版本、类型和大小；`IpcPayloadSerializer` 负责 JSON 负载序列化。
- 控制协议（`Starcloud.Zygote.Contracts`）升级为 `ZygoteProcessProtocol.Version = 2`：Kernel 创建临时 Unix socket 并通过 `--ipc-endpoint` 传给 Zygote；Zygote 作为客户端连接后完成 `kernel.hello` ↔ `zygote.ready` 握手（携带 PID、数据目录和握手协议版本，校验关联 ID），关闭时通过 `kernel.shutdown` ↔ `zygote.shutdown` 优雅停止。握手超时、启动前退出、握手失败、意外退出分别映射到不同启动状态与退出码。
- `ZygoteProcessSupervisor` 保留对 stdout/stderr 的后台排空仅用于诊断（stderr 截断缓存），不再作为握手通道。
- 插件通信协议（`Starcloud.Plugin.Abstractions` 的 `PluginIpcProtocol`）复用同一传输与会话格式：`plugin.hello`/`plugin.ready` 注册插件声明的操作与能力，`plugin.serviceCall`/`plugin.serviceCallResult` 经 Zygote `CommunicationHub` 路由，`plugin.event` 转发事件；插件端点通过 `STARCLOUD_PLUGIN_IPC_ENDPOINT` 环境变量暴露。C# 插件同进程运行时通过 `IPluginContext` 的服务注册表、事件总线和 `IPluginCommunication` 接口走同一套通信中心语义。
- 端到端测试与 `scripts/verify.sh` 使用支持该协议的测试辅助进程（`test/Starcloud.KernelCore.Tests.Helper`）代替旧的 stdout 就绪行脚本。

## 后果

- Kernel↔Zygote 与 Zygote↔外部插件/Runtime 共用同一条经过版本校验的 socket 通道，协议错误、超时、取消和断连语义统一。
- 旧 stdout 就绪行和 `ReadyMarker` 常量被移除，`ZygoteProcessProtocol.Version` 升级到 2；接收端对旧版本会返回协议不匹配错误，不做向下兼容（此前为一次性握手，无兼容包袱）。
- 现有 `ZygoteProcessSupervisor`、Kernel 结果映射（新增 `HandshakeFailed`）、测试辅助进程与验证脚本需同步更新。
- 序列化格式固定为 JSON 文本消息；共享内存通道复用相同的长度前缀 + JSON 帧格式。
- 插件 IPC 握手认证与重连策略：
  - Zygote 启动时为插件 IPC 生成随机令牌并通过环境变量 `STARCLOUD_PLUGIN_IPC_TOKEN` 暴露；插件在 `plugin.hello` 中携带 `AuthToken`，Zygote 用 SHA-256 常量时间比较校验，失败返回 `accepted=false` 并记录警告日志。
  - 插件断线后重新通过 socket 连接并发送 hello 时，Zygote 用新会话替换同一插件 ID 的旧会话；旧会话的未完成调用以明确错误结束。
  - 未完成请求恢复：调用方可通过 `IPluginCommunication.CallAsync(..., retryOnReconnect: true)`（或 `CommunicationHub.CallAsync` 重载）标记允许重连后重试，但只对声明为幂等的远程操作（`PluginOperationDescriptor.Idempotent=true`）生效；连接断开/重连时未完成调用以 `RemoteCallInterruptedException` 唤醒并重新发送，最多受调用方超时约束。非幂等操作不自动重放，返回 `ErrorCode="transport"` 和“请求结果未知”错误；等待重连期间超时返回 `timeout`。
  - 重连等待与调用总超时统一受 `CommunicationHub.DefaultCallTimeout`（30 秒）限制。
- Windows 下 AF_UNIX 多平台兼容性与端点权限策略尚未在真实 Windows 环境验证，列为后续工作；端点文件权限在 Linux 上为仅当前用户读写。
- 共享内存文件的权限在非 Windows 上由 `SharedMemoryIpcConnection.CreateServer` 显式设置为 `UserRead|UserWrite`；共享内存与 Unix Socket 共用 `IpcPrivateDirectory`。新建的专用 IPC 子目录以及预先存在的专用目录统一设置为 `UserRead|UserWrite|UserExecute`，并拒绝目录本身为符号链接/reparse point。若调用方直接将系统共享临时目录（例如具有 `OtherWrite|StickyBit` 的 `/tmp`）作为端点父目录，则保留该目录原有权限，不对其执行 chmod；IPC backing file/socket 本身仍设置为仅当前用户读写。Windows 下目录 ACL 仍继承自父目录，部署方必须保证 DataRoot ACL 仅授权可信主体；当前代码没有自动重写 Windows ACL，仍需真实 Windows 环境验证。跨用户隔离未在真实多用户环境做访问拒绝测试。
- 共享内存服务端和客户端文件句柄均使用 `FileShare.ReadWrite | FileShare.Delete`，以允许 Windows 在仍有 peer 映射时将 backing file 标记为待删除；`ServerDispose_DeletesBackingFileAndIsIdempotent` 覆盖 client 仍连接时的删除语义，仍需在 Windows CI/本机实际运行确认。
- 共享内存通道在接收/发送时校验读写序号（不允许为负、读序号大于写序号、差值超过容量）与头部声明容量对应的文件长度，异常帧长度（`<=0`、超过 `MaxMessageBytes`、数据不完整）显式抛出 `IpcProtocolException`，不会越界读写；共享内存连接本身不检测 peer 存活，仍由保留的 socket 控制连接负责断开检测。

## 验证与后续工作

- 已实现测试：`test/Starcloud.KernelCore.Tests` 通过辅助进程覆盖 socket 握手、启动前退出、超时、握手失败、意外退出和更新门禁路径；`test/Starcloud.Zygote.Core.Tests` 覆盖 socket 收发与干净关闭、非法帧、协议版本不匹配、断连错误、握手/关闭协议、插件清单校验（含校验失败门禁与合法/非法共存隔离）、插件入口路径与符号链接安全（见 [ADR-0004](0004-plugin-entry-symlink-policy.md)）、依赖解析、C# 插件加载生命周期与通信中心；`SharedMemoryIpcReliabilityTests` 覆盖共享内存目录/文件权限位、非法头部与长度/容量不匹配、损坏序号与损坏帧、超容量发送、接近满载阻塞、写入/接收取消、环形回绕、server 释放清理、socket 控制连接断开后会话资源释放，以及通过 `Starcloud.KernelCore.Tests.Helper` 的 `smem-echo` 模式进行跨进程收发、并发发送与 peer 被杀后释放。
- 构建与测试：`dotnet build Starcloud-Minecraft-Launcher.slnx -c Debug`、`dotnet test Starcloud-Minecraft-Launcher.slnx -c Debug`、`bash scripts/verify.sh`。
- 后续：JS/Python Runtime 宿主接入该 IPC；Windows 平台验证与端点权限策略；跨用户权限隔离的真实多用户环境验证。
