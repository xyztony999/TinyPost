# 发版规定 / Release Policy

> 适用范围：TinyPost 桌面客户端（github.com/xyztony999/TinyPost，Windows WinUI 3 + Linux Avalonia，共享 .NET 核心库）。
> 核心原则：**版本号与 GitHub Release 代表一次可安装的客户端构建**，不是每次 commit 都发版。

## 一、什么改动才发版（跳版本号 + 打 tag）

会影响安装包 / 便携包的改动：

- `dotnet/` 下的代码（Core、Clients、共享表现层）
- `scripts/package-release.py`、`scripts/tinypost.nsi` 等打包相关改动
- 品牌、图标、安装器资源等会进产物的文件

多个改动攒批，一次发一个 Release，不逢 commit 必发。

## 二、什么改动不发版（只 commit + push）

- 纯文档：README、CHANGELOG、`profiles/` 下的设计产物与报告、`.claude/`
- CI 配置（不改变产物形态时）
- 发版相关提交（版本号、CHANGELOG 小节）随下一次发版一起提交

## 三、版本号方案（语义化 `0.MINOR.PATCH`）

| 位 | 含义 | 例子 |
|----|------|------|
| MINOR | 新能力 / 大改动 | 0.3.0 双端原生客户端（WinUI 3 + Avalonia） |
| PATCH | 修复与小改进 | 修复打包脚本在中文日志下失败 |

- **唯一版本源**：`dotnet/Directory.Build.props` 的 `<Version>`（`release.yml` 在手动触发且未填 `version` 时读它；打 tag 时取 tag 去 `v` 前缀）
- tag 名固定 `vX.Y.Z`；`CHANGELOG.md` 的版本小节标题为 `## [X.Y.Z] - YYYY-MM-DD`
- 当前基线：`0.4.0`

## 四、发版时机（默认手动）

- 代码改动先 commit + push 攒着；**维护者明确说发版才打 tag**
- 发版前确认 `dotnet/Directory.Build.props` 的 `<Version>` 与准备打的 tag 一致（两者不一致会导致 Release 名与产物名错位）

## 五、发版 checklist（打 tag 前必做）

1. **查并行 WIP**：`git status`，只提交本次要发布的改动；工作区里其他会话的改动不要卷进来。
2. **查最新版本**：`git tag --list 'v*'`、`gh release list`，避免撞号。
3. **写版本与 CHANGELOG**：`dotnet/Directory.Build.props` 的 `<Version>` bump；把 `CHANGELOG.md` 的 `[Unreleased]` 整理成 `## [X.Y.Z] - YYYY-MM-DD` 小节（Added / Changed / Fixed），留空新的 `[Unreleased]`。
4. **同步文档（DR-03）**：功能/安装方式有变化时更新 `README.md`（功能范围、目录、发版说明）。
5. **本地门控**：
   ```bash
   dotnet build dotnet/Core/TinyPost.Core.sln --nologo
   dotnet test dotnet/Core/TinyPost.Core.sln --nologo --no-build
   dotnet build dotnet/Clients/TinyPost.Clients.sln --nologo
   dotnet test dotnet/Clients/TinyPost.Clients.sln --nologo --no-build
   ```
   Windows 客户端行为有变化时补跑 E2E：`dotnet test dotnet/e2e/TinyPost.WinUI.E2E/TinyPost.WinUI.E2E.csproj --nologo`。
6. **提交并推送 `master`**，等 `ci.yml` 变绿。
7. **打 tag 推送**：`git tag vX.Y.Z && git push origin vX.Y.Z`；或在 Actions 手动运行 `Release` 并填 `version`。
8. **等 Release 工作流全绿**（version → verify → package-windows / package-linux → release）：
   - Windows：`TinyPost-<版本>-win-x64-setup.exe`、`TinyPost-<版本>-win-x64-portable.zip`
   - Linux：`tinypost_<版本>_arm64.deb`、`tinypost_<版本>_amd64.deb`、`tinypost-<版本>-1.aarch64.rpm`、`tinypost-<版本>-1.x86_64.rpm`
   - `SHA256SUMS.txt`
9. **发布草稿**：`release.yml` 建的是 **Draft Release**——打开 GitHub Releases 草稿，核对标题（`TinyPost vX.Y.Z`）、正文与产物齐全后点 **Publish release**。
10. **通知升级**：告知下载地址与安装命令（见下节）。

### 漏步恢复

- tag 推错或 CI 挂：删本地+远端 tag（`git tag -d vX.Y.Z && git push origin :refs/tags/vX.Y.Z`）→ 修复提交 → 在新 commit 重打同名 tag。
- 草稿 Release 产物不对：删掉草稿（或修后重打 tag 新建）；正式 Release 发布后不要改 tag。
- Linux 打包失败：检查 `package-release.py` 与 rpm 安装（workflow 已自动装 `rpm`）；Windows 侧 CI 会自动安装 NSIS。

## 六、安装与升级口径

- **Windows**：`TinyPost-<版本>-win-x64-setup.exe`（用户级安装，无需管理员）或 `TinyPost-<版本>-win-x64-portable.zip`（解压运行 `TinyPost/TinyPost.WinUI.exe`）
- **Linux（deb）**：
  ```bash
  sudo dpkg -i tinypost_<版本>_arm64.deb   # 银河麒麟桌面 V10 SP3 arm64
  sudo dpkg -i tinypost_<版本>_amd64.deb   # 通用 Linux x64
  ```
- **Linux（rpm）**：
  ```bash
  sudo rpm -ivh tinypost-<版本>-1.aarch64.rpm
  sudo rpm -ivh tinypost-<版本>-1.x86_64.rpm
  ```
- 校验：`sha256sum -c SHA256SUMS.txt`；数据默认路径与 v0.2.0 兼容（见 README）
