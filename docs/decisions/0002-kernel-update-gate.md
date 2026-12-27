# ADR-0002: Kernel 更新检查门禁与独立更新器事务

- 状态：Accepted
- 日期：2026-12-27
- 关联 Issue：#1
- 替代 / 被替代：无

## 背景

Kernel 入口必须在启动 Zygote 前完成更新检查与更新决策；已确认未安装的强制 Kernel Hotfix 不得绕过。旧骨架中 `KernelLauncher.Run()` 以 `UpdateConst.UPDATE_URL.AbsolutePath`（非完整 URI）和字符串 `"lastest"` 调用 `CheckUpdate`，未等待检查结果，也未将结果作为启动门禁；`UpdateCoordinator`、`UpdatePolicy`、`UpdateStager` 等为空类；Kernel 不具备签名校验、下载完整性校验、强制更新安装与独立更新器替换机制。

架构约束要求：更新清单与策略必须来自可信来源并经签名/完整性验证，不能仅依赖 HTTPS；更新包必须校验目标组件、目标平台、版本约束、大小和哈希；Kernel 不得在自身运行时覆盖正在执行的自身文件；强制更新或 Hotfix 未安装完成前不得启动 Zygote；更新状态必须可区分，不能用模糊布尔值。

## 决策驱动因素

- Kernel 入口的更新检查必须真正等待结果并决定是否启动 Zygote。
- 发布渠道与更新严重程度必须是独立维度。
- 普通更新检查失败可按明确配置策略继续，但已确认未安装的强制更新不得被普通异常或网络失败绕过。
- 清单签名、下载包完整性、目标组件/平台/版本约束必须在进入激活前验证。
- Kernel 自身文件必须由独立更新器/Bootstrap 替换，替换后重启并可观察失败恢复。
- 离线缓存有效期、首次无缓存行为等未定事项必须保留 TBD，不得自行假定永久放行或永久阻断。

## 考虑过的方案

### 方案 A：沿用旧 Kernel 行为，检查失败或强制更新失败时继续启动 Zygote

实现简单，但强制 Hotfix 门禁可被网络失败或异常处理绕过，且 Kernel 无法区分强制更新和可选更新。不采用。

### 方案 B：Kernel 进程内直接下载并覆盖自身文件后继续启动

会导致正在运行的可执行文件被覆盖，违反 Kernel 自更新约束，也无法保证替换失败时的回滚。不采用。

### 方案 C：Kernel 负责检查、策略判定与暂存，强制更新交给独立更新器进程完成替换并重启

Kernel 只做门禁与准备；独立更新器负责等待 Kernel 退出、替换文件、失败回滚并重启 Kernel。状态显式建模，所有失败路径阻止 Zygote 启动。采用。

## 决策

### 更新清单与校验

- 更新清单 URL 必须是完整 HTTPS 绝对 URI；当前版本必须是可解析版本号（读取 Kernel 程序集 `InformationalVersion` 并去除 `+` 元数据后缀）。
- 清单为 JSON，字段：`version`、`component`、`severity`、`minimumAllowedVersion`、`downloadUrl`、`sha256`、`size`、`notes`、`targetPlatform`；`component` / `severity` 使用字符串枚举。
- 清单旁提供 detached 签名文件 `<manifestUrl>.sig`（Base64）；使用 ECDSA P-256 + SHA-256（`Rfc3279DerSequence`）对原始 JSON 字节验签；验签失败或签名缺失视为检查失败，不进入后续流程。
- 清单校验：枚举值合法、`component == Kernel`、版本与最低版本可解析、`targetPlatform` 与当前平台兼容（`any` 或 `os-arch` 匹配）、`downloadUrl` 为 HTTPS 绝对 URI、`size > 0`、`sha256` 为 64 位十六进制。
- 更新状态显式建模为 `UpToDate`、`UpdateAvailable`、`MandatoryUpdate`、`Failed`：
  - `minimumAllowedVersion > current` → `MandatoryUpdate`；
  - 目标版本 `<= current` → `UpToDate`；
  - `severity` 为 `Required` 或 `Hotfix` → `MandatoryUpdate`，`Optional`/`Recommended` → `UpdateAvailable`；
  - 校验或网络等非取消异常 → `Failed` 并保留错误信息；
  - 发布渠道（`Release`/`PublicBeta`/`Beta`/`Alpha`/`PreAlpha`）通过清单文件名独立选择，不与严重程度混用。

### 门禁策略

