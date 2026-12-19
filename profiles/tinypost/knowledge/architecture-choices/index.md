# 架构分层选择

> 来源：dotnet/Core 与 dotnet/Clients 方案布局（2026-12-19 tinypost-client 双端拆分）；v0.2.0 Electron 四层结构（src/main · preload · renderer · shared）随基线退役，仅作历史参考。

## 当前四层结构（.NET 双端，2026-12-19 起）

```
dotnet/Core/src/TinyPost.Core/          net8.0 平台无关类库：Models / Abstractions / Services / Storage / Http / ImportExport / Utilities
dotnet/Clients/src/TinyPost.App.Shared/ net8.0 平台无关 MVVM 表现层：ViewModel / 状态 / 命令 / 服务编排 / 错误提示映射
dotnet/Clients/src/TinyPost.WinUI/      WinUI 3 应用（Windows x64）：壳 + 视图 + 平台文件对话框
dotnet/Clients/src/TinyPost.Avalonia/   Avalonia UI 11 应用（麒麟 arm64 / 通用 Linux x64）：壳 + 视图 + 平台文件对话框
```

## 依赖方向

- WinUI / Avalonia → App.Shared → Core；两端壳体互不引用（平台隔离 UI-R8）
- Core 不引用 WinUI/Avalonia/WPF/Electron 等 UI 框架；平台能力（文件对话框/主题/剪贴板）由壳层实现接口注入
- 双端只经 Core 公开服务接口（`I*Service`）与 DTO 访问数据与 HTTP；不直接读写 SQLite、不自行发 HTTP、不复制核心纯逻辑（UI-R3）
- 业务逻辑与纯函数集中在 Core（便于 xUnit 单测与三平台一致）；App.Shared 只做 UI 编排

## 核心契约边界

- 形态：C# 进程内 API（`namespace` + `I*Service` + 方法签名 + DTO/record + 枚举 + `TinyPostException`），非 HTTP REST、无 IPC 通道
- 异步约定：`Task`/`ValueTask` + `CancellationToken`；不使用 `.Result`/`.Wait()`；取消抛 `OperationCanceledException`
- 线程模型：SQLite 写事务串行、事务体内不 await/不发 HTTP；HTTP 按 requestId 取消、总 deadline 覆盖重定向链（详见 AA 附录「技术实现约定」与 D3 契约）

## SQLite 表（5 张，v0.2.0 兼容）

request_history / environments / collections / saved_requests / settings

- 默认库路径：Windows `%APPDATA%\tinypost\tinypost.db`；Linux `~/.config/tinypost/tinypost.db`（`XDG_CONFIG_HOME` 优先）
- 旧库直读；库已存在时增量补列迁移（等价旧 `ensureColumn`）
