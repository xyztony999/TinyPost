# Changelog

本项目遵循 [Keep a Changelog](https://keepachangelog.com/zh-CN/1.1.0/) 风格，版本号遵循 [语义化版本](https://semver.org/lang/zh-CN/)。

## [Unreleased]

### Added

- 官网与使用手册（`website/`，纯静态零外链）：夜间调度台风格首页（下载、特性、数据本机说明）、手册速览页与 12 篇使用文档（快速开始、界面速览、环境与变量、鉴权与证书、请求体、集合与集合运行、历史与导入导出、设置、快捷键、数据与兼容、安装与卸载、常见问题）。

### Fixed

- 设置页数据区的备份提示改为与实现一致的表述：备份导出的是单个 `.db` 文件（SQLite 数据库副本），不再是旧文案里的「单个 JSON 文件」。

### Removed

- 退役并移除 Electron 老客户端的残留文件：`src/`、`public/`、`resources/`、electron-builder / electron-vite / TypeScript / Vitest 配置、`.vscode/extensions.json` 以及 `package.json` / `package-lock.json`；发布版本号的唯一来源改为 `dotnet/Directory.Build.props` 的 `<Version>`（打包脚本与 Release 工作流同步调整）。
- 技术栈 profile（`dotnet-core` / `dotnet-desktop`）迁回 ai-project-engine 引擎仓纳管，`.claude/` 挂载按当前引擎重新同步：栈文档去掉了对已删除 Electron `src/` 的引用、改以 D3 契约与既有 Core 用例为行为事实源，并清理了遗留的 React 栈文件与依赖 `src/` 的旧交叉核对脚本。

## [0.4.0] - 2026-12-20

### Added

- 品牌 Logo 接入：Windows 标题栏与任务栏使用应用图标并显示品牌标记，Windows / Linux 双端顶栏与「关于」页使用矢量品牌 Logo（沿用 `brand/` 现有标识，无需重设计）。
- 新增「设置」页与「关于」页（双端）：设置页集中管理超时、跟随重定向、允许不安全证书、数据库位置与备份恢复、快捷键说明；关于页展示版本、构成与开源许可。
- Windows 客户端支持自定义深色标题栏（扩展内容到标题栏），标题栏与系统按钮随明暗主题联动。
- Windows / Linux 客户端加入统一节拍的动效（时长集中在共享的 `Motion` 令牌）：页面切换沿用 WinUI 默认导航过渡（与 dev-toolbox 侧栏切换一致：旧页原地淡出，新页在下方显现后自下而上滑入）、弹层遮罩与卡片进出、Toast 升起落下、insecure 警示条落下、运行面板 / 响应到达 / 标签页内容淡入、启动遮罩淡出；动画被打断时从当前显示值接着走，不闪现终态。
- 动效遵循系统「减少动态效果」：Windows 读 `UISettings.AnimationsEnabled`，Linux 读 GNOME / KDE 的动画开关；环境变量 `TINYPOST_REDUCED_MOTION=0/1` 可强制开关。
- Avalonia 动效测试工程 `dotnet/Clients/tests/TinyPost.Avalonia.Tests`：无头 Skia 渲染下逐帧采样透明度 / 位移 / 可见性，并对强调色、按钮状态做像素断言；探针可导出逐帧 PNG（`--live` 为真窗口时间轴模式，供没有 UI 自动化的环境抓真实合成器的帧）。

### Changed

- 超时改为紧凑步进控件（− / 输入框 / + ），移出顶栏设置，界面更宽松。
- 放宽整体布局间距（卡片内边距、外边距、按钮高度、列表行距、默认窗口 1320×880），对齐原始客户端的宽松节奏。
- 主按钮、危险按钮的悬停 / 按下 / 禁用态保持在品牌色系内（悬停加深）；ghost 按钮禁用时保持透明底；内容对话框在默认按钮是「关闭 / 取消」时该按钮显示为 ghost 样式。
- 深色主题下强调色之上的文字与复选框对勾改用深色（对比度约 6.4:1，此前白字约 3:1）。

### Fixed

- 修复深色主题下系统标题栏为白边的问题。
- 修复 Avalonia 端 Tab 标题字号过大的问题。
- 修复 Linux 客户端主按钮、复选框等实际渲染为系统蓝的问题：Avalonia 的 Fluent 控件从主题内部解析强调色，在应用资源里覆写 `SystemAccentColor` 不生效，改由 `FluentTheme.Palettes` 调色板接管。
- 修复 Windows 客户端内容对话框默认按钮、输入框焦点下划线为系统蓝的问题：`ContentDialog` 会把默认按钮强制换成 `AccentButtonStyle`，现于应用级覆写 `AccentButton*` 画刷与 `SystemAccentColor`。
- 修复 Windows 客户端「设置」页内容整体偏右的问题：WinUI 的 `ScrollViewer` 会把窄于宽度上限的限宽内容排到右侧，改为在 `ScrollViewer` 内先包一层占满视口的 Grid 再放限宽列（列居中，滚动条仍在窗口右缘；「关于」页同步调整）。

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

[0.4.0]: https://github.com/xyztony999/TinyPost/releases/tag/v0.4.0
[0.3.0]: https://github.com/xyztony999/TinyPost/releases/tag/v0.3.0
[0.2.0]: https://github.com/xyztony999/TinyPost/releases/tag/v0.2.0
[0.1.0]: https://github.com/xyztony999/TinyPost/releases/tag/v0.1.0
