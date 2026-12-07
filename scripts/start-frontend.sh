#!/usr/bin/env bash
# 启动 RSS Reader 前端开发服务 (Vite dev server, 热更新)
# 用法：./scripts/start-frontend.sh [--build]
#   --build   先构建一次生产包
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
FRONTEND_DIR="$ROOT/frontend"

cd "$FRONTEND_DIR"

if [ ! -d node_modules ]; then
    echo "▶ 安装前端依赖..."
    npm ci --no-audit --no-fund
fi

if [ "${1:-}" = "--build" ]; then
    echo "▶ 构建生产包..."
    npm run build
    echo "✔ 已生成 dist/ 目录"
    exit 0
fi

# 直接运行 vite 开发服务器
HOST="${VITE_HOST:-127.0.0.1}"
PORT="${VITE_PORT:-5173}"
echo "▶ 启动 Vite 开发服务器"
echo "  地址: http://$HOST:$PORT"
echo "  按 Ctrl+C 停止"
exec npm run dev -- --host "$HOST" --port "$PORT"
