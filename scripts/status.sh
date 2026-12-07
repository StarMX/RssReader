#!/usr/bin/env bash
# 探活：检查后端、前端服务是否可达
# 用法：./scripts/status.sh
set -euo pipefail
PIDFILE=/tmp/rss-reader.pid

echo "===== 后端 (端口 5080) ====="
if [ -f "$PIDFILE" ] && kill -0 "$(cat "$PIDFILE")" 2>/dev/null; then
    PID="$(cat "$PIDFILE")"
    echo "● 进程 PID=$PID 在运行"
else
    echo "○ 未运行"
fi
curl -s -o /dev/null -w "  GET /                -> %{http_code}\n" --max-time 2 http://127.0.0.1:5080/ || echo "  (连接失败)"
curl -s -o /dev/null -w "  GET /api/categories  -> %{http_code} (401 表示需要鉴权, 正确)\n" --max-time 2 http://127.0.0.1:5080/api/categories || echo "  (连接失败)"

echo
echo "===== 前端开发服务器 (端口 5173) ====="
if curl -s -o /dev/null -w "%{http_code}" --max-time 2 http://127.0.0.1:5173/ 2>/dev/null | grep -qE '^[23]'; then
    echo "● Vite 在 127.0.0.1:5173 上响应"
else
    echo "○ 未运行 (可通过 scripts/start-frontend.sh 启动)"
fi

echo
echo "===== 数据库 ====="
DB=/data/projects/Rss/backend/RssReader.Api/data/rssreader.db
if [ -f "$DB" ]; then
    SIZE=$(stat -c%s "$DB")
    echo "● $DB ($SIZE bytes)"
else
    echo "○ 数据库不存在：$DB"
fi
