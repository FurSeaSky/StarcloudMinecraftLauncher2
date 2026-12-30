
#!/usr/bin/env bash

set -Eeuo pipefail

# Starcloud Plugin Manifest Generator
# Usage:
#   chmod +x create-plugin-manifest.sh
#   ./create-plugin-manifest.sh [output-directory]

OUTPUT_DIR="${1:-.}"
OUTPUT_FILE="${OUTPUT_DIR%/}/plugin.json"

command -v jq >/dev/null 2>&1 || {
    echo "错误：需要安装 jq。"
    echo "Ubuntu/Debian: sudo apt install jq"
    echo "Arch Linux:    sudo pacman -S jq"
    echo "macOS:         brew install jq"
    exit 1
}

mkdir -p "$OUTPUT_DIR"

if [[ -e "$OUTPUT_FILE" ]]; then
    echo "错误：文件已存在：$OUTPUT_FILE"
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

echo "======================================"
echo " Starcloud Plugin Manifest Generator"
echo "======================================"
echo

PLUGIN_ID="$(read_value "插件 ID（例如 example.hello-world）")"
PLUGIN_NAME="$(read_value "插件名称")"
PLUGIN_VERSION="$(read_value "插件版本" "1.0.0")"
API_VERSION="$(read_value "API 版本" "1.0")"
DESCRIPTION="$(read_value "插件描述" "A Starcloud plugin")"

echo
echo "运行时类型："
echo "1) .NET"
echo "2) JavaScript"
echo "3) Python"
echo "4) Frontend"

RUNTIME_CHOICE="$(read_value "请选择" "1")"

case "$RUNTIME_CHOICE" in
    1)
        RUNTIME_TYPE="dotnet"
        DEFAULT_ENTRY="Plugin.dll"
        ;;
    2)
        RUNTIME_TYPE="javascript"
        DEFAULT_ENTRY="index.js"
        ;;
    3)
        RUNTIME_TYPE="python"
        DEFAULT_ENTRY="main.py"
        ;;
    4)
        RUNTIME_TYPE="frontend"
        DEFAULT_ENTRY="index.html"
        ;;
    *)
        echo "错误：无效的运行时选择。"
        exit 1
        ;;
esac

ENTRY="$(read_value "插件入口文件" "$DEFAULT_ENTRY")"

# 插件 ID 格式检查
if [[ ! "$PLUGIN_ID" =~ ^[a-z0-9][a-z0-9._-]{0,127}$ ]]; then
    echo "错误：插件 ID 格式不合法。"
    echo "只允许小写字母、数字、点、下划线和连字符。"
    exit 1
fi

# 版本检查：当前项目使用 VersionRangeSpec 解析版本。
if [[ ! "$PLUGIN_VERSION" =~ ^[0-9]+\.[0-9]+\.[0-9]+([.-][0-9A-Za-z.-]+)?$ ]]; then
    echo "错误：插件版本格式不合法。"
    exit 1
fi

if [[ -z "$PLUGIN_NAME" || -z "$ENTRY" ]]; then
    echo "错误：插件名称和入口不能为空。"
    exit 1
fi

# 依赖列表
REQUIRED_DEPS='[]'
OPTIONAL_DEPS='[]'
PERMISSIONS='[]'

echo
read -r -p "是否添加必需依赖？[y/N]: " ADD_REQUIRED

if [[ "$ADD_REQUIRED" =~ ^[Yy]$ ]]; then
    REQUIRED_DEPS='[]'

    while true; do
        DEP_ID="$(read_value "依赖插件 ID（留空结束）")"
        [[ -z "$DEP_ID" ]] && break

        DEP_VERSION="$(read_value "依赖版本范围" "*")"

        REQUIRED_DEPS="$(
            jq -cn \
                --argjson old "$REQUIRED_DEPS" \
                --arg id "$DEP_ID" \
                --arg versionRange "$DEP_VERSION" \
                '$old + [{id: $id, versionRange: $versionRange}]'
        )"
    done
fi

echo
read -r -p "是否添加可选依赖？[y/N]: " ADD_OPTIONAL

if [[ "$ADD_OPTIONAL" =~ ^[Yy]$ ]]; then
    while true; do
        DEP_ID="$(read_value "依赖插件 ID（留空结束）")"
        [[ -z "$DEP_ID" ]] && break

        DEP_VERSION="$(read_value "依赖版本范围" "*")"

        OPTIONAL_DEPS="$(
            jq -cn \
                --argjson old "$OPTIONAL_DEPS" \
                --arg id "$DEP_ID" \
                --arg versionRange "$DEP_VERSION" \
                '$old + [{id: $id, versionRange: $versionRange}]'
        )"
    done
fi

echo
read -r -p "是否添加权限声明？[y/N]: " ADD_PERMISSIONS

if [[ "$ADD_PERMISSIONS" =~ ^[Yy]$ ]]; then
    while true; do
        PERMISSION="$(read_value "权限 ID（留空结束）")"
        [[ -z "$PERMISSION" ]] && break

        PERMISSIONS="$(
            jq -cn \
                --argjson old "$PERMISSIONS" \
                --arg permission "$PERMISSION" \
                '$old + [$permission]'
        )"
    done
fi

# 生成 JSON
TEMP_FILE="$(mktemp)"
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
        id: $id,
        name: $name,
        version: $version,
        apiVersion: $apiVersion,
        description: $description,
        runtime: {
            type: $runtimeType,
            entry: $entry
        },
        dependencies: {
            required: $required,
            optional: $optional
        },
        permissions: $permissions
    }' > "$TEMP_FILE"

# 再次验证 JSON
jq empty "$TEMP_FILE"

# 原子移动，避免写入不完整文件
if [[ -e "$OUTPUT_FILE" ]]; then
    echo "错误：目标文件已存在，取消写入。"
    exit 1
fi

mv "$TEMP_FILE" "$OUTPUT_FILE"
trap - EXIT

echo
echo "======================================"
echo " Manifest 生成成功"
echo "======================================"
echo "文件：$OUTPUT_FILE"
echo
jq . "$OUTPUT_FILE"

