#!/usr/bin/env bash
set -Eeuo pipefail

# Starcloud Plugin Manifest Generator
# Usage: scripts/gen-json.sh [output-directory]

OUTPUT_DIR="${1:-.}"
OUTPUT_FILE="${OUTPUT_DIR%/}/plugin.json"

command -v jq >/dev/null 2>&1 || {
    echo "错误：需要安装 jq。" >&2
    echo "Ubuntu/Debian: sudo apt install jq" >&2
    echo "Arch Linux:    sudo pacman -S jq" >&2
    echo "macOS:         brew install jq" >&2
    exit 1
}

mkdir -p "$OUTPUT_DIR"
if [[ -e "$OUTPUT_FILE" || -L "$OUTPUT_FILE" ]]; then
    echo "错误：文件已存在：$OUTPUT_FILE" >&2
    exit 1
fi

read_value() {
    local prompt="$1"
    local default="${2:-}"
    local value
    if [[ -n "$default" ]]; then
        read -r -p "$prompt [$default]: " value
        printf '%s' "${value:-$default}"
    else
        read -r -p "$prompt: " value
        printf '%s' "$value"
    fi
}

valid_plugin_id() { [[ "$1" =~ ^[a-z0-9][a-z0-9._-]{0,127}$ ]]; }
valid_plugin_version() { [[ "$1" =~ ^[vV]?[0-9]+(\.[0-9]+){0,2}([+-][0-9A-Za-z.-]+)?$ ]]; }
valid_version_range() { [[ "$1" =~ ^(\*|([><]=?|=|\^|~)?[vV]?[0-9]+(\.[0-9]+){0,2}([+-][0-9A-Za-z.-]+)?)$ ]]; }

echo "======================================"
echo " Starcloud Plugin Manifest Generator"
echo "======================================"
echo
PLUGIN_ID="$(read_value "插件 ID（例如 example.hello-world）")"
PLUGIN_NAME="$(read_value "插件名称")"
PLUGIN_VERSION="$(read_value "插件版本" "1.0.0")"
API_VERSION="$(read_value "API 版本" "1")"
DESCRIPTION="$(read_value "插件描述" "A Starcloud plugin")"

echo
echo "运行时类型："
echo "1) .NET"
echo "2) JavaScript"
echo "3) Python"
echo "4) Frontend"
RUNTIME_CHOICE="$(read_value "请选择" "1")"

case "$RUNTIME_CHOICE" in
    1) RUNTIME_TYPE="dotnet"; DEFAULT_ENTRY="Plugin.dll" ;;
    2) RUNTIME_TYPE="javascript"; DEFAULT_ENTRY="index.js" ;;
    3) RUNTIME_TYPE="python"; DEFAULT_ENTRY="main.py" ;;
    4) RUNTIME_TYPE="frontend"; DEFAULT_ENTRY="index.html" ;;
    *) echo "错误：无效的运行时选择。" >&2; exit 1 ;;
esac
ENTRY="$(read_value "插件入口文件" "$DEFAULT_ENTRY")"

if ! valid_plugin_id "$PLUGIN_ID"; then
    echo "错误：插件 ID 格式不合法。" >&2
    exit 1
fi
if [[ -z "$PLUGIN_NAME" || -z "$ENTRY" ]]; then
    echo "错误：插件名称和入口不能为空。" >&2
    exit 1
fi
if ! valid_plugin_version "$PLUGIN_VERSION"; then
    echo "错误：插件版本格式不合法。" >&2
    exit 1
fi
# 与 PluginApiVersion.Supported 保持一致。
if [[ "$API_VERSION" != "1" ]]; then
    echo "错误：不支持的插件 API 版本：$API_VERSION（当前支持：1）。" >&2
    exit 1
fi

REQUIRED_DEPS='[]'
OPTIONAL_DEPS='[]'
PERMISSIONS='[]'

