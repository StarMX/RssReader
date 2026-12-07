# RSS Reader

本地自托管 RSS 阅读器。后端 .NET 10 AOT + SQLite，前端 Vue 3 + Vite。

## 快速开始

```bash
# 开发模式（前后端分离）
make dev

# 生产构建（前端构建 + 后端 AOT 发布为单文件二进制）
make build
./publish/RssReader.Api
```

详细规范见 `.trae/specs/rss-subscription-system/`。
