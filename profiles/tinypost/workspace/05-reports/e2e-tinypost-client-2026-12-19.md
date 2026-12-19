# tinypost-client 复核验证报告 — Windows E2E、UI 走查与发布流水线

| 属性 | 值 |
|------|-----|
| 模块 | tinypost-client |
| 版本 | v1.0 |
| 日期 | 2026-12-19 |
| 类型 | 交付后复核验证（E2E / 运行态 UI 走查 / 发布产物） |
| 结论 | Windows 客户端 E2E 通过（Debug 与发布 zip exe）；三平台发布产物已构建并校验；发现并修复 5 项运行态/发布问题 |

## 1. 入口遗留项复核

| 原遗留项 | 处置 | 证据 |
|----------|------|------|
| Clients 27 个测试未纳入构建门禁 | 已纳入：dotnet-desktop 栈 `stack.build.command` 更新为 `dotnet build dotnet/Clients/TinyPost.Clients.sln --nologo && dotnet test dotnet/Clients/TinyPost.Clients.sln --nologo --no-build`；同步 `.claude` 挂载与栈模板 | Core 112 通过 / Clients 27 通过，exitCode=0 |
| 真实环境 E2E 未执行 | 新增并执行 Windows 客户端 E2E（真实 WinUI exe + 隔离数据目录 + 本地 mock HTTP + 截图） | `dotnet test dotnet/e2e/TinyPost.WinUI.E2E/TinyPost.WinUI.E2E.csproj` 通过（Debug 与发布 zip exe 各一轮） |
| UI 运行态手工/截图走查未执行 | 随 E2E 捕获 14 张运行态截图并逐张核对；发现 5 项问题并修复后重跑通过 | `05-reports/e2e-tinypost-client-2026-12-19/01-initial.png` ~ `14-after-restart.png` |
| 安装包 / 发布产物未构建 | 重建发布流水线（`scripts/package-release.py` + CI/Release 工作流 + README）；Windows 产出 setup exe + 便携 zip，Linux 产出 deb + rpm，本地实际产出并校验 | `dist-installer/`（见 §4） |

## 2. Windows 客户端 E2E（FlaUI UIA3）

- 工程：`dotnet/e2e/TinyPost.WinUI.E2E/`（不在主 sln 内，避免 CI 无桌面会话时依赖 GUI；本地运行见 `dotnet/e2e/README.md`）
- 隔离：Core `AppPaths` 新增环境变量 `TINYPOST_DATA_DIR` 覆盖（默认仍为 `%APPDATA%/tinypost`、`~/.config/tinypost`）；E2E 每次使用独立临时目录，不触碰本机旧库；Core 新增对应单元测试（Core 用例 111 → 112）。
- Mock：本地 `HttpListener` 提供 `/login`（返回 token + `Set-Cookie: session=e2e-cookie`）与 `/profile`（校验 `Authorization: Bearer tok-e2e-123` 与 Cookie）。
- 通过的主流程（单个测试函数，全部断言通过）：
  1. 启动新库 → 默认激活环境创建、空集合态、截图
  2. 新建集合「E2E 登录链」→ 对话框文案/落库
  3. POST `/login` + raw JSON 体 → 发送 → 响应区显示 200 与 `tok-e2e-123`；历史落库；Cookie 罐落库
  4. 提取到变量 `$.token → token` → 激活环境变量落库 `tok-e2e-123`
  5. 保存请求「登录」→ `saved_requests` 落库
  6. 新建 GET `/profile`（Headers 加 `Authorization: Bearer {{token}}`）→ 另存为「获取用户」
  7. 集合运行（登录 → 获取用户）→ mock 收到 `Bearer tok-e2e-123` 且 `Cookie` 含 `session=e2e-cookie`；运行面板显示两步成功；历史累计 ≥3
  8. 勾选/取消「允许不安全证书」→ 警示条出现/消失（TP-BR-08）
  9. 历史页「清空」→ 二次确认对话框出现（文案「清空全部历史记录？」）→ 取消后历史保留
  10. 环境编辑器显示提取的 token、Cookie 条目；关闭
  11. 关闭重启（同一数据目录）→ 集合/请求/变量持久化恢复
