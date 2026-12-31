#!/usr/bin/env bash
set -Eeuo pipefail

usage() {
    echo "用法：$0 <插件项目目录> <Zygote 插件根目录> [--force]" >&2
    echo "示例：$0 src/Starcloud.Plugin.TestPlugin ~/.local/share/starcloud/plugins" >&2
}
if [[ $# -lt 2 || $# -gt 3 ]]; then usage; exit 2; fi
PROJECT_DIR="$1"
PLUGINS_ROOT="$2"
FORCE="${3:-}"
if [[ -n "$FORCE" && "$FORCE" != "--force" ]]; then usage; exit 2; fi

command -v jq >/dev/null 2>&1 || {
    echo "错误：需要安装 jq。" >&2
    exit 1
}
SOURCE_MANIFEST="$PROJECT_DIR/plugin.json"
if [[ ! -f "$SOURCE_MANIFEST" || -L "$SOURCE_MANIFEST" ]]; then
    echo "错误：项目 Manifest 不存在或是符号链接：$SOURCE_MANIFEST" >&2
    exit 1
fi
if ! jq -e '
    type == "object" and
    (.id | type == "string" and length > 0) and
    (.name | type == "string" and length > 0) and
    (.version | type == "string" and length > 0) and
    (.apiVersion | type == "string" and length > 0) and
    (.runtime | type == "object") and
    (.runtime.type | type == "string" and length > 0) and
    (.runtime.entry | type == "string" and length > 0)
' "$SOURCE_MANIFEST" >/dev/null; then
    echo "错误：plugin.json 缺少必需字段或 JSON 格式不正确。" >&2
    exit 1
fi

PLUGIN_ID="$(jq -r '.id' "$SOURCE_MANIFEST")"
API_VERSION="$(jq -r '.apiVersion' "$SOURCE_MANIFEST")"
PLUGIN_VERSION="$(jq -r '.version' "$SOURCE_MANIFEST")"
RUNTIME_TYPE="$(jq -r '.runtime.type' "$SOURCE_MANIFEST")"
if [[ "$API_VERSION" != "1" ]]; then
    echo "错误：不支持的插件 API 版本：$API_VERSION（当前支持：1）。" >&2
    exit 1
fi
if [[ ! "$PLUGIN_VERSION" =~ ^[vV]?[0-9]+(\.[0-9]+){0,2}([+-][0-9A-Za-z.-]+)?$ ]]; then
    echo "错误：插件版本格式不合法：$PLUGIN_VERSION" >&2
    exit 1
fi
case "$RUNTIME_TYPE" in
    dotnet|javascript|python|frontend) ;;
    *) echo "错误：不支持的插件运行时：$RUNTIME_TYPE" >&2; exit 1 ;;
esac
if [[ ! "$PLUGIN_ID" =~ ^[a-z0-9][a-z0-9._-]{0,127}$ ]]; then
    echo "错误：插件 ID 不符合目录命名规则：$PLUGIN_ID" >&2
    exit 1
fi

mkdir -p "$PLUGINS_ROOT"
PLUGINS_ROOT="$(cd "$PLUGINS_ROOT" && pwd -P)"
PLUGIN_DIR="$PLUGINS_ROOT/$PLUGIN_ID"
if [[ -L "$PLUGIN_DIR" ]]; then
    echo "错误：拒绝将插件目录解析到符号链接：$PLUGIN_DIR" >&2
    exit 1
fi
mkdir -p "$PLUGIN_DIR"
DEST_MANIFEST="$PLUGIN_DIR/plugin.json"
if [[ ( -e "$DEST_MANIFEST" || -L "$DEST_MANIFEST" ) && "$FORCE" != "--force" ]]; then
    echo "错误：目标 Manifest 已存在；如需覆盖请显式传入 --force：$DEST_MANIFEST" >&2
    exit 1
fi

# 临时文件与目标位于同一目录，最终 rename 不跨文件系统。
TEMP_FILE="$(mktemp "$PLUGIN_DIR/.plugin.json.XXXXXX")"
trap 'rm -f "$TEMP_FILE"' EXIT
cp "$SOURCE_MANIFEST" "$TEMP_FILE"
jq empty "$TEMP_FILE"
chmod 0644 "$TEMP_FILE"
if [[ "$FORCE" == "--force" ]]; then
    mv -f "$TEMP_FILE" "$DEST_MANIFEST"
else
    # ln 是原子 no-clobber 操作，避免并发部署互相覆盖。
    if ! ln "$TEMP_FILE" "$DEST_MANIFEST"; then
        echo "错误：目标 Manifest 已被其他进程创建：$DEST_MANIFEST" >&2
        exit 1
    fi
    rm -f "$TEMP_FILE"
fi
trap - EXIT
echo "已部署 Manifest：$DEST_MANIFEST"
