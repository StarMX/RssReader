#!/usr/bin/env bash
# 清空全部文章 (DELETE FROM articles)
# 用法：./scripts/clear-articles.sh [--keep-backup]
#   --keep-backup  在操作前额外保留一个时间戳备份
set -euo pipefail
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
DB="$ROOT/backend/RssReader.Api/data/rssreader.db"

if [ ! -f "$DB" ]; then
    echo "✘ 数据库不存在: $DB"
    exit 1
fi

if [ "${1:-}" = "--keep-backup" ]; then
    TS=$(date +%Y%m%d_%H%M%S)
    BK="${DB}.bk-${TS}"
    cp "$DB" "$BK"
    echo "● 已备份 -> $BK"
fi

DB="$DB" python3 <<'PY'
import os, sqlite3, time
db = os.environ["DB"]
conn = sqlite3.connect(db)
try:
    before = conn.execute("SELECT COUNT(*) FROM articles").fetchone()[0]
    fts_before = conn.execute("SELECT COUNT(*) FROM articles_fts").fetchone()[0]
    feeds = conn.execute("SELECT COUNT(*) FROM feeds").fetchone()[0]
    cats = conn.execute("SELECT COUNT(*) FROM categories").fetchone()[0]

    t0 = time.perf_counter()
    conn.execute("DELETE FROM articles")
    # Also clear the saved ETag / Last-Modified so the next poll re-downloads
    # full bodies (otherwise refresh would always return 304 and add nothing back).
    conn.execute("UPDATE feeds SET etag = NULL, last_modified = NULL")
    # FTS sync triggers handle articles_fts automatically.
    # Extra rebuild to be defensive (in case a trigger was dropped).
    conn.execute("INSERT INTO articles_fts(articles_fts) VALUES('rebuild')")
    conn.execute("ANALYZE")
    conn.commit()

    # 回收磁盘空间
    t_v0 = time.perf_counter()
    conn.execute("VACUUM")
    conn.commit()
    t_v1 = time.perf_counter()

    after = conn.execute("SELECT COUNT(*) FROM articles").fetchone()[0]
    fts_after = conn.execute("SELECT COUNT(*) FROM articles_fts").fetchone()[0]

    print(f"  articles     : {before} -> {after}    (DELETE {(t_v0-t0)*1000:.1f} ms)")
    print(f"  articles_fts : {fts_before} -> {fts_after}  (FTS 触发器自动同步)")
    print(f"  feeds        : {feeds}     (未动)")
    print(f"  categories   : {cats}      (未动)")
    print(f"  VACUUM       : {(t_v1-t_v0)*1000:.1f} ms  (回收空间)")
finally:
    conn.close()
PY

echo
echo "[ 当前状态 ]"
du -h "$DB"
