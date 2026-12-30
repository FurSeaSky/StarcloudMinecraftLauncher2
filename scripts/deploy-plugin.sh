#!/usr/bin/env bash
set -Eeuo pipefail
usage() {
  cat >&2 <<'EOF'
用法：scripts/deploy-plugin.sh <插件项目目录或 .csproj> <插件根目录> [--configuration Debug|Release] [--force]
示例：scripts/deploy-plugin.sh src/Starcloud.Plugin.TestPlugin ./bin/plugins --configuration Release
说明：执行 dotnet publish 并部署完整输出；默认拒绝覆盖；--force 替换；部署前应停止 Zygote。
BasePlugin 是类库依赖，不应作为独立插件部署。
EOF
  exit 2
}
[[ $# -ge 2 ]] || usage
PROJECT_INPUT="$1"; PLUGINS_ROOT_INPUT="$2"; shift 2
CONFIGURATION="Release"; FORCE=0
while [[ $# -gt 0 ]]; do
  case "$1" in
    --configuration|-c) [[ $# -ge 2 ]] || usage; CONFIGURATION="$2"; shift 2 ;;
    --force) FORCE=1; shift ;;
    *) usage ;;
  esac
done
command -v dotnet >/dev/null 2>&1 || { echo "错误：找不到 dotnet。" >&2; exit 1; }
command -v jq >/dev/null 2>&1 || { echo "错误：需要 jq。" >&2; exit 1; }
if [[ -d "$PROJECT_INPUT" ]]; then
  PROJECT_DIR="$(cd "$PROJECT_INPUT" && pwd -P)"
  PROJECT="$(find "$PROJECT_DIR" -maxdepth 1 -type f -name '*.csproj' -print -quit)"
else
  PROJECT="$(realpath "$PROJECT_INPUT")"; PROJECT_DIR="$(dirname "$PROJECT")"
fi
[[ -n "$PROJECT" && -f "$PROJECT" ]] || { echo "错误：项目文件不存在或目录中没有 .csproj：$PROJECT_INPUT" >&2; exit 1; }
MANIFEST="$PROJECT_DIR/plugin.json"
[[ -f "$MANIFEST" && ! -L "$MANIFEST" ]] || { echo "错误：缺少普通文件 plugin.json：$MANIFEST" >&2; exit 1; }
jq -e 'type == "object" and (.id | type == "string" and length > 0) and (.version | type == "string" and length > 0) and (.apiVersion | type == "string" and length > 0) and (.runtime.type == "dotnet") and (.runtime.entry | type == "string" and length > 0)' "$MANIFEST" >/dev/null || {
  echo "错误：Manifest 字段无效，或 runtime.type 不是 dotnet。" >&2; exit 1;
}
PLUGIN_ID="$(jq -r '.id' "$MANIFEST")"
ENTRY_ASSEMBLY="$(jq -r '.runtime.entry' "$MANIFEST")"
API_VERSION="$(jq -r '.apiVersion' "$MANIFEST")"
[[ "$API_VERSION" == "1" ]] || { echo "错误：不支持的 API 版本：$API_VERSION" >&2; exit 1; }
[[ "$PLUGIN_ID" =~ ^[a-z0-9][a-z0-9._-]{0,127}$ ]] || { echo "错误：非法插件 ID：$PLUGIN_ID" >&2; exit 1; }
[[ "$ENTRY_ASSEMBLY" != /* && "$ENTRY_ASSEMBLY" != *".."* && "$ENTRY_ASSEMBLY" != */* ]] || {
  echo "错误：runtime.entry 必须是程序集文件名：$ENTRY_ASSEMBLY" >&2; exit 1;
}
mkdir -p "$PLUGINS_ROOT_INPUT"
PLUGINS_ROOT="$(cd "$PLUGINS_ROOT_INPUT" && pwd -P)"
DEST="$PLUGINS_ROOT/$PLUGIN_ID"
[[ ! -L "$DEST" ]] || { echo "错误：拒绝替换符号链接插件目录：$DEST" >&2; exit 1; }
if [[ -e "$DEST" && "$FORCE" -ne 1 ]]; then
  echo "错误：插件已存在；如需替换请传入 --force：$DEST" >&2; exit 1;
fi
PARENT="$(dirname "$PLUGINS_ROOT")"
STAGING="$(mktemp -d "$PARENT/.starcloud-plugin-\${PLUGIN_ID}.XXXXXX")"
PUBLISHED="$STAGING/publish"
BACKUP="$PARENT/.starcloud-plugin-\${PLUGIN_ID}.backup.$$"
INSTALLED=0; HAD_BACKUP=0
cleanup() {
  status=$?
  if [[ $status -ne 0 && $INSTALLED -eq 1 ]]; then rm -rf "$DEST"; fi
  if [[ $status -ne 0 && $HAD_BACKUP -eq 1 && -d "$BACKUP" ]]; then mv "$BACKUP" "$DEST"; fi
  rm -rf "$STAGING"
  exit "$status"
}
trap cleanup EXIT
echo "==> dotnet publish: $PROJECT"
dotnet publish "$PROJECT" --configuration "$CONFIGURATION" --output "$PUBLISHED" --nologo
[[ -f "$PUBLISHED/$ENTRY_ASSEMBLY" ]] || { echo "错误：publish 输出中找不到入口程序集：$ENTRY_ASSEMBLY" >&2; exit 1; }
[[ -f "$PUBLISHED/plugin.json" ]] || cp "$MANIFEST" "$PUBLISHED/plugin.json"
jq -e --arg id "$PLUGIN_ID" '.id == $id' "$PUBLISHED/plugin.json" >/dev/null || {
  echo "错误：publish 输出中的 plugin.json 与项目 Manifest 不匹配。" >&2; exit 1;
}
if [[ -e "$DEST" ]]; then
  [[ ! -e "$BACKUP" ]] || { echo "错误：备份路径已存在：$BACKUP" >&2; exit 1; }
  mv "$DEST" "$BACKUP"; HAD_BACKUP=1
fi
mv "$PUBLISHED" "$DEST"; INSTALLED=1
if [[ "$HAD_BACKUP" -eq 1 ]]; then rm -rf "$BACKUP"; HAD_BACKUP=0; fi
INSTALLED=0
echo "插件部署完成：$DEST"
echo "入口程序集：$DEST/$ENTRY_ASSEMBLY"
echo "部署文件数：$(find "$DEST" -maxdepth 1 -type f | wc -l | tr -d ' ')"
trap - EXIT
rm -rf "$STAGING"
