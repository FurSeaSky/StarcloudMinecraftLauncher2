# 插件 Manifest 生成与部署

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
\n