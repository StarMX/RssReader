#!/usr/bin/env bash
# 启动 RSS Reader 后端 (生产模式：使用 Build 出的 AOT 可执行文件)
# 用法：./scripts/start-backend.sh
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
BACKEND_DIR="$ROOT/backend/RssReader.Api"
EXE="$BACKEND_DIR/bin/Debug/net10.0/RssReader.Api"
PIDFILE=/tmp/rss-reader.pid
LOGFILE=/tmp/rss-reader.log

if [ ! -x "$EXE" ]; then
    echo "✘ 未找到后端可执行文件: $EXE"
    echo "  请先构建:  cd $ROOT/backend && dotnet build RssReader.Api"
    exit 1
fi

# 如有旧实例
if [ -f "$PIDFILE" ] && kill -0 "$(cat "$PIDFILE")" 2>/dev/null; then
    echo "● 后端已在运行，PID=$(cat "$PIDFILE")"
    exit 0
fi

echo "▶ 启动后端: $EXE"
echo "  日志: $LOGFILE"
echo "  PID 文件: $PIDFILE"

cd "$BACKEND_DIR"
start-stop-daemon --start \
    --background \
    --make-pidfile \
    --pidfile "$PIDFILE" \
    --no-close \
    --chdir "$BACKEND_DIR" \
    --exec "$EXE" \
    --oknodo

# 等待端口起来
for i in $(seq 1 20); do
    if curl -s -o /dev/null --max-time 1 http://127.0.0.1:5080/api/categories 2>/dev/null; then
        echo "✔ 后端已就绪 (PID=$(cat "$PIDFILE"), 端口 5080)"
        exit 0
    fi
    sleep 0.5
done

echo "✘ 后端启动超时，请查看日志: $LOGFILE"
exit 1
