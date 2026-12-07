#!/usr/bin/env bash
# 一键重新构建前后端
# 用法：./scripts/build.sh [--release]
#   --release   以 Release 模式发布
set -euo pipefail
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
MODE="${1:-debug}"

case "$MODE" in
    --release|release|Release) CFG=Release; PUB=--publish;;
    debug|Debug|"")            CFG=Debug;   PUB=;;
    *) echo "未知选项: $MODE"; exit 1;;
esac

echo "===== 后端 (Configuration=$CFG) ====="
cd "$ROOT/backend"
dotnet build RssReader.Api/RssReader.Api.csproj -c "$CFG" --nologo

echo
echo "===== 前端 npm install + build ====="
cd "$ROOT/frontend"
[ -d node_modules ] || npm ci --no-audit --no-fund
npm run build

if [ -n "${PUB:-}" ]; then
    echo
    echo "===== 发布 ====="
    cd "$ROOT/backend"
    dotnet publish RssReader.Api/RssReader.Api.csproj -c "$CFG" --nologo
fi

echo "✔ 构建完成"