- 发布产物验证：解压 `dist-installer/TinyPost-0.2.0-win-x64-portable.zip` 后以 `TINYPOST_WINUI_EXE` 指向解压目录的 `TinyPost.WinUI.exe` 重跑同一 E2E，通过；`TinyPost-0.2.0-win-x64-setup.exe` 静默安装/卸载验证通过（安装目录、`TinyPost.WinUI.pri`、开始菜单/桌面快捷方式、卸载注册表项、`uninstall.exe /S` 后清理干净）。

## 3. UI 运行态走查发现与修复

| # | 问题（证据） | 修复 | 复核 |
|---|-------------|------|------|
| F1 | 150% DPI 下 `AppWindow.Resize(1280,840)` 按物理像素计算，窗口仅 853 DIP 宽：顶栏「环境」下拉与右侧内容重叠、编辑器头部提示与 TLS 摘要重叠（首轮 853×560 截图） | `MainWindow.xaml.cs` 用 `GetDpiForWindow` 缩放初始尺寸与最小尺寸（960/640 DIP） | 1920×1260 截图布局正常；顶栏/头部无重叠 |
| F2 | 首次启动空库时环境下拉显示空白（重启后才显示「本地 · 激活」） | `ApplyEnvironments` 填充集合后无条件重通知 `SelectedEnvironmentIndex`；WinUI 下拉改用 `DisplayMemberPath="DisplayName"` | 首启截图顶栏显示「本地 · 激活」 |
| F3 | 环境编辑器 Cookie 行溢出：HostOnly/删除等列被 ContentDialog 默认 MaxWidth=548 裁剪（13-env-editor 首轮） | WinUI `EnvEditorDialog` 资源覆盖 `ContentDialogMaxWidth=800` + 内容 `MinWidth=720`；Avalonia 遮罩面板同步 `MinWidth=720` | 截图 8 列全部可见 |
| F4 | 侧栏请求项行名称/URL 被操作按钮挤到只剩 1 字宽（09-collection-run 首轮） | WinUI + Avalonia 请求项模板改为两行：首行把手/方法徽标+名称/参与运行；次行 URL（省略号）/重命名·复制·删除 | 截图「登录」「获取用户」完整显示，URL 省略号正常 |
| F5 | WinUI Release `dotnet publish` 产物启动崩溃 0xc000027b（`Microsoft.UI.Xaml.dll`）：发布输出缺少 `TinyPost.WinUI.pri`/xbf（`EnableMsixTooling=false`） | `TinyPost.WinUI.csproj` 改 `EnableMsixTooling=true`；desktop-specs 模板同步说明；重新打包 | 解压发布 zip 的 exe 启动正常且 E2E 全过 |

## 4. 发布流水线与产物

- 产物格式：**Windows = setup exe + 便携 zip；Linux = deb + rpm**（不再发布 tar.gz）。
- 脚本：`scripts/package-release.py`
  - Windows：`dotnet publish` win-x64 → `TinyPost-<ver>-win-x64-portable.zip` + NSIS 安装包 `TinyPost-<ver>-win-x64-setup.exe`（`scripts/tinypost.nsi`，用户级安装到 `%LOCALAPPDATA%\Programs\TinyPost`，创建开始菜单/桌面快捷方式与卸载注册表项；图标 `brand/tinypost.ico`）
  - Linux：`dotnet publish` linux-arm64 / linux-x64 → `dpkg-deb --build` 生成 deb、`rpmbuild -bb --target` 生成 rpm（spec：/opt/TinyPost + /usr/bin/tinypost 包装脚本 + .desktop/图标/copyright；`AutoReqProv: no` + 显式 Requires）
  - Windows 上执行 Linux 打包时自动委托默认 WSL（需 `python3` + `dpkg-deb` + `rpmbuild`）；CI 在 ubuntu-latest 上原生运行
- 工作流：
  - `.github/workflows/ci.yml`：Core + Clients 构建与测试（Clients 门禁含 27 个共享表现层测试）
  - `.github/workflows/release.yml`：version → verify → package-windows ∥ package-linux → 汇总 SHA256SUMS → 草稿 Release
- README 已更新为 WinUI 3 + Avalonia 双端架构、开发/E2E/打包说明。
- 本地产物（`dist-installer/`，2026-12-19）：

