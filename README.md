# TinyPost

[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![CI](https://github.com/xyztony999/TinyPost/actions/workflows/ci.yml/badge.svg)](https://github.com/xyztony999/TinyPost/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/xyztony999/TinyPost?display_name=tag)](https://github.com/xyztony999/TinyPost/releases/latest)

> 发版规则见 [RELEASING.md](RELEASING.md)，参与贡献见 [CONTRIBUTING.md](CONTRIBUTING.md)。

轻量本地 API 客户端：不上云、可内网离线使用，数据存本机 SQLite。Windows 端使用 **WinUI 3**、Linux 端使用 **Avalonia UI**，双端共享 .NET 核心库并兼容 v0.2.0 的 SQLite 数据库与便携备份格式。

> 原 Electron 客户端已于 2026-12-19 由双端原生客户端取代并退役，其源码与构建配置已于 2026-12-20 从仓库移除。

## 目标平台

| 平台 | 架构 | 说明 |
|---|---|---|
| Windows | x64 | 日常开发 / 办公机（WinUI 3 / Windows App SDK） |
| 银河麒麟桌面 **V10 SP3** | arm64 | 信创内网（鲲鹏 / 飞腾）（Avalonia UI） |
| 通用 Linux | x64 | 主流发行版（Avalonia UI） |

## 技术栈

- **Windows 客户端**：WinUI 3 + C#/.NET 8（`dotnet/Clients/src/TinyPost.WinUI`）
- **Linux 客户端**：Avalonia UI 11 + C#/.NET 8（`dotnet/Clients/src/TinyPost.Avalonia`）
- **共享表现层**：`TinyPost.App.Shared`（MVVM，双端共用 ViewModel/状态/文案）
- **共享核心库**：`TinyPost.Core`（net8.0：Microsoft.Data.Sqlite、HttpClient、变量渲染、JSONPath、Cookie 罐、导入导出、便携备份）
- **测试**：xUnit（Core 112 用例 + 共享表现层 27 用例）；Windows 客户端 E2E 使用 FlaUI + 本地 HttpListener（`dotnet/e2e/TinyPost.WinUI.E2E`）
- **发布打包**：`scripts/package-release.py` 生成 Windows setup exe + 便携 zip、Linux deb + rpm 与 SHA256SUMS

## 本机开发（Windows）

需要 .NET SDK 8.0。

```bash
# 构建与测试（构建门禁）
dotnet build dotnet/Core/TinyPost.Core.sln --nologo
dotnet test dotnet/Core/TinyPost.Core.sln --nologo --no-build
dotnet build dotnet/Clients/TinyPost.Clients.sln --nologo
dotnet test dotnet/Clients/TinyPost.Clients.sln --nologo --no-build

# 运行 Windows 客户端（Debug 构建）
dotnet/Clients/src/TinyPost.WinUI/bin/x64/Debug/net8.0-windows10.0.19041.0/TinyPost.WinUI.exe

# Windows 客户端 E2E（真实 exe + 隔离数据目录 + 运行态截图）
dotnet test dotnet/e2e/TinyPost.WinUI.E2E/TinyPost.WinUI.E2E.csproj --nologo
```

数据默认路径与 v0.2.0 兼容：Windows `%APPDATA%\tinypost\tinypost.db`，Linux `~/.config/tinypost/tinypost.db`；可用环境变量 `TINYPOST_DATA_DIR` 指定隔离数据目录（测试/便携）。

## 发布打包

```bash
# Windows 目标（需要 NSIS makensis：设置 MAKENSIS 环境变量，或安装后在 PATH/默认目录）
python scripts/package-release.py --version 0.2.0 --targets win-x64
# Linux 目标（Windows 下自动委托带 dpkg-deb + rpmbuild 的默认 WSL；Linux 上直接运行）
python scripts/package-release.py --version 0.2.0 --targets linux-arm64,linux-x64
# 全量三平台（Windows + WSL）
python scripts/package-release.py --version 0.2.0
# 产物在 dist-installer/：
#   TinyPost-<ver>-win-x64-setup.exe      NSIS 安装包（用户级，无需管理员）
#   TinyPost-<ver>-win-x64-portable.zip   便携包（解压运行 TinyPost/TinyPost.WinUI.exe）
#   tinypost_<ver>_arm64.deb / tinypost_<ver>_amd64.deb
#   tinypost-<ver>-1.aarch64.rpm / tinypost-<ver>-1.x86_64.rpm
#   SHA256SUMS.txt
```

Linux 安装：

```bash
sudo dpkg -i tinypost_*_arm64.deb            # 麒麟 V10 SP3 arm64
sudo dpkg -i tinypost_*_amd64.deb            # 通用 Linux x64
sudo rpm -ivh tinypost-*-1.aarch64.rpm       # RPM 系 arm64
sudo rpm -ivh tinypost-*-1.x86_64.rpm        # RPM 系 x86_64
```

## GitHub Actions

| 工作流 | 触发 | 作用 |
|---|---|---|
| [ci.yml](.github/workflows/ci.yml) | `master` push / PR | Core + Clients 构建与测试（含共享表现层 27 用例） |
| [release.yml](.github/workflows/release.yml) | `v*` 标签或手动运行 | verify → package-windows（setup exe + 便携 zip）∥ package-linux（deb + rpm，arm64/x64）→ **Draft Release** |

发版步骤：

1. 确认 `dotnet/Directory.Build.props` 的 `<Version>`
2. 合并到 `master` 后打标签并推送：

```bash
git checkout master
git pull
git tag v0.2.0
git push origin v0.2.0
```

3. 在 Actions 查看 `Release`
4. 打开 GitHub Releases 草稿，检查产物后 Publish

## 功能范围

- REST：方法 / URL / Headers / Query / Body（raw / form-data / urlencoded）
- Auth：Bearer / Basic / API Key
- 环境变量：`{{baseUrl}}`、`{{token}}`；JSONPath 提取写回；按环境隔离 Cookie 罐；TLS 客户端证书
- 集合管理、集合运行（登录链回放）、请求历史
- Postman Collection v2.1 导入、cURL 导入、便携备份/恢复
- 跟随系统的明/暗主题；墨水与纸设计令牌
- 「设置」页与「关于」页：超时、跟随重定向、允许不安全证书、数据库位置与备份恢复；版本、构成与开源许可
- 统一节拍的界面动效（含页面切换、弹层、提示条等），遵循系统「减少动态效果」

## 目录

```
TinyPost/
  dotnet/Core/                   共享核心库 TinyPost.Core + 测试
  dotnet/Clients/                WinUI 3 / Avalonia / App.Shared + 测试
  dotnet/e2e/                    Windows 客户端 E2E（FlaUI + 本地 mock）
  profiles/tinypost/             设计/PRD/契约/交互/门控报告/知识库
  scripts/package-release.py     三平台发布打包脚本
  .github/workflows/             CI / Release
```

## License

[MIT](LICENSE)
