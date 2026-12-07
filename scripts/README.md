# 启动脚本 (scripts/)

为 RSS Reader 提供一致的启动 / 停止 / 构建 / 探活入口。

| 脚本 | 用途 |
| --- | --- |
| `start-backend.sh` | 用 `start-stop-daemon` 把后端以守护进程拉起，写入 `/tmp/rss-reader.pid`，日志 `/tmp/rss-reader.log` |
| `stop-backend.sh` | 根据 PID 文件优雅停止（TERM，等待 5s，KILL） |
| `start-frontend.sh` | 安装依赖后启动 Vite 开发服务器（端口 5173）。`--build` 时只构建到 `dist/` |
| `dev.sh` | 同时拉起后端（守护）和前端（前台）。退出前自动停后端 |
| `build.sh` | 一键构建前后端。`--release` 触发 dotnet publish |
| `status.sh` | 探活：PID、HTTP 探针、数据库文件 |

## 常用命令

```bash
# 启动后端（守护）
./scripts/start-backend.sh
./scripts/status.sh        # 看看启动成功没

# 启动前端开发服务器（前台，带热更新）
./scripts/start-frontend.sh

# 同时跑两个（前端前台，后端守护；前端 Ctrl+C 退出时自动停后端）
./scripts/dev.sh

# 停止后端
./scripts/stop-backend.sh

# 重新构建
./scripts/build.sh              # Debug
./scripts/build.sh --release    # Release + publish
```

## 端口

| 端口 | 服务 |
| ---: | --- |
| 5080 | 后端 (内置静态前端 `dist/`) |
| 5173 | Vite 开发服务器（可选） |

仅在迭代前端时需要 5173；纯后端调用直接访问 5080 即可，前端代码已 `vite build` 到 `dist/`。

## PID 与日志

| 文件 | 内容 |
| --- | --- |
| `/tmp/rss-reader.pid` | 后端守护进程 PID |
| `/tmp/rss-reader.log` | 后端 stdout/stderr |

## 注意

`scripts/start-backend.py` 是早期调试脚本，使用 Python `os.fork()` 双 fork 守护化，
新版 `start-backend.sh` 已经覆盖其功能，建议直接使用 shell 版本。
