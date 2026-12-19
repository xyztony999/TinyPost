# Changelog

本项目遵循 [Keep a Changelog](https://keepachangelog.com/zh-CN/1.1.0/) 风格，版本号遵循 [语义化版本](https://semver.org/lang/zh-CN/)。

## [0.3.0] - 2026-12-19

### Added

- Windows 客户端使用 **WinUI 3**（C#/.NET 8）原生实现，Linux 客户端使用 **Avalonia UI 11**（C#/.NET 8）重新实现；双端共享 `TinyPost.Core` 核心库（SQLite 访问、HTTP 传输、变量渲染、JSONPath、Cookie 罐、Postman/cURL 导入、便携备份）与 `TinyPost.App.Shared` 共享表现层。
- 全功能对齐 v0.2.0：请求构建与发送、集合运行、集合管理、环境与执行上下文、历史记录、导入导出、应用设置；包含墨水与纸设计令牌、明暗主题跟随系统、insecure 警示条、危险操作二次确认、键盘快捷键与拖拽排序。
- Windows 发布产物：`TinyPost-<version>-win-x64-setup.exe`（NSIS 用户级安装包，无需管理员权限）与 `TinyPost-<version>-win-x64-portable.zip`（便携包）。
- Linux 发布产物：`.deb`（`arm64` / `amd64`）与 `.rpm`（`aarch64` / `x86_64`）。
- 发布打包脚本 `scripts/package-release.py` 与 NSIS 脚本 `scripts/tinypost.nsi`；CI / Release 工作流覆盖 Core 112 个与 Clients 27 个单元测试，并分别打包 Windows 与 Linux 产物。
- Windows 客户端端到端测试工程 `dotnet/e2e/TinyPost.WinUI.E2E`（FlaUI + 本地 mock HTTP），覆盖发送、响应、提取变量、保存、集合运行（Bearer 变量与 Cookie 罐）、insecure 警示、二次确认、环境编辑与重启持久化，并输出运行态截图。
- 数据兼容：直接读取 v0.2.0 的 SQLite 5 表数据库与便携备份 JSON；默认数据路径保持 `%APPDATA%\tinypost\tinypost.db` 与 `~/.config/tinypost/tinypost.db`；新增环境变量 `TINYPOST_DATA_DIR` 覆盖数据目录（测试/便携）。
- `tinypost-client` 设计档案：D0-D4、Gate 1 / Gate 2 报告、E2E 与发布复核报告（BA/AA/FL v3.0、PRD 与领域模型 v1.0、API 与 UI 契约 v1.0、PageSpec v1.0）。

### Changed

- 目标平台扩展为三平台：Windows x64、银河麒麟桌面 V10 SP3 arm64、通用 Linux x64。
- 业务规则 TP-BR-03 调整为三平台行为等价，并解除「禁止平台原生依赖」限制（允许原生依赖，但须三平台均可运行）；TP-BR-01/02 等红线不变。
- 修复高 DPI 下窗口尺寸未按 DPI 缩放、首次启动环境下拉显示空白、环境编辑器 Cookie 列被对话框宽度裁剪、侧栏请求项名称/URL 被按钮挤压、WinUI 发布产物缺少 PRI 导致启动崩溃等问题。

### Removed

- 移除 Electron 32 / React 19 客户端构建与发布链；原 `src/` 保留为行为参考，不再进入构建与打包流程；移除 `scripts/pack-deb.sh`。

### Security

- 保持离线优先与敏感数据不出本机：无遥测、崩溃上报、云同步或外发统计；token、密码、Cookie、客户端证书口令不写入日志或备份之外的位置。

## [0.2.0] - 2026-08-23

### Added

- Electron 本地 API 客户端：请求构建与发送、集合运行、环境变量与 Cookie 罐、历史记录、Postman 导入、便携备份。
- MIT 许可证与 Linux `.deb` 打包元数据。

### Fixed

- 修正 `package-lock.json` 跨平台可选依赖，保证 `npm ci` 在 Linux 与 Windows 一致。

## [0.1.0] - 2026-08-02

### Added

- 首个版本：基于 Electron + React + TypeScript 的本地离线 API 调试客户端，数据存本机 SQLite。

[0.3.0]: https://github.com/xyztony999/TinyPost/releases/tag/v0.3.0
[0.2.0]: https://github.com/xyztony999/TinyPost/releases/tag/v0.2.0
[0.1.0]: https://github.com/xyztony999/TinyPost/releases/tag/v0.1.0