| 产物 | 大小 | SHA256 |
|------|------|--------|
| `TinyPost-0.2.0-win-x64-setup.exe` | 58.8 MiB | `8f8c3c4aee37f9eae0300a6339a7dcbb653682fa26b2ea207bd5ff381850f18f` |
| `TinyPost-0.2.0-win-x64-portable.zip` | 82.8 MiB | `a43c28f84744f869d3550920e8a76d8fdbea079a76292ca46c59e799cf3cfb23` |
| `tinypost_0.2.0_arm64.deb` | 29.2 MiB | `2b474160ac605e9f062d2e1976995a5474990c7c00051240b266795844c657ab` |
| `tinypost-0.2.0-1.aarch64.rpm` | 29.3 MiB | `85e82cf8bf278cbf462e396fcb82c516d0f990d08da41c219b1261f192015195` |
| `tinypost_0.2.0_amd64.deb` | 31.3 MiB | `5fde646f2404ccd6c6b4e4ae1334b0e92d1afed79f360734eab904a181df10a4` |
| `tinypost-0.2.0-1.x86_64.rpm` | 31.3 MiB | `3003c36c021a0bd5925dbb3c1443dc94403e8bf320b8a3ee664d0c17773e5b55` |

- 校验结果：
  - setup exe：静默安装/卸载通过（目录、快捷方式、卸载注册表、`uninstall.exe /S` 清理）；安装目录含 `TinyPost.WinUI.exe`、`TinyPost.WinUI.pri`
  - portable zip 516 条：含 `TinyPost/TinyPost.WinUI.exe`、`TinyPost/TinyPost.WinUI.pri`、LICENSE；解压 exe 通过完整 E2E
  - Linux 发布 ELF 架构：arm64 `e_machine=183`（AArch64）、x64 `e_machine=62`（x86-64）；含 `libSkiaSharp.so`/`libHarfBuzzSharp.so`/`libe_sqlite3.so` 对应架构
  - deb（dpkg-deb 校验）：Package/Version/Architecture=arm64/amd64，Installed-Size 与 Depends 齐全；含 `/opt/TinyPost/TinyPost.Avalonia`（0755）、`/usr/bin/tinypost`、`.desktop`、图标、copyright；242 条目
  - rpm（rpm 6 校验）：`rpm -K --nosignature` 摘要 OK；`rpm -qip` Architecture=aarch64/x86_64、Version 0.2.0、Release 1；`rpm -qlp` 230 个文件，含 `/opt/TinyPost/...`、`/usr/bin/tinypost`、`.desktop`、图标、copyright

## 5. 未覆盖项（本机无法验证）

- Linux/麒麟运行态未在本机执行（仅交叉发布 + ELF 架构 + deb/rpm 元数据/载荷校验）
- `.deb` / `.rpm` 在真实 Linux 环境的实际安装与启动未验证（无对应目标机；rpm 仅在 WSL 做元数据与摘要校验）
- Avalonia 客户端运行态截图走查未执行（仅共享 ViewModel/布局同步修改 + 编译通过）
- Windows 客户端 E2E 依赖交互式桌面会话，未加入 CI 自动任务（本地命令见 `dotnet/e2e/README.md`）

## 6. 变更文件清单（本次复核）

- `dotnet/Core/src/TinyPost.Core/Utilities/AppPaths.cs` + `dotnet/Core/tests/.../FormatTests.cs`（数据目录覆盖）
- `dotnet/Clients/src/TinyPost.App.Shared/ViewModels/MainViewModel.Collections.cs`（环境下拉通知）
- `dotnet/Clients/src/TinyPost.WinUI/MainWindow.xaml` / `MainWindow.xaml.cs` / `TinyPost.WinUI.csproj`
- `dotnet/Clients/src/TinyPost.Avalonia/MainWindow.axaml`
- `dotnet/e2e/`（新增 E2E 工程与说明）
- `scripts/package-release.py`（新增）、`scripts/tinypost.nsi`、`brand/tinypost.ico`、`scripts/pack-deb.sh`（移除，Electron 退役）
- `.github/workflows/ci.yml`、`.github/workflows/release.yml`、`README.md`
- `profiles/tinypost/workspace/INDEX.md`、本报告与 `e2e-tinypost-client-2026-12-19/` 截图目录
- 引擎仓栈 `dotnet-desktop`（插件 payload）：构建门禁含 Clients 测试、desktop-specs 模板补 `EnableMsixTooling=true`；已 `sync` 到 `.claude/`

## 更新记录

| 版本 | 日期 | 更新说明 |
|------|------|---------|
| v1.0 | 2026-12-19 | 初始生成：用户四项复核意见闭环（门禁纳测试、Windows E2E、截图走查与修复、发布流水线与产物） |