- `UpdatePolicy` 输出显式动作：`AllowLaunch`、`AllowLaunchWithOptionalUpdate`、`InstallMandatoryUpdate`、`BlockLaunch`。
- `UpToDate` 放行；`UpdateAvailable` 放行并记录可选更新；`Failed` 按 `UpdateCheckFailureBehavior` 处理，当前默认 `ContinueLaunch`（普通检查失败继续启动），可配置 `BlockLaunch`。
- 强制更新未安装时，将待安装清单持久化到 `<dataRoot>/update/pending-mandatory.json`。后续启动即使更新检查失败，只要待安装版本仍大于当前版本，策略仍返回 `InstallMandatoryUpdate`，不得绕过；当前版本达到待安装版本后清除待安装记录。
- `UpdateCoordinator` 协调检查、读取待安装门禁、策略判定与执行；只有允许启动的动作才返回放行，其余失败路径返回 `Blocked`，并携带原因。
- 强制更新执行顺序：写入待安装门禁 → 暂存与校验 → 启动独立更新器；任一步失败或异常（取消除外）均阻止启动 Zygote，且保留待安装门禁。

### 暂存与独立更新器事务

- `UpdateStager` 清空并重建 `staging/<version>/`，下载 `.part`，校验文件大小与 SHA-256，重命名为 `package.zip`，并安全解压到 `content/`；解压逐项校验路径，拒绝逃出暂存目录的条目；失败时清理该版本暂存目录。
- 独立更新器 `Starcloud.Updater` 通过 `UpdaterProtocol` 参数启动：`--staged`、`--target`、`--backup`、`--result`、可选 `--restart` / `--restart-arg` / `--wait-pid`。
- Kernel 启动更新器时传入自身 PID 作为 `--wait-pid`，更新器等待 Kernel 退出（超时 30 秒）后执行替换；Kernel 随即以 `UpdateHandoff` 退出码退出，不继续启动 Zygote。
- 更新器逐文件复制暂存内容到目标目录：覆盖前备份旧文件到备份目录（保留相对路径并校验路径不逃逸），记录新增文件；任一复制失败时恢复已备份文件并删除已新增文件；随后可选重启 Kernel（工作目录为目标目录，附加原 Kernel 启动参数）。
- 更新器将 `UpdaterResult`（是否应用成功、错误、是否已启动重启、重启错误）原子写入结果文件；Kernel 下次启动时由 `KernelRecovery` 读取并删除该结果文件，在日志中记录上次更新失败或重启未成功等信息。
- Kernel 不直接覆盖自身运行中的文件；替换操作仅由独立更新器执行。

### 明确未决策（保持 TBD）

- 离线时缓存更新检查结果的策略、缓存有效期、首次启动无缓存时的行为：当前未实现清单缓存；默认 `ContinueLaunch` 只针对检查失败且无待安装强制更新的情况，不代表已决定长期离线策略，后续需单独 ADR。
- 更新后健康确认与失败回滚的完整策略（当前仅更新器复制失败回滚，尚无健康探针）。
- 更新清单 Schema 的最终版本化与旧版兼容策略、发布渠道与签名密钥轮换流程。

## 后果

- Kernel 入口现在等待更新检查结果并据此决定是否启动 Zygote；强制更新和 Hotfix 在未完成安装前阻止启动 Zygote。
- 网络或校验失败不再能绕过已确认的强制更新；普通检查失败按显式策略继续启动。
- 更新过程跨 Kernel 与独立更新器两个进程，需要文件替换、结果文件和重启的约定；两进程交换的数据格式通过 `Starcloud.Updater.Contracts` 版本化。
- 更新器采用逐文件复制而非目录原子切换，目标目录在替换期间存在短暂部分更新窗口；失败时通过备份回滚，但进程被强杀等极端情况下的恢复策略仍需后续评估。
- 当前仅支持 Kernel 组件更新；Zygote/插件更新与健康确认仍 TBD。

## 验证与后续工作

- 已实现测试：
  - `CheckUpdateTests`：无效清单 URI、无效当前版本、验签与强制更新判定、严重程度与渠道独立、已是最新、最低版本约束、签名错误、错误组件、不兼容平台、无效版本与下载 URL、渠道 URL 映射。
  - `UpdatePolicyAndGateTests`：策略各分支、检查失败但有待安装强制更新时不得绕过、已运行新版本后清除待安装、下载包大小/哈希校验、暂存下载与解压、哈希不匹配拒绝、路径穿越拒绝、强制更新交给更新器、安装失败阻止启动、更新器无法启动阻止启动、检查失败时尝试已持久化的强制更新、正常放行启动 Zygote、强制更新阻止启动 Zygote、待安装强制更新未完成前不启动 Zygote。
  - `UpdaterProtocolTests` / `UpdateApplierTests`：参数往返与非法参数拒绝、结果文件读写与损坏文件、替换与备份、复制失败回滚、真实更新器进程执行并写结果。
  - `KernelVersionAndRecoveryTests`：真实当前版本可解析、上次更新结果读取/删除与失败日志。
- 构建与测试：`dotnet build Starcloud-Minecraft-Launcher.slnx -c Debug`、`dotnet test Starcloud-Minecraft-Launcher.slnx -c Debug`。
- 后续：离线缓存与无缓存策略 ADR、更新后健康确认与回滚流程、签名密钥轮换与清单版本兼容、Zygote 与插件更新事务、完整 Zygote 监督与崩溃重启策略（独立 Issue）。