echo
read -r -p "是否添加必需依赖？[y/N]: " ADD_REQUIRED
if [[ "$ADD_REQUIRED" =~ ^[Yy]$ ]]; then
    while true; do
        DEP_ID="$(read_value "依赖插件 ID（留空结束）")"
        [[ -z "$DEP_ID" ]] && break
        if ! valid_plugin_id "$DEP_ID"; then
            echo "错误：依赖插件 ID 格式不合法：$DEP_ID" >&2
            exit 1
        fi
        DEP_VERSION="$(read_value "依赖版本范围" "*")"
        if ! valid_version_range "$DEP_VERSION"; then
            echo "错误：依赖版本范围格式不合法：$DEP_VERSION" >&2
            exit 1
        fi
        REQUIRED_DEPS="$(jq -cn --argjson old "$REQUIRED_DEPS" --arg id "$DEP_ID" --arg versionRange "$DEP_VERSION" '$old + [{id: $id, versionRange: $versionRange}]')"
    done
fi

echo
read -r -p "是否添加可选依赖？[y/N]: " ADD_OPTIONAL
if [[ "$ADD_OPTIONAL" =~ ^[Yy]$ ]]; then
    while true; do
        DEP_ID="$(read_value "依赖插件 ID（留空结束）")"
        [[ -z "$DEP_ID" ]] && break
        if ! valid_plugin_id "$DEP_ID"; then
            echo "错误：依赖插件 ID 格式不合法：$DEP_ID" >&2
            exit 1
        fi
        DEP_VERSION="$(read_value "依赖版本范围" "*")"
        if ! valid_version_range "$DEP_VERSION"; then
            echo "错误：依赖版本范围格式不合法：$DEP_VERSION" >&2
            exit 1
        fi
        OPTIONAL_DEPS="$(jq -cn --argjson old "$OPTIONAL_DEPS" --arg id "$DEP_ID" --arg versionRange "$DEP_VERSION" '$old + [{id: $id, versionRange: $versionRange}]')"
    done
fi

echo
read -r -p "是否添加权限声明？[y/N]: " ADD_PERMISSIONS
if [[ "$ADD_PERMISSIONS" =~ ^[Yy]$ ]]; then
    while true; do
        PERMISSION="$(read_value "权限 ID（留空结束）")"
        [[ -z "$PERMISSION" ]] && break
        PERMISSIONS="$(jq -cn --argjson old "$PERMISSIONS" --arg permission "$PERMISSION" '$old + [$permission]')"
    done
fi

# 临时文件放在目标目录，同一文件系统内创建目标链接，避免跨文件系统 mv 和覆盖竞态。
TEMP_FILE="$(mktemp "${OUTPUT_DIR%/}/.plugin.json.XXXXXX")"
trap 'rm -f "$TEMP_FILE"' EXIT
jq -n \
    --arg id "$PLUGIN_ID" \
    --arg name "$PLUGIN_NAME" \
    --arg version "$PLUGIN_VERSION" \
    --arg apiVersion "$API_VERSION" \
    --arg description "$DESCRIPTION" \
    --arg runtimeType "$RUNTIME_TYPE" \
    --arg entry "$ENTRY" \
    --argjson required "$REQUIRED_DEPS" \
    --argjson optional "$OPTIONAL_DEPS" \
    --argjson permissions "$PERMISSIONS" \
    '{
        id: $id, name: $name, version: $version, apiVersion: $apiVersion,
        description: $description,
        runtime: { type: $runtimeType, entry: $entry },
        dependencies: { required: $required, optional: $optional },
        permissions: $permissions
    }' > "$TEMP_FILE"
jq empty "$TEMP_FILE"
chmod 0644 "$TEMP_FILE"
if ! ln "$TEMP_FILE" "$OUTPUT_FILE"; then
    echo "错误：目标文件已存在或无法创建：$OUTPUT_FILE" >&2
    exit 1
fi
rm -f "$TEMP_FILE"
trap - EXIT
echo
echo "Manifest 生成成功：$OUTPUT_FILE"
jq . "$OUTPUT_FILE"
