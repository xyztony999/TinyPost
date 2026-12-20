# 02 — 工程架构与目录约定

> 📎 全文级参考示例声明（参考实现）：本文中的项目路径、文件名与标识符仅为参考示例，执行以项目实际为准。

## 1. 解决方案布局

```
{CORE_ROOT}/                          # dotnet/Core
├── TinyPost.Core.sln
├── tasks.md                          # 编排器任务追踪
├── src/
│   └── TinyPost.Core/
│       ├── TinyPost.Core.csproj      # net8.0 类库
│       ├── Models/                   # DTO / record / 枚举
│       ├── Abstractions/             # 服务接口、仓储接口、错误类型
│       ├── Storage/                  # SQLite 连接、迁移、事务、仓储实现
│       ├── Http/                     # HttpClient 传输、重定向、TLS、取消
│       ├── ImportExport/             # Postman / cURL / 便携备份
│       └── Utilities/                # 变量渲染、JSONPath、Cookie、contentType 等纯函数
└── tests/
    └── TinyPost.Core.Tests/
        ├── TinyPost.Core.Tests.csproj   # xUnit, net8.0
        └── ...                          # 与 src 目录同构的测试文件
```

- 命名空间前缀 `TinyPost.Core`；一个概念一个文件，文件名与类型名一致。
- 允许在不破坏上述分层的前提下增补子目录；不得把 UI 代码放进本解决方案。

## 2. 依赖方向与边界

```
WinUI 3 / Avalonia 客户端（dotnet/Clients）
        │ 只引用公开服务接口与 DTO
        ▼
TinyPost.Core（net8.0，平台无关）
        ├── Microsoft.Data.Sqlite → SQLite 文件（tinypost.db）
        ├── System.Net.Http / SocketsHttpHandler → 目标系统 HTTP(S)
        └── System.Text.Json → JSON 列与便携备份
```

- `TinyPost.Core` 不得引用 WinUI 3、Avalonia、WPF、Electron 或任何 UI 框架；不得出现 `System.Windows` 命名空间。
- UI 需提供的平台能力（文件选择/保存对话框、窗口句柄、通知）以回调/接口（如 `IFileDialogService` 或委托参数）由调用方注入；Core 只接受路径或流。
- 行为与数据兼容以 D3 契约（含 §4 数据兼容强制项）与 `TinyPost.Core.Tests` 既有用例为准；Core 不复制 UI 层逻辑。

## 3. 并发与线程

- 服务接口默认异步（`Task`/`ValueTask` + `CancellationToken`）；不提供 `.Result`/`.Wait()` 阻塞调用。
- SQLite：单连接或按操作短连接由实现决定，但必须保证写事务串行、事务内不 await、不在事务中调用 HTTP；连接字符串使用 `Data Source=<path>;Mode=ReadWriteCreate` 等显式参数，打开旧库前不破坏数据。
- HTTP：每次发送独立 `HttpRequestMessage`；按 `requestId` 支持取消（`CancellationTokenSource` 字典）；超时覆盖整个重定向链（总 deadline）。
- Core 不依赖 UI 调度器；事件/进度通过返回值或调用方提供的回调表达。

## 4. 默认数据路径（旧库直读）

| 平台 | 默认库路径 |
|------|-----------|
| Windows | `%APPDATA%\tinypost\tinypost.db`（`Environment.SpecialFolder.ApplicationData`） |
| Linux（麒麟/通用） | `~/.config/tinypost/tinypost.db`（`XDG_CONFIG_HOME` 优先，否则 `~/.config`） |

- 允许构造 `AppPaths`/`DatabaseLocator` 传入自定义目录（测试用临时目录）。
- 目录不存在时创建；库不存在时初始化 5 表；库已存在时执行兼容迁移（等价于旧 `ensureColumn` 的增量补列）。

## 5. 目标运行时与三平台

- 目标框架：`net8.0`（LTS）；语言版本 C# 12；`Nullable=enable`；`ImplicitUsings=enable`；`TreatWarningsAsErrors` 可先关闭，但不得放任明显警告。
- 依赖包需支持 `win-x64`、`linux-arm64`、`linux-x64`：SQLite 使用 `Microsoft.Data.Sqlite`（含 SQLitePCLRaw bundle）；禁止引入仅 Windows 或仅 x64 的原生库。
- 核心库保持平台无关：不写平台条件编译（必要时用 `OperatingSystem.IsWindows()` 选择默认路径）。
