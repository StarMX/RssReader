#!/usr/bin/env bash
# 停止 RSS Reader 后端
# 用法：./scripts/stop-backend.sh
set -euo pipefail
PIDFILE=/tmp/rss-reader.pid

if [ ! -f "$PIDFILE" ]; then
    echo "● 未发现 PID 文件，后端未通过 start-backend.sh 启动"
    exit 0
fi

PID="$(cat "$PIDFILE")"
if ! kill -0 "$PID" 2>/dev/null; then
    echo "● 进程 PID=$PID 已不存在"
    rm -f "$PIDFILE"
    exit 0
fi

echo "▶ 停止后端 PID=$PID"
start-stop-daemon --stop \
    --pidfile "$PIDFILE" \
    --signal TERM \
    --oknodo || true

# 给进程 5s 退出
for i in 1 2 3 4 5; do
    kill -0 "$PID" 2>/dev/null || { rm -f "$PIDFILE"; echo "✔ 已停止"; exit 0; }
    sleep 1
done

# 强杀
kill -9 "$PID" 2>/dev/null || true
rm -f "$PIDFILE"
echo "✔ 已强制停止"
