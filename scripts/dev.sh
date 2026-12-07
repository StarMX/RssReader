#!/usr/bin/env bash
# 同时启动后端 + 前端开发服务器（开发用），两者都跑在前台
# 用法：./scripts/dev.sh
set -euo pipefail
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"

BACKEND="$ROOT/scripts/start-backend.sh"
FRONTEND="$ROOT/scripts/start-frontend.sh"

# 后端以守护方式拉起
"$BACKEND"
trap '"$ROOT/scripts/stop-backend.sh"' EXIT INT TERM

# 前端保持前台
"$FRONTEND"
