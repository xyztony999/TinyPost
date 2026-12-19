# 参与贡献 / Contributing

TinyPost 是轻量本地 API 客户端：不上云、可内网离线使用，数据存本机 SQLite。Windows 端使用 WinUI 3，Linux 端使用 Avalonia UI，双端共享 .NET 核心库。动手改之前先读一遍 [README](README.md) 和 [RELEASING.md](RELEASING.md)。

## 开发环境

| 依赖 | 版本 | 说明 |
|---|---|---|
| .NET SDK | 8.0 | Core、WinUI 3 / Avalonia 客户端与测试 |
| Python | 3.12 | 只在本机打包时用（`scripts/package-release.py`），CI 自动装 |
| NSIS（`makensis`） | — | 本地打 Windows 安装包时需要；CI 会自动安装 |
| Windows | — | WinUI 3 构建与 FlaUI E2E 需要 |

```bash
# 构建与测试（构建门禁）
dotnet build dotnet/Core/TinyPost.Core.sln --nologo
dotnet test dotnet/Core/TinyPost.Core.sln --nologo --no-build
dotnet build dotnet/Clients/TinyPost.Clients.sln --nologo
dotnet test dotnet/Clients/TinyPost.Clients.sln --nologo --no-build

# Windows 客户端 E2E（真实 exe + 本地 HttpListener + 隔离数据目录）
dotnet test dotnet/e2e/TinyPost.WinUI.E2E/TinyPost.WinUI.E2E.csproj --nologo

# 本地打包（产物在 dist-installer/）
python scripts/package-release.py --version 0.3.0 --targets win-x64
python scripts/package-release.py --version 0.3.0 --targets linux-arm64,linux-x64
```

## 目录结构

```
dotnet/Core/                共享核心库 TinyPost.Core + 测试
dotnet/Clients/             WinUI 3 / Avalonia / App.Shared 与测试
dotnet/e2e/                 Windows 客户端 E2E（FlaUI + 本地 mock）
scripts/package-release.py  三平台发布打包脚本
profiles/tinypost/          设计档案 / 知识库 / 门控报告（ai-project-engine 工作区）
.github/workflows/          ci.yml（构建测试）/ release.yml（tag 发版）
```

## 分支与提交

- `master` 为主分支；小改动直接提交，大改动可切短分支合并
- 提交信息写清改了什么；可用 Conventional Commits 前缀（`feat:` / `fix:` / `docs:`），中英文均可
- 一个提交只做一件事；只 `git add` 自己的改动，不要卷入工作区里其他会话的未提交文件
- 用户可见的变化同步写 `CHANGELOG.md` 的 `[Unreleased]` 小节（Keep a Changelog 风格），发版时整理成正式小节
- 改了功能/安装方式时同步更新 `README.md`（引擎规则 DR-03）

## 约定

- 设计文档、接口契约与门控报告在 `profiles/tinypost/workspace/`；接口字段、页面行为与设计的偏差要回写对应文档；改了领域划分或库表映射后按引擎规则运行 `engine-cli doccenter` 刷新 `doc-center.json`（DR-04）
- 数据库兼容性：SQLite 数据路径与便携备份格式保持向后兼容（Windows `%APPDATA%\tinypost\tinypost.db`，Linux `~/.config/tinypost/tinypost.db`，可用 `TINYPOST_DATA_DIR` 隔离）
- 测试不依赖真实外网与真实用户数据目录；涉及数据目录的测试用 `TINYPOST_DATA_DIR` 指向临时目录

## 报告问题

提 issue 时请带上：TinyPost 版本、操作系统与架构、复现步骤、相关日志或截图；不要贴包含凭据的请求内容。
