# 双端桌面栈 — 前端规则（desktop-frontend-rules）

> 📎 全文级参考示例声明（参考实现）：本文中的路径/名称仅为示例，执行以项目实际为准。
> **层级**：L2 技术栈 profile 规则，随栈激活挂载生效。Gate 2 等价规则集。

## 🔴 CRITICAL（阻断）

| # | 规则 | 检查方法 |
|---|------|---------|
| UI-R1 | 构建门禁全绿：`dotnet build dotnet/Clients/TinyPost.Clients.sln --nologo && dotnet test dotnet/Clients/TinyPost.Clients.sln --nologo --no-build` 退出码 0，WinUI 3 与 Avalonia 两个应用项目均编译通过且测试全绿 | 运行命令并记录退出码、警告与测试汇总 |
| UI-R2 | 双端全功能对齐：D4 PageSpec 的每个页面与每个 Action 在 WinUI 3 与 Avalonia 两端都有实现；行为、确认规则、快捷键、文案一致 | 按 PageSpec Action 表逐项核对两端代码/XAML（F06 检查表） |
| UI-R3 | 核心边界：UI 只通过 `TinyPost.Core` 公开服务接口/DTO 访问数据与 HTTP；不直接读写 SQLite、不自行发 HTTP、不复制核心业务逻辑（变量渲染/JSONPath/Cookie/导入解析等） | `grep -rnE "SqliteConnection|new HttpClient|HttpClient\(" dotnet/Clients/src` 无命中（Core 除外）；审查 ViewModel 调用面 |
| UI-R4 | 离线与红线：无 webfont/CDN/远程资源/WebView/在线更新/遥测；insecure 开启态在 UI 可见（TP-BR-08）；二进制响应仅另存（TP-BR-09） | `grep -rniE "https?://(?!localhost)|WebView|cdn|telemetry|sentry|analytics" dotnet/Clients/src`（排除 XAML xmlns 与许可证注释）审查；核对警示条与二进制处理 |
| UI-R5 | 设计系统与可达性：采用墨水与纸令牌（身份绿/暖纸底/圆角 6·10·14/方法色/mono 数字）；明暗主题跟随系统；焦点可见；`Escape` 关对话框；主要快捷键双端一致 | 抽查样式资源与关键控件模板；核对 App.xaml/Styles 与焦点/快捷键实现 |
| UI-R6 | 无占位符：无 TODO/lorem/空壳页面/未绑定按钮；空态/加载/错误/取消态可见反馈 | `grep -rnE "TODO|lorem|NotImplementedException|throw new NotSupportedException\(\"待" dotnet/Clients/src` 无命中；检查页面状态分支 |
| UI-R7 | 危险操作二次确认：删除集合、删除请求项、清空历史、恢复备份、覆盖保存等均有确认；确认按钮使用 danger 语义 | 核对 PageSpec 确认规则与代码中的确认对话框调用 |
| UI-R8 | 平台隔离：WinUI 项目不引用 Avalonia 类型，Avalonia 项目不引用 WinUI/Windows.* 类型；平台无关逻辑在 `TinyPost.App.Shared` | `grep -rnE "Avalonia" dotnet/Clients/src/TinyPost.WinUI || true`；`grep -rnE "Microsoft\.UI\.Xaml|Windows\.UI" dotnet/Clients/src/TinyPost.Avalonia || true`；依赖方向核对 |
| UI-R9 | 数据路径兼容：默认数据库位置经 Core 定位（Windows `%APPDATA%/tinypost`，Linux `~/.config/tinypost`），不要求用户重新导入数据 | 核对启动初始化调用与 Core 数据路径行为 |

## 🟡 WARNING（建议项）

| # | 规则 | 检查方法 |
|---|------|---------|
| UI-W1 | 视觉一致：同状态同控件在两端外观一致；无未使用资源/死样式 | 抽查 XAML/Styles 与页面截图（如可运行） |
| UI-W2 | 用户可见文案直白中文，说清结果/原因/下一步；禁 emoji/感叹号堆叠、空洞夸赞、系统腔（ER-04） | 抽查 toasts/对话框/空态/错误提示 |
| UI-W3 | 响应式/性能：大列表（历史/请求项）虚拟化或分页；发送/运行不阻塞 UI 线程 | 核对列表控件与异步调用（`await` 不阻塞 UI 线程） |

## 自检命令（G2 可复现证据）

```bash
dotnet build dotnet/Clients/TinyPost.Clients.sln --nologo
dotnet test dotnet/Clients/TinyPost.Clients.sln --nologo --no-build
grep -rnE "SqliteConnection|new HttpClient|HttpClient\(" dotnet/Clients/src || true
grep -rniE "WebView|cdn\.|telemetry|sentry|analytics" dotnet/Clients/src || true
grep -rnE "TODO|lorem|NotImplementedException" dotnet/Clients/src || true
grep -rnE "Avalonia" dotnet/Clients/src/TinyPost.WinUI || true
grep -rnE "Microsoft\.UI\.Xaml|Windows\.UI" dotnet/Clients/src/TinyPost.Avalonia || true
```
