# TinyPost 客户端双端页面调用契约（D3 配套契约）

| 属性 | 值 |
|------|-----|
| 版本 | v1.0 |
| 状态 | 稳定 |
| 最后更新 | 2026-12-19 |
| 覆盖模块 | tinypost-client |
| 读者 | `TinyPost.App.Shared`（MVVM 表现层）与 WinUI 3 / Avalonia UI 11 双端实现者、D4 PageSpec 输入 |
| 主契约 | [tinypost-client-api.md](tinypost-client-api.md) v1.0（Core 服务接口/DTO/错误码/枚举唯一源） |
| 规约 | `desktop-specs/SKILL.md`、`01-component-mapping.md`、`02-code-templates.md`、`03-ui-conventions.md`；`core-specs/02-architecture.md` |

## 1. 目的、边界与分层

### 1.1 目的

- 明确双端页面（WinUI 3 / Avalonia UI 11）在**数据加载、用户操作与状态刷新**上需要调用的 `TinyPost.Core` 公开接口/工具与平台端口，保证双端行为、文案、确认规则、快捷键、错误处理一致（TP-BR-03、UI-R2）。
- 提供 FL 36 个菜单项 → Action → Core 服务方法映射矩阵，作为 D4 PageSpec 的 Action 表输入与 M4（Action ↔ Core 服务方法双向可追溯）核对依据。

### 1.2 边界

| 做什么 | 不做什么 |
|--------|---------|
| Core 服务接口在页面/区块上的调用映射；平台端口（文件对话框/剪贴板）契约；启动/刷新/错误/取消/内存口令约定；Action 映射矩阵与反向覆盖 | 不定义页面布局、控件选择、视觉组件（D4 PageSpec 与 desktop-specs `01-component-mapping.md`/`03-ui-conventions.md`）；不重新定义 Core 方法签名/错误码/枚举（唯一源见主契约） |

### 1.3 分层与依赖方向

```
TinyPost.WinUI（Windows x64）      TinyPost.Avalonia（Linux arm64/x64）
        │  视图 + 平台壳（窗口/主题/IFileDialogService/IClipboardService）
        └──────────────┬──────────────────────┘
                       ▼
              TinyPost.App.Shared（net8.0 MVVM：ViewModel/状态/命令/服务编排）
                       │ 只引用 TinyPost.Core 公开服务接口、DTO 与 Utilities
                       ▼
              TinyPost.Core（Models / Abstractions / Services / Storage / Http / ImportExport / Utilities）
```

- `TinyPost.WinUI` 不引用 Avalonia 类型；`TinyPost.Avalonia` 不引用 WinUI / `Windows.UI` / `Microsoft.UI.Xaml` 类型；两端壳体互不引用（UI-R8）。
- 业务逻辑、SQL、HTTP、解析、渲染全部在 `TinyPost.Core`；`TinyPost.App.Shared` 只编排状态与命令，不复制核心逻辑（UI-R3）。
- 平台能力由壳层实现端口接口并注入 `TinyPost.App.Shared`；Core 不打开系统对话框、不访问剪贴板。

## 2. 平台端口契约

### 2.1 `IFileDialogService`（`TinyPost.Core.Abstractions`，双端壳实现）

```csharp
public interface IFileDialogService
{
    Task<string?> OpenFileAsync(OpenFileDialogOptions? options = null, CancellationToken cancellationToken = default);
    Task<string?> SaveFileAsync(SaveFileDialogOptions? options = null, CancellationToken cancellationToken = default);
}
public sealed record FileDialogFilter(string Name, IReadOnlyList<string> Extensions);
public sealed record OpenFileDialogOptions(string? Title = null, IReadOnlyList<FileDialogFilter>? Filters = null);
public sealed record SaveFileDialogOptions(string? Title = null, string? SuggestedFileName = null, IReadOnlyList<FileDialogFilter>? Filters = null);
```

- **实现分工**：WinUI 3 使用 `Windows.Storage.Pickers.FileOpenPicker`/`FileSavePicker`（`InitializeWithWindow` 绑定主窗口 HWND）；Avalonia UI 使用 `TopLevel.StorageProvider.OpenFilePickerAsync`/`SaveFilePickerAsync`。
- **返回语义**：用户取消或未选择返回 `null`（不是错误、不抛 `TinyPostException`）；Core 只接收返回的路径或 `null`。
- **异常**：平台壳对话框异常由壳层转为 UI 提示，不向 Core 传播。

**各场景文件对话框参数**

| 场景 | 方法 | Filters | 默认文件名 | 后续调用（Core） |
|------|------|---------|-----------|----------------|
| 导入文件（Postman Collection / Environment / TinyPost 便携 JSON / 备份 JSON） | `OpenFileAsync` | `[{Name:"JSON 文件", Extensions:["json"]}, {Name:"所有文件", Extensions:["*"]}]` | — | `IImportExportService.ParseImportFileAsync(path)` → `ApplyImportAsync` |
| 恢复数据库 | `OpenFileAsync` | `[{Name:"TinyPost Backup", Extensions:["db"]}]` | — | `IImportExportService.RestoreDatabaseAsync(path)` |
| multipart 文件字段选择 | `OpenFileAsync` | `null`（所有文件） | — | 将路径写入 `FormField.Value`（`FormFieldType.File`），`FileName` 缺省取路径文件名 |
| 环境 TLS：证书 cert / CA | `OpenFileAsync` | `[{Name:"证书", Extensions:["pem","crt","cer"]}]` | — | 写入 `TlsConfig.CertPath` / `CaPath` |
| 环境 TLS：私钥 key | `OpenFileAsync` | `[{Name:"私钥", Extensions:["pem","key"]}]` | — | 写入 `TlsConfig.KeyPath` |
| 响应另存为（文本） | `SaveFileAsync` | `[{Name:"文本", Extensions:["txt","json","xml","html","csv"]}, {Name:"所有文件", Extensions:["*"]}]` | `tinypost-<status>-<timestamp>.<json\|xml\|txt>` | `IImportExportService.SaveTextFileAsync(path, response.Body)` |
| 响应另存为（二进制） | `SaveFileAsync` | `[{Name:"所有文件", Extensions:["*"]}]` | `tinypost-<status>-<timestamp>.<ext>`（按 `ContentTypeHelper.ExtensionForContentType`） | `IHttpService.SaveBinaryResponseAsync(requestId, path)` |
| 导出集合 | `SaveFileAsync` | JSON + 所有文件 | `<集合名>.json` | `ExportCollectionJsonAsync(id)` → `SaveTextFileAsync(path, json)` |
| 导出环境 | `SaveFileAsync` | JSON + 所有文件 | `<环境名>.json` | `ExportEnvironmentJsonAsync(input)` → `SaveTextFileAsync(path, json)` |
| 备份数据库 | `SaveFileAsync` | `[{Name:"TinyPost Backup", Extensions:["db"]}]` | `tinypost-backup-YYYY-MM-DD-HH-MM-SS.db` | `IImportExportService.BackupDatabaseAsync(path)` |

> 用户取消对话框：返回 `null`，界面按场景提示「已取消保存 / 已取消导出 / 已取消备份 / 已取消恢复 / 已取消导入」，不作为错误。

### 2.2 `IClipboardService`（`TinyPost.App.Shared.Platform`，双端壳实现）

```csharp
namespace TinyPost.App.Shared.Platform;

public interface IClipboardService
{
    Task SetTextAsync(string text, CancellationToken cancellationToken = default);
}
```

- 用于「复制 cURL」（A-27）与复制错误/文本等；失败由 ViewModel 捕获并提示「复制失败」，成功提示「已复制 cURL」/「已复制」。
- 实现：WinUI 3 使用 `Windows.ApplicationModel.DataTransfer.Clipboard`；Avalonia 使用 `Application.Current.Clipboard.SetTextAsync`。不涉及敏感数据落盘（TP-BR-02）。

### 2.3 主题、窗口与可达性

- 明暗主题由平台壳**跟随系统**（无独立主题设置项/服务；WinUI 3 使用系统主题资源，Avalonia 使用 `RequestedThemeVariant.Default` 跟随系统）；两套主题复刻「墨水与纸」令牌（`desktop-specs/03-ui-conventions.md`）。
- 窗口、标题栏、最小尺寸 960×640、默认 1280×840、快捷键（`Ctrl+Enter` 发送、`Ctrl+S` 保存上下文、`Escape` 关闭对话框）、焦点可见、减少动效降级由 D4 PageSpec 与两端壳实现；双端行为、文案、确认规则一致。
- `insecure` 开启时顶栏常驻警示条「已允许不安全证书，TLS 证书校验已关闭——仅建议用于内网自签环境」（TP-BR-08），由 `AppSettings.Insecure` 驱动（设置面板 A-02）。

## 3. 双端通用调用约定（`TinyPost.App.Shared`）

### 3.1 启动与装配顺序

```
1. core = TinyPostCoreFactory.Create(new TinyPostCoreOptions { DatabasePath = null /* 默认路径 */ })
2. await core.InitializeAsync(ct)                       // 建目录/打开或创建 tinypost.db/5 表/兼容迁移（幂等）
3. settings = await core.Settings.GetAsync()            // AppSettings（默认 60000/false/true）
4. environments = await core.Environments.EnsureDefaultEnvironmentAsync() // 空库创建默认「本地」并激活；返回 List
5. collections = await core.Collections.ListAsync()
6. savedRequests = await core.Collections.ListRequestsAsync(null)
7. history = await core.History.ListAsync(50)
```

- 初始化失败（`TinyPostException`，如 `TP_CORE_INIT_FAILED`）→ 显示 `Message` 并退出/重试；不得继续调用服务方法。
- 平台壳在创建 `App.Shared` 根 ViewModel 时注入 `IFileDialogService` 与 `IClipboardService` 实现。

### 3.2 错误、取消与反馈处理

| 情况 | 处理 | 说明 |
|------|------|------|
| 抛 `TinyPostException ex` | 捕获后展示 `ex.Message`（InfoBar/Toast/内联错误），不显示堆栈；按 `ex.Code` 做分支（如 `TP_ENV_LAST_GUARD`、`TP_BACKUP_INVALID`、`TP_RUN_COLLECTION_EMPTY`） | 错误码全局表唯一源：主契约 §3.4.2；用户可见文案须为中文可读、说清原因与出路（ER-04）；不得拼入 token/密码/Cookie/证书口令 |
| 抛 `OperationCanceledException` | 视为取消：清理忙碌态；单请求发送显示「已取消」；不显示错误条；保留已完成步骤/环境 | 取消不写历史、不改环境 |
| `ICollectionRunService.RunAsync` 返回 `Status=Cancelled/Stopped/Failed` | 不抛异常：按 `CollectionRunResult` 渲染运行结果面板并显示 `Summary` 文案 | 中止/失败均为业务结果，已保留步骤/变量 |
| 文件对话框返回 `null` / `SaveBinaryResponseAsync` 返回 `false` | 非错误：显示「已取消…」/「无法保存原始响应」提示 | 不写空文件、不弹错误框 |
| 核心方法返回空集合/null | 显示空态文案（如「还没有集合。可新建，或导入 Postman / TinyPost JSON。」）并给出下一步操作 | 不显示原始异常/堆栈 |
| 未知异常 | 统一兜底中文提示；记录技术日志不得含敏感数据 | 不静默失败（UI-R6/ER-04） |

- **禁止静默失败**：任何 `catch` 必须给出用户可见反馈或明确的取消/空态状态。
- 数据转换失败回退（JSON 损坏、旧数据缺失）由 Core 读取时处理（DTO 默认值），ViewModel 不自行解析 JSON 列。

### 3.3 requestId、取消与并发互斥

| 约定 | 值 / 行为 |
|------|----------|
| 单请求发送 requestId | `"composer"`（`SendRequestInput.RequestId = "composer"`） |
| 集合运行 requestId | `"collection-run"`（Core 内部固定传入） |
| 发送取消 | ViewModel 取消本次 `CancellationTokenSource` 并调用 `core.Http.Cancel("composer")`；`SendAsync` 抛 `OperationCanceledException` → 清理发送态显示「已取消」 |
| 运行取消 | ViewModel 取消运行 `CancellationTokenSource`；`RunAsync` 返回 `Status=Cancelled` 结果（保留已完成步骤/历史/变量），刷新历史/环境并显示 `Summary` |
| 互斥 | `App.Shared` 维护全局 `IsExecuting`：`SendAsync` 与 `RunAsync` 同一时刻仅允许一个活动执行；运行中发送按钮禁用，发送中运行入口禁用（`RunAsync` 仅在活动环境缺失/集合空/无参与项/并发运行时有前置错误） |
| 同 id 重发 | 若 UI 允许在旧请求未结束前再次发送，`IHttpService` 自动取消旧请求（旧调用抛 `OperationCanceledException`）；建议双端仍以禁用按钮避免竞态 |
| 操作中禁用 | 保存/删除/导入/恢复等写操作进行时禁用重复点击；`RestoreDatabaseAsync` 期间禁止发送/运行/写操作 |

### 3.4 内存态与敏感数据约定

- **编辑器草稿态**（方法/URL/查询参数/请求头/请求体/认证/meta/响应/view 状态）属于 `TinyPost.App.Shared` 内存状态（P3）；仅当用户保存/发送/回填时转换为 DTO 写入 Core 或传入 `SendAsync`。
- **TLS 会话口令**：`App.Shared` 维护 `Dictionary<long, string> _tlsPassphrases`（按环境 id），仅内存、不落库、不写日志；在 `SendRequestInput.TlsPassphrase` / `RunCollectionInput.TlsPassphrase` 传入（取当前激活环境 id 对应值，空则 null）；应用退出或 `RestoreDatabaseAsync` 成功后清空（`_tlsPassphrases.Clear()`）。
- **激活环境**：从 `IEnvironmentService.GetActiveAsync()` / `ListAsync()` 结果读取；环境切换（A-37）后刷新激活环境及依赖视图（变量预览、Cookie 罐、TLS 配置、发送/运行使用的环境）。
- **Cookie 罐编辑**：环境编辑器中读取 `EnvironmentInfo.Cookies`（或 `GetCookieJarAsync(id)`）到草稿，保存时经 `SaveAsync`（含 Cookies）或 `SaveCookieJarAsync(id, jar)` 持久化；`CookieJarCodec` 负责解析/序列化/匹配规则（UI 不重复实现）。
- **只读快照**：`SendRequestResult.Response`、`HistoryEntry`、`CollectionRunResult` 为渲染用快照；不得修改 DTO 回写持久化。
- **响应二进制缓冲**：`IHttpService` 按 requestId 保有最新二进制响应原始字节；UI 另存时通过 `SaveBinaryResponseAsync(requestId, path)` 写出（请求端 requestId 固定 `"composer"`；集合运行步骤的二进制响应仅展示类型/大小并从 `RunStepResult` 提示无法直接另存？——集合运行步骤不提供单独另存入口；如需保存，用户可单击对应请求发送后另存）。

### 3.5 操作后数据刷新矩阵

| 操作（Action） | 需刷新/更新的数据 |
|---------------|-----------------|
| 启动（A-01） | settings、environments（EnsureDefault）、collections、savedRequests、history（50） |
| 设置保存（A-02） | settings 内存值（无需重新拉列表） |
| 集合 新建/重命名/删除（A-04/05/06） | collections（及删除后的 savedRequests；清除指向被删集合的编辑器绑定） |
| 导出集合（A-07） | 无数据刷新（仅 Toast） |
| 请求项 保存/另存/重命名/复制/删除（A-10/11/12/13/14） | savedRequests（`ListRequestsAsync(null)`）；被删/改项时更新/清除编辑器绑定 |
| 拖拽排序（A-15） | savedRequests（失败时重载回滚） |
| 参与运行开关（A-16） | savedRequests（失败时重载回滚）；当前编辑态 `RunEnabled` 同步 |
| 保存环境 / 删除环境 / 环境切换（A-35/36/37） | environments（ListAsync/EnsureDefault）；激活环境与依赖视图 |
| Cookie 罐保存（A-39） | environments / 当前环境 DTO |
| 保存设置与发送/运行 | `SendAsync`/`RunAsync` 内部读取最新 settings 与激活环境（无需额外参数） |
| 发送成功（A-21） | history（ListAsync）；environments（ListAsync，Cookie/提取变量变化）；响应区绑定 `SendRequestResult.Response`；提取提示用 `ExtractionHits` |
| 发送失败/取消（A-21/22） | 不刷新 history/environments；错误提示或取消态 |
| 手动提取（A-25） | environments（ListAsync，提取写入后）；显示每条 `ExtractionHit` |
| 运行集合结束（A-29/30/31） | history（ListAsync）；environments（ListAsync）；运行结果面板使用 `CollectionRunResult`（含每步 `ExtractionHits`） |
| 清空历史（A-44） | history = 空列表 |
| 导入文件并应用（A-45） | collections、savedRequests、environments、history 按需刷新；`AppliedSettings != null` 时刷新 settings；侧栏展开新集合 |
| 备份（A-46） | 无刷新 |
| 恢复（A-47） | 全量重载：settings、environments（EnsureDefault）、collections、savedRequests、history（50）；清空 `_tlsPassphrases`、响应区、运行结果面板、编辑器绑定/草稿（按 PageSpec 提示） |
| 导入 cURL（A-28） | 编辑器状态回填；若 `ParsedCurl.Insecure` 则保存 settings `insecure=true` 并刷新设置的警示条 |

### 3.6 DTO 绑定与纯函数工具使用约定

| 页面区域 | DTO / 工具 | 约定 |
|---------|-----------|------|
| 顶栏环境与设置 | `EnvironmentInfo`、`EnvironmentStatus`、`AppSettings` | 环境下拉显示 `Name` + 激活徽标（`Status`）；`insecure` → 警示条；超时显示为秒 = `TimeoutMs/1000`（输入 1–300 整数，保存前 `*1000`） |
| 集合/请求项侧栏 | `CollectionInfo`、`SavedRequest`、`RunEnabledFlag`、`RequestOrder`、`TextSearch` | 请求项按 `SortOrder, Id` 展示；搜索过滤用 `TextSearch.FindSpans` 判断命中并高亮；搜索态禁用拖拽；拖拽结果 `orderedIds` 调 `ReorderRequestsAsync`（`RequestOrder.MoveId` 可算新序） |
| 请求编辑器 | `RequestDefinition`、`HeaderItem`、`QueryItem`、`AuthConfig`、`FormField`、`UrlEncodedField`、`ExtractRule`、`RequestMeta`、`QueryBuilder`、`AuthApplier`、`VariableRenderer` | URL/查询参数用 `QueryBuilder` 同步（编码规则、`{{}}` 不编码、禁用项不入 URL）；bodyMode 决定 `RequestMeta` 字段；保存/发送前构造 DTO（服务端做压缩与 JSON 序列化）；空行自动补尾行由 ViewModel 处理 |
| 响应区 | `HttpResponsePayload`、`ResponseBodyKind`、`ContentTypeHelper`、`ResponseBodyFormatter`、`XmlFormatter`、`ByteSizeFormatter`、`TextSearch`、`ExtractionHit` | 二进制（`Response.Binary`）显示类型+大小+「保存原始响应」；文本按 `ResponseBodyFormatter.PresentBody(body, pretty)` 渲染（失败回退原文 + 提示）；响应搜索用 `TextSearch.FindSpans`；手动提取用 `ExtractToActiveEnvironmentAsync` |
| 历史侧栏 | `HistoryEntry`、`HistoryStatus`、`TextSearch` | 列表展示 method/url/status/duration_ms/created_at；状态用 `HistoryEntry.StatusKind`；回填编辑器（A-43）用 `HistoryEntry` 字段 + 响应快照（status/headers/body/durationMs/sizeBytes 估算） |
| 运行结果面板 | `CollectionRunResult`、`RunStepResult`、`RunProgressEvent`、`CollectionRunStatus`、`RunStepStatus`、`ExtractionHit` | `IProgress<RunProgressEvent>` 更新进行中状态与步骤行（按 `Step.SavedId` 替换/追加）；结束用 `CollectionRunResult.Summary`；每步 `ExtractionHits` 展示提取成功/失败原因；`Stopped`/`Binary` 徽标；不自动保存运行报告（P3） |
| 环境编辑器 | `EnvironmentInfo`、`VariableItem`、`TlsConfig`、`CookieJar`、`StoredCookie`、`CookieJarCodec`、`VariableRenderer` | 变量末行输入自动补空行；空 key 不保存；Cookie 罐条目支持增删改与 enabled 开关（保存时 `SaveAsync` 或 `SaveCookieJarAsync`）；TLS 路径只存路径，口令在内存 |
| 导入导出与备份 | `ParsedImport` 各子类、`ImportApplyResult`、`ImportFormat`、`BackupAction` | `ParsedImport` 用模式匹配判断类型：`ParsedPortableBackup` 必须先弹二次确认（文案见 PRD 5.6.3）再 `ApplyImportAsync`；其余直接应用；成功 Toast 使用结果计数/名称（ViewModel 组装中文文案，禁止堆砌感叹号） |
| 设置面板 | `AppSettings`、`ISettingsService` | 顶栏内联即时保存；超时输入钳制 1–300 秒；保存失败展示错误并保留输入 |

> 枚举（`HttpMethod`/`AuthType`/`BodyMode`/`FormFieldType`/`EnvironmentStatus`/`ResponseBodyKind`/`RunEnabledFlag`/`HistoryStatus`/`BackupAction`/`ImportFormat`/`RequestExecutionStatus`/`CollectionRunStatus`/`RunStepStatus`）全部引用枚举池（主契约 §3.4.1）；UI 显示标签使用枚举池 label，不在前端另行定义枚举值。

## 4. FL 菜单 / 页面 Action → Core 服务方法映射矩阵

### 4.1 FL 36 个菜单项覆盖对照（D1 function-list v3.0 → Action）

| # | FL 菜单名称 | 所属功能子模块 | Action 编号 |
|---|------------|---------------|------------|
| 1 | 请求编辑器 | 请求编辑 | A-17 |
| 2 | 请求体编辑 | 请求编辑 | A-18 |
| 3 | 认证配置 | 请求编辑 | A-19 |
| 4 | 请求级 TLS/选项 | 请求编辑 | A-20（映射环境级 TLS + 设置；PRD §13.4 待复核） |
| 5 | 保存为请求项 | 请求编辑 | A-10（保存）/ A-11（另存） |
| 6 | 发送 | 请求执行 | A-21 |
| 7 | 取消 | 请求执行 | A-22 |
| 8 | 响应查看 | 响应检视 | A-23 |
| 9 | 重定向链查看 | 响应检视 | A-23 |
| 10 | Set-Cookie 事件查看 | 响应检视 | A-23 |
| 11 | 响应另存为 | 响应落盘 | A-26 |
| 12 | 参与运行开关 | 运行编排 | A-16 |
| 13 | 运行入口 | 运行编排 | A-29 |
| 14 | 运行集合 | 链路执行 | A-29 |
| 15 | 运行结果面板 | 链路执行 | A-30 |
| 16 | 中止运行 | 链路执行 | A-31 |
| 17 | 提取规则配置 | 提取回写 | A-32 |
| 18 | 提取结果查看 | 提取回写 | A-33 |
| 19 | 集合列表 | 集合维护 | A-03 |
| 20 | 新建/改名/删除集合 | 集合维护 | A-04 / A-05 / A-06 |
| 21 | 请求项列表 | 请求项维护 | A-08 |
| 22 | 保存/改名/删除请求项 | 请求项维护 | A-10 / A-12 / A-14 |
| 23 | 拖拽排序 | 请求项排序 | A-15 |
| 24 | 环境管理器 | 环境维护 | A-34 / A-35 / A-36 |
| 25 | 环境切换 | 环境激活 | A-37 |
| 26 | 变量编辑 | 变量定义 | A-38 |
| 27 | Cookie 罐查看 | Cookie 收集与携带 | A-39 |
| 28 | TLS 配置 | TLS 客户端证书配置 | A-40 |
| 29 | 历史列表 | 历史捕获 | A-42 |
| 30 | 回填到编辑器 | 历史回填 | A-43 |
| 31 | 清空历史 | 历史清理 | A-44 |
| 32 | 导入 Postman Collection | Postman 导入 | A-45 |
| 33 | 导入 cURL | cURL 导入 | A-28 |
| 34 | 备份数据库 | 便携备份与恢复 | A-46 |
| 35 | 恢复数据库 | 便携备份与恢复 | A-47 |
| 36 | 设置面板 | 应用设置 | A-02 |

### 4.2 Action 明细表（D4 PageSpec Action 表输入）

> “错误码”列仅引用主契约 §3.4.2 错误码（消息以主表为准，不在本表重复定义）；D4 可据此拆分页面 Action 但须保持与本表 Core 调用对应。

| Action | 页面/区块 | Action 名称（对照 FL） | 触发 / 前置校验 | Core 调用（方法/工具） | 入参 / 返回要点 | 成功反馈与刷新 | 失败处理（错误码引用） |
|--------|----------|----------------------|----------------|----------------------|----------------|--------------|----------------------|
| A-01 | 应用启动 | 启动初始化 | 应用启动（自动） | `TinyPostCoreFactory.Create` → `ITinyPostCore.InitializeAsync` → `Settings.GetAsync` → `Environments.EnsureDefaultEnvironmentAsync` → `Collections.ListAsync` → `Collections.ListRequestsAsync(null)` → `History.ListAsync(50)` | 无入参；得到 `AppSettings`/`EnvironmentInfo[]`/`CollectionInfo[]`/`SavedRequest[]`/`HistoryEntry[]` | 渲染顶栏/侧栏/空态；`IsExecuting=false` | 初始化失败显示 `Message`（`TP_CORE_INIT_FAILED`/`TP_DB_READ_FAILED` 等）并提示重试/退出 |
| A-02 | 顶栏设置区 | 设置面板-加载与保存（超时/跟随重定向/允许不安全证书） | 启动加载 / 任一控件变更即刻保存；超时输入钳制 1–300 秒 | `ISettingsService.GetAsync` / `ISettingsService.SaveAsync` | 入参 `AppSettings` 完整对象；返回最新 `AppSettings`；UI 以秒显示 `TimeoutMs/1000` | 控件即时生效并落库；`insecure=true` 显示常驻警示条 | `TP_SETTINGS_TIMEOUT_INVALID`、`TP_DB_WRITE_FAILED` → 提示并保留/回退输入 |
| A-03 | 集合侧栏 | 集合列表 / 搜索（集合列表） | 启动或集合数据变化 / 输入搜索词 | `Collections.ListAsync`；搜索用 `TextSearch.FindSpans`（ViewModel 过滤） | 返回 `CollectionInfo[]`（按 id DESC）；搜索关键字大小写不敏感匹配集合名/请求项名/URL | 列表渲染；无匹配显示空态 | `TP_DB_READ_FAILED` → 提示并可重试 |
| A-04 | 集合侧栏 | 新建集合（新建/改名/删除集合） | 点击新建 → 输入名称确认；前置：`name.Trim()` 非空 | `ICollectionService.CreateAsync(name)` | 入参 `string name`；返回 `CollectionInfo`（含 id/created_at） | Toast「集合已创建」；刷新集合列表并展开 | `TP_COLLECTION_NAME_REQUIRED`、`TP_DB_WRITE_FAILED` |
| A-05 | 集合侧栏 | 重命名集合（新建/改名/删除集合） | 集合操作 → 重命名 → 输入新名；前置：非空且与原名不同 | `ICollectionService.RenameAsync(id, name)` | 入参 `id`, `name`；返回 void | Toast「集合已重命名」；刷新集合列表 | `TP_COLLECTION_NAME_REQUIRED`、`TP_COLLECTION_NOT_FOUND`、`TP_DB_WRITE_FAILED` |
| A-06 | 集合侧栏 | 删除集合（新建/改名/删除集合） | 集合操作 → 删除 → **二次确认**（取消则中止）；前置：已确认 | `ICollectionService.DeleteAsync(id)` | 入参 `id`；级联删除请求项（INV-04） | 刷新集合/请求项列表；解除被删集合的编辑器绑定 | `TP_COLLECTION_NOT_FOUND`、`TP_DB_WRITE_FAILED` |
| A-07 | 集合侧栏（扩展，PRD 5.6.3） | 导出集合 | 集合操作 → 导出集合 → 保存文件对话框（取消中止） | `ExportCollectionJsonAsync(id)` → `IFileDialogService.SaveFileAsync` → `SaveTextFileAsync(path, json)` | 返回便携集合 JSON 文本（version=1, kind=tinypost.collection）；默认名 `<集合名>.json` | Toast「集合已导出」/「已取消导出」 | `TP_COLLECTION_NOT_FOUND`、`TP_DB_READ_FAILED`、`TP_FILE_WRITE_FAILED` |
| A-08 | 集合侧栏→请求编辑器 | 请求项列表（请求项列表） | 启动/数据变化/展开集合 | `ICollectionService.ListRequestsAsync(collectionId?)`（或全量 `null` 由 VM 分组） | 返回 `SavedRequest[]`（sort_order, id 升序）；JSON 列已解析为 DTO | 请求项树/列表渲染；搜索命中高亮；空态引导 | `TP_DB_READ_FAILED` |
| A-09 | 集合侧栏→请求编辑器 | 加载请求项到编辑器（请求项列表） | 点击请求项；前置：该项存在 | 无新服务调用（使用已加载 `SavedRequest` DTO）→ 编辑器状态绑定 | `RequestDefinition` ← DTO 字段；绑定 `{id, collectionId, name}`；响应区清空 | 编辑器显示 `正在编辑：名称 · 集合`；保存按钮变为「覆盖保存」 | 数据缺失时提示并刷新列表 |
| A-10 | 请求编辑器 | 保存/覆盖保存请求项（保存/改名/删除请求项、保存为请求项） | `Ctrl+S` / 保存按钮；前置：已绑定请求项（覆盖）或已选集合（首次保存） | `ICollectionService.SaveRequestAsync(SaveRequestInput)` | 入参含 `Id?`（覆盖时）、`CollectionId`、`Name`、`Method`、`Url`、`Headers`、`Body`、`Auth`、`Query`、`Meta`（来自编辑器 DTO）；返回 `SavedRequest` | Toast「已覆盖保存」/「已保存到集合」；刷新 savedRequests；更新绑定（id/name） | `TP_REQUEST_ITEM_NAME_REQUIRED`、`TP_COLLECTION_NOT_FOUND`、`TP_REQUEST_ITEM_NOT_FOUND`、`TP_DB_WRITE_FAILED`；未选集合则先走 A-11 |
| A-11 | 请求编辑器 | 另存请求项到集合（保存为请求项） | 另存按钮；前置：无集合时先引导创建（A-04）并选择目标集合与请求名称 | `ICollectionService.ListAsync`（选择集合）→ `SaveRequestAsync`（`Id=null`） | 入参 `CollectionId`、`Name`（缺省 `METHOD URL`）、请求定义；返回新 `SavedRequest`（末尾 sort_order） | Toast「已保存到集合」；刷新 savedRequests 并展开新集合；绑定新请求项 | `TP_COLLECTION_NAME_REQUIRED`、`TP_COLLECTION_NOT_FOUND`、`TP_DB_WRITE_FAILED` |
| A-12 | 集合侧栏 | 重命名请求项（保存/改名/删除请求项） | 请求项操作 → 重命名 → 输入新名；前置：非空且与原名不同 | `ICollectionService.RenameRequestAsync(id, name)` | 入参 `id`, `name`；返回 void | Toast「请求已重命名」；刷新 savedRequests；若当前编辑该项则更新绑定名 | `TP_REQUEST_ITEM_NAME_REQUIRED`、`TP_REQUEST_ITEM_NOT_FOUND`、`TP_DB_WRITE_FAILED` |
| A-13 | 集合侧栏（扩展，代码已实现） | 复制请求项 | 请求项操作 → 复制；前置：项属于集合 | `ICollectionService.SaveRequestAsync({ Id:null, CollectionId, Name:old+" 副本", 原字段…, InsertAfterId: old.Id })` | 返回新 `SavedRequest`（插入原项之后且 sort_order 重排 0..n-1） | Toast「已复制请求」；刷新 savedRequests | `TP_REQUEST_ITEM_NAME_REQUIRED`、`TP_COLLECTION_NOT_FOUND`、`TP_DB_WRITE_FAILED` |
| A-14 | 集合侧栏 | 删除请求项（保存/改名/删除请求项） | 请求项操作 → 删除 → **二次确认**（取消中止） | `ICollectionService.DeleteRequestAsync(id)` | 入参 `id`；物理删除 | 刷新 savedRequests；若当前编辑该项解除绑定 | `TP_REQUEST_ITEM_NOT_FOUND`、`TP_DB_WRITE_FAILED` |
| A-15 | 集合侧栏 | 拖拽排序（拖拽排序） | 拖拽放下；前置：未处于搜索态（搜索态禁用并提示「清除搜索后再排序」） | `RequestOrder.MoveId`（计算新序）→ `ICollectionService.ReorderRequestsAsync(collectionId, orderedIds)` | 入参 `collectionId`, 全部请求项 id 新序；返回 void；乐观更新，失败重载回滚 | 顺序持久化；列表刷新后一致；后续运行按新序 | `TP_REQUEST_REORDER_MISMATCH`、`TP_DB_WRITE_FAILED` → 重载回滚并提示「排序保存失败」 |
| A-16 | 集合侧栏/请求编辑器 | 参与运行开关（参与运行开关） | 切换开关；前置：请求项有 collectionId | `ICollectionService.SaveRequestAsync`（更新 `Meta.RunEnabled`） | 用 `RequestMeta` 复制改 `RunEnabled` 后保存整条请求；返回 `SavedRequest` | 开关即时状态持久化；失败回滚 | `TP_REQUEST_ITEM_NOT_FOUND`、`TP_COLLECTION_NOT_FOUND`、`TP_DB_WRITE_FAILED` → 恢复开关并提示 |
| A-17 | 请求编辑器 | 请求编辑器（方法/URL/查询参数）（请求编辑器） | 编辑方法下拉（HttpMethod 7 值）、URL、查询参数行 | 无持久化调用；纯函数工具 `QueryBuilder.SplitUrl/ParseQuery/QueryFromUrl/WithTrailingEmpty/BuildUrl/MergeQueryFromUrl` | 方法枚举 `HttpMethod`；查询参数与 URL 双向同步（编码规则、`{{}}` 不编码、禁用项不入 URL、末尾空行） | 编辑器草稿/URL 预览即时更新 | 本地校验（空 URL 由发送 A-21 报 `TP_REQUEST_URL_REQUIRED`）；解析失败按 `QueryBuilder` 语义处理 |
| A-18 | 请求编辑器 | 请求体编辑（raw/urlencoded/form-data + 文件选择）（请求体编辑） | 切换 `BodyMode`；编辑 raw/字段行；文件字段点击选择 → 文件对话框（取消中止） | 无持久化调用（草稿）；`IFileDialogService.OpenFileAsync`（选文件）；`MultipartBuilder`/`UrlEncodedBuilder`（预览/校验可用） | 构造 `FormField`/`UrlEncodedField`/`body` 到 `RequestMeta`；文件字段写入 `Value=路径`、`FileName` 缺省文件名 | 草稿更新；空行自动补尾行（ViewModel） | 文件未选在发送时 `TP_REQUEST_FORM_FILE_REQUIRED`；对话框取消不改草稿 |
| A-19 | 请求编辑器 | 认证配置（认证配置） | 选择 AuthType（none/bearer/basic/apikey）并填凭据 | 无持久化调用；`AuthApplier.Apply`（复制 cURL 预览/工具）；`AuthConfig` 写入请求定义 | `AuthConfig` 字段；null 字段省略；`apiKeyKey` 缺省 `X-API-Key`（发送时） | 草稿即时更新；保存/发送携带 | 发送时认证错误由 `IHttpService` 封装为 `TP_HTTP_REQUEST_FAILED` 等 |
| A-20 | 请求编辑器 | 请求级 TLS/选项（请求级 TLS/选项） | 编辑器打开 TLS/选项入口；**PRD §13.4 待复核：界面入口为环境级 TLS 配置（A-40）与全局设置（A-02）；请求级覆盖 `SendRequestInput.TlsOverride` 为契约保留字段** | `Environments.ListAsync/GetActiveAsync`（读取环境 TLS 展示）、`Settings.GetAsync`（读取全局选项）；发送时 `SendRequestInput.TlsOverride`（可选） | 展示激活环境 `TlsConfig` 与全局超时/重定向/insecure；不改变持久化结构 | 显示当前生效配置；跳转/打开 A-40 或 A-02 | 同 A-40/A-02 |
| A-21 | 请求编辑器 | 发送（发送） | 点击发送 / `Ctrl+Enter`；前置：无忙碌执行（`IsExecuting=false`）、无对话框打开 | `IRequestExecutionService.SendAsync(new SendRequestInput { Definition, RequestId="composer", TlsPassphrase })` | 入参 `RequestDefinition`（自草稿构造；`Query` 一并传入做快照）；返回 `SendRequestResult { Response, History, ExtractionHits, UpdatedEnvironment }`；运行态 Pending→Sending→Completed/Failed/Cancelled | 响应区显示 `Response`；刷新历史/环境；显示 `ExtractionHits`（成功变量/失败原因） | `TinyPostException`（主契约 §5.2/§5.3 的全部错误码，含请求准备/文件/multipart/TLS/HTTP/历史/数据库错误码）→ 响应区/InfoBar 显示 `Message`，清空旧响应提示；取消（`OperationCanceledException`）显示「已取消」 |
| A-22 | 请求编辑器 | 取消发送（取消） | 发送中点击取消 | 取消 `CancellationTokenSource` + `IHttpService.Cancel("composer")` | 无返回；`SendAsync` 抛 `OperationCanceledException` | 恢复发送按钮；显示「已取消」；不刷历史/环境 | 无在途请求时 `Cancel` 返回 false，忽略 |
| A-23 | 响应区 | 响应查看 / 重定向链查看 / Set-Cookie 事件查看（响应查看、重定向链查看、Set-Cookie 事件查看） | 收到响应/回填历史后自动渲染；切换 Body/Headers/Redirects 标签 | 无服务调用；工具 `ContentTypeHelper.GetBodyKind/GetMediaType/IsTextContentType`、`ResponseBodyFormatter.PresentBody`、`ByteSizeFormatter.Format` | 绑定 `HttpResponsePayload`（或历史快照）：status/statusText/durationMs/sizeBytes/url/headers/redirects/setCookies/binary/contentType/body；`ResponseBodyKind` 驱动展示 | 文本响应格式化展示；二进制显示类型+大小+「保存原始响应」（不渲染文本）；重定向链逐跳列表；Set-Cookie 事件列表 | XML 格式化错误 → `BodyPresentation.Error` 提示并回退原文；无重定向/Set-Cookie 时不显示对应标签；历史回填无这些字段时显示已有内容 |
| A-24 | 响应区（扩展，PRD 5.1.3） | 响应搜索 | 响应文本输入关键字 / Enter（下一个，Shift+Enter 上一个） | 无服务调用；`TextSearch.FindSpans` + `TextSearch.IndexToPos`（高亮/定位） | 入参搜索词；返回匹配 spans 与匹配计数 | 高亮全部匹配并定位当前 `n/total`；二进制/空响应不提供搜索 | 无匹配显示 `0/0`，不报错 |
| A-25 | 响应区（扩展，PRD 5.1.3） | 手动提取到变量 | 响应区「提取到变量」→ 输入 JSONPath + 变量名 → 写入当前环境 | `IRequestExecutionService.ExtractToActiveEnvironmentAsync(new ExtractionInput { ResponseBody, Rules=[new ExtractRule(path, variable, true)] })` | 返回 `ExtractionHit[]`；成功命中写入激活环境变量并持久化；无激活环境 → `Ok=false, Error="没有活动环境"` | 命中成功 Toast「已写入 变量名」；刷新环境列表；展示所有 hits（含错误原因） | 规则错误/JSON 非合法均以 `ExtractionHit.Error` 返回（对应主契约 §3.4.2 的 JSONPath 错误码消息）；`TP_DB_READ_FAILED`/`TP_DB_WRITE_FAILED` 提示 |
| A-26 | 响应区 | 响应另存为（响应另存为） | 点击另存 → 文件对话框（取消中止） | 文本：`ContentTypeHelper.GetBodyKind`/`ExtensionForContentType` → `IFileDialogService.SaveFileAsync` → `IImportExportService.SaveTextFileAsync(path, body)`；二进制：`IFileDialogService.SaveFileAsync` → `IHttpService.SaveBinaryResponseAsync("composer", path)` | 默认文件名 `tinypost-<status>-<timestamp>.<ext>`（文本按内容 json/xml/txt；二进制按 ContentType 扩展名） | Toast「已保存到文件」/「已保存原始响应」/「已取消保存」 | `TP_FILE_WRITE_FAILED`；二进制无缓存返回 false → 提示无法保存原始响应；取消对话框非错误 |
| A-27 | 请求编辑器（扩展，PRD 5.6.2） | 复制 cURL | 点击复制 cURL | `Environments.GetActiveAsync`（取激活变量）→ `VariableRenderer.ToMap/Render`、`AuthApplier.Apply`、`CurlBuilder.Build` → `IClipboardService.SetTextAsync` | 以当前编辑器草稿 + 激活变量渲染后生成 cURL（shell 引号转义；GET/HEAD 不输出体；multipart/urlencoded 去 Content-Type 头；`{{}}` 渲染后仍保留则原样） | Toast「已复制 cURL」 | `IClipboardService` 失败/异常 → 「复制失败」；`TP_DB_READ_FAILED` 提示 |
| A-28 | 导入导出/弹窗 | 导入 cURL（导入 cURL） | 打开 cURL 导入弹窗 → 粘贴命令 → 导入（`Ctrl+S` 在弹窗内触发导入） | `CurlParser.Parse(command)`（错误抛主契约 §3.4.2 的 cURL 解析错误码及 `TP_IMPORT_METHOD_UNSUPPORTED`）；若 `Insecure=true` → `Settings.SaveAsync(settings with Insecure=true)`（保存设置） | 返回 `ParsedCurl` 回填编辑器（method/url/headers/body/bodyMode/formFields/urlencodedFields/auth；保留当前 extractors/runEnabled）；不自动保存请求项 | 关闭弹窗；Toast「已导入 cURL」（若 insecure 为「已导入 cURL，并允许不安全证书」）；刷新设置/警示条 | 解析错误显示 `Message` 且不修改编辑器；`TP_DB_WRITE_FAILED`/`TP_SETTINGS_TIMEOUT_INVALID` 提示 |
| A-29 | 集合侧栏/运行面板 | 运行入口 / 运行集合（运行入口、运行集合） | 集合行运行按钮/菜单；前置：有激活环境、集合非空、存在参与运行项、无忙碌执行 | `ICollectionRunService.RunAsync(new RunCollectionInput { CollectionId, TlsPassphrase }, progress, ct)` | 入参 `CollectionId` + 口令；`progress = new Progress<RunProgressEvent>` 更新步骤；返回 `CollectionRunResult`（Status/Cancelled/Steps/Summary/UpdatedEnvironment） | 运行面板实时展示步骤（方法/名称/状态/耗时/大小/二进制）；结束 Toast 使用 `Summary`；刷新历史/环境；运行中禁用发送与再次运行 | 前置错误按 `Message` 提示：`TP_ENV_NO_ACTIVE`、`TP_COLLECTION_NOT_FOUND`、`TP_RUN_COLLECTION_EMPTY`、`TP_RUN_NO_REQUESTS`、`TP_RUN_ALREADY_RUNNING`、`TP_DB_READ_FAILED`；运行中单步失败/停止/取消已体现在结果步骤与 `Summary`，不抛异常 |
| A-30 | 运行面板 | 运行结果面板（运行结果面板） | 运行开始/每步完成/最终；切换/查看面板 | 无额外服务调用；绑定 `RunProgressEvent`/`CollectionRunResult.RunStepResult` | 逐步显示 `StepStatus`（RunStepStatus）、status/durationMs/sizeBytes/binary/contentType/error/stopped/ExtractionHits；`Stopped`/失败颜色语义 | 运行结果实时刷新；运行结束保留报告于内存（P3），可重新运行 | 无（空态：尚未运行） |
| A-31 | 运行面板 | 中止运行（中止运行） | 运行中点击中止 | 取消运行 `CancellationTokenSource`（`RunAsync` 返回 `Status=Cancelled` 结果，不抛异常） | 无额外入参 | 面板保留已完成步骤与已回写变量；`Summary`「已取消「集合名」」；恢复空闲态并刷新历史/环境 | 无错误；当前步 `StepStatus=Cancelled` |
| A-32 | 请求编辑器/集合运行 | 提取规则配置（提取规则配置） | 在请求编辑器维护 JSONPath+变量名+启停（多行，空行自动补） | 草稿层无调用；保存随 A-10/A-16（`RequestMeta.Extractors`）→ `SaveRequestAsync`；可用 `JsonPathEvaluator.ExtractByRules` 做本地试算/校验提示 | 规则 DTO `ExtractRule { Path, Variable, Enabled }`；保存时由 `RequestMetaCodec.Serialize` 压缩空行（服务内部） | 草稿即时更新；保存持久化 `meta.extractors` | 规则语法问题不阻塞保存；运行时命中错误经 `ExtractionHit.Error` 展示 |
| A-33 | 运行面板/提取提示 | 提取结果查看（提取结果查看） | 单次发送后查看提取提示 / 运行后查看每步提取结果 | 无新服务调用；使用 `SendRequestResult.ExtractionHits` 或 `RunStepResult.ExtractionHits` | 每条 `ExtractionHit { Variable, Path, Ok, Value?, Error? }` 渲染成功/失败；失败显示原因 | 成功显示写入变量值；失败逐条中文原因 | 无激活环境条目 `Error="没有活动环境"`；规则错误条目显示主契约 §3.4.2 的 JSONPath 错误码消息 |
| A-34 | 环境弹窗 | 环境管理器-加载/新建/打开编辑（环境管理器） | 打开环境编辑器（编辑当前环境或新建环境） | `IEnvironmentService.ListAsync`（若未加载）/ `GetActiveAsync`；读取可用的 `EnvironmentInfo`；`VariableRenderer` 变量预览（可选） | 编辑草稿：`Id?`、`Name`、`Variables`（末尾空行）、`Tls`、`Cookies`；新建默认变量 `baseUrl=http://127.0.0.1:8080`、`token=""`、`Tls` 空、`Cookies` 空罐 | 弹窗展示当前值；`Escape` 关闭（不保存）；`Ctrl+S` 触发保存（A-35） | `TP_DB_READ_FAILED` 提示；数据损坏字段由 Core 回退默认 |
| A-35 | 环境弹窗 | 保存环境（新建/编辑 + 激活）（环境管理器） | `Ctrl+S`/保存按钮；前置：环境名称非空 | `IEnvironmentService.SaveAsync(new SaveEnvironmentInput { Id?, Name, Variables, Tls, Cookies, MakeActive=true })` | 入参来自编辑器 DTO（variables 空 key 过滤；TLS 路径；Cookie 罐；`MakeActive=true` 自动激活）→ 返回 id | Toast「环境已保存」；关闭弹窗；刷新环境列表；`_tlsPassphrases[id] = 口令`（若输入） | `TP_ENV_NAME_REQUIRED`、`TP_ENV_NAME_DUPLICATE`、`TP_ENV_NOT_FOUND`、`TP_DB_WRITE_FAILED` → 弹窗内/Toast 提示并保留输入 |
| A-36 | 环境弹窗 | 删除环境（环境管理器） | 点击删除（当前编辑环境）；前置：环境列表数 >1 | `IEnvironmentService.DeleteAsync(id)` | 删除后若删的是激活环境则由 Core 自动激活剩余第一个（INV-06）；清除 `_tlsPassphrases[id]` | Toast「环境已删除」；关闭弹窗；刷新环境列表 | `TP_ENV_LAST_GUARD`（「至少保留一个环境」）→ 提示；`TP_ENV_NOT_FOUND`、`TP_DB_WRITE_FAILED` |
| A-37 | 顶栏 | 环境切换（环境切换） | 顶栏环境下拉选择 | `IEnvironmentService.SetActiveAsync(id)` → `ListAsync`（可 `EnsureDefaultEnvironmentAsync` 兼容） | 入参 `id`；INV-01 唯一激活；返回 void | 激活环境与上下文整体切换（变量/Cookie/TLS）；刷新环境下拉/徽标/依赖视图 | `TP_ENV_NOT_FOUND`、`TP_DB_WRITE_FAILED` → 提示并恢复原选择 |
| A-38 | 环境弹窗 | 变量编辑（变量编辑） | 编辑变量 key/value 行（增删改） | 草稿层无调用；`VariableRenderer.ToMap/Render`（可选预览）；保存随 A-35 | 构造 `VariableItem[]`（过滤空 key；key trim）；返回随 `SaveAsync` | 草稿列表更新（末行自动补空行） | 空 key 不保存；保存错误见 A-35 |
| A-39 | 环境弹窗 | Cookie 罐查看 / 编辑（Cookie 罐查看） | 查看条目；增删改条目字段（name/value/domain/path/expires/secure/hostOnly）；切换 `Enabled`；保存 | `IEnvironmentService.GetCookieJarAsync(id)`（或 `EnvironmentInfo.Cookies`）；`CookieJarCodec.ParseJson/Serialize`（草稿校验/整理）；保存：`SaveCookieJarAsync(id, jar)` 或随 A-35 `SaveAsync(Cookies)` | 入参 `CookieJar { Enabled, Items[] }`；返回更新后 `EnvironmentInfo` | 草稿更新；保存后持久化并刷新环境 | `TP_ENV_NOT_FOUND`、`TP_DB_WRITE_FAILED`、`TP_DB_READ_FAILED`；空 name 条目保存时过滤 |
| A-40 | 环境弹窗 | TLS 配置（选择证书/私钥/CA + 会话口令）（TLS 配置） | 点击选择 cert/key/CA → 文件对话框；输入口令（内存）；保存随 A-35 | `IFileDialogService.OpenFileAsync`（证书/私钥/CA 过滤器）→ 写入草稿 `TlsConfig`；`_tlsPassphrases[id]` 仅内存；保存 `Environments.SaveAsync(Tls)` | 入参 `TlsConfig { CertPath, KeyPath, CaPath }` + 内存口令；不落库口令；发送时校验（`TP_TLS_HTTPS_ONLY`、`TP_TLS_CERT_KEY_REQUIRED`、`TP_TLS_CERT_NOT_FOUND` 等 TLS 错误码） | 路径显示于编辑器；保存后持久化路径；口令仅本次会话有效 | 对话框取消不改草稿；文件可暂不存在（发送时 `TP_TLS_CERT_NOT_FOUND` 等）；保存错误见 A-35 |
| A-41 | 环境弹窗（扩展，PRD 5.6.3） | 导出环境 | 环境编辑器「导出环境」→ 保存文件对话框（取消中止） | `ExportEnvironmentJsonAsync(new ExportEnvironmentInput(name, variables, tls, cookies))` → `IFileDialogService.SaveFileAsync` → `SaveTextFileAsync(path, json)` | 入参来自编辑器草稿；返回便携环境 JSON（version=1, kind=tinypost.environment）；默认名 `<环境名>.json` | Toast「环境已导出」/「已取消导出」 | `TP_ENV_NAME_REQUIRED`（名称为空提示「请填写环境名称」）、`TP_FILE_WRITE_FAILED` |
| A-42 | 历史侧栏 | 历史列表 / 搜索（历史列表） | 启动/发送或运行后/切换历史 Tab/输入搜索词 | `IHistoryService.ListAsync(50)`；搜索过滤用 `TextSearch.FindSpans` | 返回 `HistoryEntry[]`（id DESC，近 50 条）；展示 method/url/status/durationMs/createdAt/`StatusKind` | 列表渲染；空态提示发送后自动留档 | `TP_DB_READ_FAILED` → 提示并可重试 |
| A-43 | 历史侧栏→请求编辑器 | 回填到编辑器（回填到编辑器） | 点击历史条目 | 无新服务调用（使用已加载 `HistoryEntry`）→ 编辑器/响应区状态回填 | 回填 `Method/Url/RequestHeaders/RequestBody/Auth/Query/Meta` 与响应快照（status/headers/body/durationMs/sizeBytes 估算）；解除已保存请求绑定 | 编辑器显示历史请求定义；响应区展示历史响应；不自动保存集合 | JSON 列已由 Core 解析回退；`status=null` 显示失败占位（`HistoryStatus.Failed`） |
| A-44 | 历史侧栏 | 清空历史（清空历史） | 点击清空 → **二次确认**（取消中止） | `IHistoryService.ClearAsync()` | 物理清空全部历史（TP-BR-10）；不影响集合/环境/设置 | 历史列表置空并显示空态 | `TP_DB_WRITE_FAILED` → 提示且保留列表 |
| A-45 | 侧栏/导入弹窗 | 导入文件（Postman Collection / Postman Environment / 便携 JSON / 备份 JSON）（导入 Postman Collection） | 点击导入 → 文件对话框（取消中止）→ 解析后若为 `ParsedPortableBackup` 必须**二次确认合并**（取消中止） | `IFileDialogService.OpenFileAsync` → `ParseImportFileAsync(path)` →（如 `ParsedPortableBackup` 确认）→ `ApplyImportAsync(parsed)` | 返回 `ParsedImport`；应用返回 `ImportApplyResult`（Format/CollectionId/EnvironmentId/计数/AppliedSettings）；导入环境重名由 Core 自动加时间戳后缀 | 成功 Toast：导入集合「已导入 N 个请求」/ 导入环境「已导入环境「name」」/ 备份合并「已导入备份中的集合和环境」；刷新集合/请求项/环境/设置（若 AppliedSettings）；展开新集合、切到集合 Tab | 解析错误（主契约 §3.4.2 导入相关错误码）显示 `Message` 且不写库；应用错误（数据库/环境/设置相关错误码）显示 `Message`；已导入部分保留 |
| A-46 | 侧栏/更多菜单 | 备份数据库（备份数据库） | 点击备份 → 文件对话框（取消中止） | `IFileDialogService.SaveFileAsync`（建议名 `tinypost-backup-YYYY-MM-DD-HH-MM-SS.db`，filter db）→ `BackupDatabaseAsync(path)` | 入参目标路径；返回 void；整库 `.db` 副本 | Toast「已备份全部数据」/「已取消备份」 | `TP_DB_NOT_INITIALIZED`、`TP_FILE_WRITE_FAILED` → 提示「备份失败」/具体消息 |
| A-47 | 侧栏/更多菜单 | 恢复数据库（恢复数据库） | 点击恢复 → **二次确认**「恢复将用备份覆盖当前全部本地数据（集合、环境、历史、设置），且不能撤销。确定继续？」（取消中止）→ 文件对话框（取消中止） | `IFileDialogService.OpenFileAsync`（filter db）→ `RestoreDatabaseAsync(path)` → 全量重载（`Settings.GetAsync`、`Environments.EnsureDefaultEnvironmentAsync`/`ListAsync`、`Collections.ListAsync`、`ListRequestsAsync`、`History.ListAsync(50)`）；`_tlsPassphrases.Clear()`、清空响应/运行面板/编辑器绑定 | 恢复成功后所有数据/设置来自备份库；旧库备份自动补列迁移；失败由 Core 回滚原库 | Toast「已从备份恢复」/「已取消恢复」；界面全量刷新 | `TP_BACKUP_NOT_FOUND`、`TP_BACKUP_INVALID`、`TP_BACKUP_RESTORE_FAILED`（已回滚原库）、`TP_DB_NOT_INITIALIZED`；恢复期间禁用写操作/发送/运行 |

### 4.3 Core 方法 → Action 反向覆盖（双向可追溯）

| Core 方法/工具 | 对应 Action / 用途 |
|---------------|-------------------|
| `ITinyPostCore.InitializeAsync` | A-01 |
| `IHttpService.SendAsync` | 由 `Requests.SendAsync` 内部调用（A-21/A-29）；测试可直接调用 |
| `IHttpService.Cancel` | A-22、A-31（经 CTS 取消运行；发送取消直接调用） |
| `IHttpService.SaveBinaryResponseAsync` | A-26（二进制响应另存） |
| `IRequestExecutionService.PrepareAsync` | 内部由 `SendAsync` 调用；契约面的渲染/准备测试入口（无独立 UI Action） |
| `IRequestExecutionService.SendAsync` | A-21；集合运行内部每步（A-29） |
| `IRequestExecutionService.ExtractToActiveEnvironmentAsync` | A-25 |
| `IEnvironmentService.ListAsync` | A-01、A-34、A-37/A-47 刷新 |
| `IEnvironmentService.EnsureDefaultEnvironmentAsync` | A-01、A-47 |
| `IEnvironmentService.GetActiveAsync` | A-20、A-27、A-34、A-38（读取激活上下文/变量） |
| `IEnvironmentService.SetActiveAsync` | A-37；A-45（便携备份 isActive 内部调用） |
| `IEnvironmentService.SaveAsync` | A-35（含 A-38/A-40 的草稿保存）；A-45（导入环境内部） |
| `IEnvironmentService.DeleteAsync` | A-36 |
| `IEnvironmentService.RenderTemplateAsync` | A-38 变量预览（可选）；测试/工具 |
| `IEnvironmentService.GetCookieJarAsync` | A-39（打开环境编辑器读取罐） |
| `IEnvironmentService.SaveCookieJarAsync` | A-39（保存 Cookie 罐） |
| `ICollectionService.ListAsync` | A-01、A-03、A-11、A-47 |
| `ICollectionService.CreateAsync` | A-04、A-11（无集合时先建） |
| `ICollectionService.RenameAsync` | A-05 |
| `ICollectionService.DeleteAsync` | A-06 |
| `ICollectionService.ListRequestsAsync` | A-01、A-08、A-15/A-10 刷新、A-47 |
| `ICollectionService.SaveRequestAsync` | A-10、A-11、A-13、A-16、A-32/规则保存；A-45 导入内部 |
| `ICollectionService.RenameRequestAsync` | A-12 |
| `ICollectionService.DeleteRequestAsync` | A-14 |
| `ICollectionService.ReorderRequestsAsync` | A-15 |
| `ICollectionRunService.RunAsync` | A-29（进度 A-30、中止 A-31、提取结果 A-33） |
| `IHistoryService.ListAsync` | A-01、A-42、A-47 |
| `IHistoryService.AppendAsync` | 内部由 `SendAsync`/集合运行调用（A-21/A-29）；无独立 UI Action |
| `IHistoryService.ClearAsync` | A-44 |
| `ISettingsService.GetAsync` | A-01、A-02、A-47 |
| `ISettingsService.SaveAsync` | A-02、A-28（cURL -k 开启 insecure）、A-45（便携备份 settings 内部） |
| `IImportExportService.ParseImportFileAsync` / `ParseImportJsonAsync` | A-45（`ParseImportJsonAsync` 同时供测试/粘贴文本） |
| `IImportExportService.ApplyImportAsync` | A-45 |
| `IImportExportService.ExportCollectionJsonAsync` | A-07 |
| `IImportExportService.ExportEnvironmentJsonAsync` | A-41 |
| `IImportExportService.SaveTextFileAsync` | A-07、A-26、A-41 |
| `IImportExportService.SaveBytesFileAsync` | 通用字节写出工具（A-26 二进制使用 `IHttpService.SaveBinaryResponseAsync`；供测试/备用） |
| `IImportExportService.BackupDatabaseAsync` | A-46 |
| `IImportExportService.RestoreDatabaseAsync` | A-47 |
| `QueryBuilder.*` | A-17 |
| `MultipartBuilder.*` / `UrlEncodedBuilder.*` | A-18（预览/校验）；Core 发送内部 |
| `AuthApplier.Apply/ParseJson` | A-19（预览）、A-27（复制 cURL）；Core 发送内部 |
| `RequestMetaCodec.Parse/Serialize/Default` | A-18、A-32；Core 存储内部 |
| `RequestOrder.MoveId/Compare` | A-15（拖拽新顺序计算） |
| `JsonPathEvaluator.ExtractByRules/Query` | A-25、A-32（试算）；Core 内部 |
| `CookieJarCodec.*` | A-39（草稿/展示规范）；Core 内部 |
| `ContentTypeHelper.*` / `ResponseBodyFormatter.*` / `XmlFormatter.*` / `ByteSizeFormatter.*` | A-23、A-26 |
| `TextSearch.FindSpans/IndexToPos` | A-03、A-24、A-42 |
| `CurlParser.Parse` | A-28 |
| `CurlBuilder.Build/ShellQuote` | A-27 |
| `PostmanParser.*` | 经 A-45 `ParseImportJsonAsync` 内部调用；测试直接调用 |
| `VariableRenderer.*` / `VariablesCodec.*` | A-27、A-34、A-38；Core 内部 |
| `AppPaths.*` | A-01（默认路径由 `InitializeAsync` 使用） |
| `IFileDialogService.OpenFileAsync/SaveFileAsync` | A-07、A-18、A-26、A-40、A-41、A-45、A-46、A-47 |
| `IClipboardService.SetTextAsync` | A-27（及通用复制文本） |

> 其余未列于 UI 的 Core 方法（如 `SaveBytesFileAsync`）已在上表注明内部/测试用途；全部 Core 方法均有对应调用方或声明用途，双向可追溯。

## 5. 页面/区块数据加载与交互约束

### 5.1 加载矩阵

| 页面/区块 | 初始加载 | 绑定 DTO / 状态 | 触发刷新的 Action |
|----------|---------|----------------|-------------------|
| 顶栏（品牌/环境选择/编辑变量/新建环境/超时/跟随重定向/允许不安全证书/警示条） | `Settings.GetAsync`、`Environments.EnsureDefaultEnvironmentAsync` | `AppSettings`、`EnvironmentInfo[]`（当前激活项）、`EnvironmentStatus`、警示条条件 `Insecure` | A-02、A-35、A-36、A-37、A-47 |
| 集合/历史侧栏 | `Collections.ListAsync`、`ListRequestsAsync(null)`、`History.ListAsync(50)` | `CollectionInfo[]`、`SavedRequest[]`、`HistoryEntry[]`、`RunEnabledFlag`、`HistoryStatus` | A-04/05/06/07、A-10~16、A-42/44/45/47 |
| 请求编辑器（方法/URL/查询参数/Headers/Body/Auth/提取规则/保存控件/复制 cURL/发送/取消） | A-01 后由选中请求项或空草稿初始化 | `RequestDefinition` 草稿 + `AuthConfig`、`HeaderItem[]`、`QueryItem[]`、`FormField[]`、`UrlEncodedField[]`、`ExtractRule[]`、`RequestMeta`、保存绑定 | A-09、A-21、A-28、A-43、A-47 |
| 响应区（Body/Headers/Redirects/Set-Cookie/提取/另存/搜索） | 发送完成/历史回填/运行步骤查看 | `HttpResponsePayload` / 历史快照、`ResponseBodyKind`、`ExtractionHit[]` | A-21、A-25、A-43、A-47 |
| 运行结果面板 | 运行开始（`IProgress<RunProgressEvent>`）/结束 | `CollectionRunResult`、`RunStepResult[]`、`CollectionRunStatus`、`RunStepStatus`、`Summary`、每步 `ExtractionHits` | A-29、A-30、A-31、A-47 |
| 环境编辑器弹窗 | 打开时取环境 DTO（或新建默认） | `SaveEnvironmentInput` 草稿（`VariableItem[]`、`TlsConfig`、`CookieJar`、口令内存） | A-34、A-35、A-36、A-38、A-39、A-40、A-41 |
| 导入/导出/备份动作 | 对话框选择路径后 | `ParsedImport`/`ImportApplyResult`/JSON 文本 | A-07、A-41、A-45、A-46、A-47 |

### 5.2 空态 / 加载 / 错误 / 取消（双端一致，D4 落地）

- **空态**：集合空「还没有集合。可新建，或导入 Postman / TinyPost JSON。」；请求项空引导新建/保存；历史空说明发送后自动留档；响应空提示发送请求后查看；运行面板空提示选择集合运行。
- **加载**：发送中按钮显示忙碌/可取消；集合运行中步骤状态 `RunStepStatus.Sending`；导入/备份/恢复/保存中禁用重复点击（不显示假进度）。
- **错误**：`TinyPostException.Message` 以内联错误条/Toast/弹窗展示（中文直白，原因+出路），不静默失败、不显示堆栈；错误条在下次成功操作或关闭时清除。
- **取消**：发送取消显示「已取消」并恢复按钮；运行取消保留已完成步骤与已回写变量；对话框取消显示「已取消…」提示，不改动数据。
- **确认规则（双端一致）**：删除集合（A-06）、删除请求项（A-14）、清空历史（A-44）、恢复数据库（A-47）、导入便携备份合并（A-45）必须二次确认；确认按钮 danger 语义；确认文案与 PRD 一致（D4 写死）。
- **快捷键**：`Ctrl+Enter` 发送（A-21）；`Ctrl+S` 保存上下文（编辑器保存 A-10 / 环境弹窗保存 A-35 / cURL 弹窗导入 A-28）；`Escape` 关闭弹窗；响应搜索 `Enter` 下一个/`Shift+Enter` 上一个（A-24）；双端一致。

## 6. 与主契约的边界与一致性约定

- **错误码**：本文不定义新错误码；所有错误码/消息以 `tinypost-client-api.md` §3.4.2 为唯一源。
- **枚举**：本文引用的枚举均来自 `03-common-enums.md` / `04-business-enum.md`，不新增/重定义；显示标签取枚举池。
- **DTO**：页面绑定只使用主契约 §5.1 的 DTO/record；ViewModel 可派生展示字段（如格式化字符串、秒/毫秒换算），不新增持久化字段。
- **敏感数据**：口令仅 `_tlsPassphrases` 内存字典；不写入页面日志/错误文案；`HistoryEntry`/`SavedRequest` 中凭据按 DTO 原样展示，不导出到日志（TP-BR-02）。
- **平台隔离**：WinUI 3 与 Avalonia 两端 ViewModel 共用同一 `TinyPost.App.Shared` 逻辑；平台差异仅在 `IFileDialogService`/`IClipboardService`/窗口主题/控件外观（UI-R8、TP-BR-03）。

## 7. 自检与变更记录

### 7.1 前端调用契约自检

| 检查项 | 结果 | 证据 |
|--------|------|------|
| FL 36 个菜单项全部映射到 Action | ✅ 36/36 | §4.1 |
| 每个 Action 有 Core 服务方法/工具或平台端口调用 | ✅ | §4.2（全部 47 个 Action 均有「Core 调用」列） |
| 页面/区块加载与刷新覆盖 | ✅ | §3.5、§5.1 |
| Core 主要公开方法反向覆盖 | ✅ | §4.3 |
| 错误码/枚举未在本文重定义 | ✅ | §6（引用主契约 §3.4.2 与枚举池） |
| 平台端口签名与主契约一致 | ✅ | §2.1 ↔ 主契约 §5.11；§2.2 为 App.Shared 平台端口 |
| M4 前置（D4 PageSpec Action 映射） | ✅（待 D4 生成后逐项复核） | §4.1/§4.2/§4.3 |

### 7.2 变更记录（Step 7）

| 版本 | 日期 | 变更类型 | 变更说明 |
|------|------|---------|---------|
| v1.0 | 2026-12-19 | `initial` | 首版双端页面调用契约：平台端口 `IFileDialogService`/`IClipboardService` 与场景参数、启动/错误/取消/内存口令/刷新矩阵、FL 36 菜单 → 47 Action → Core 服务方法映射矩阵与反向覆盖、页面加载矩阵与空态/加载/错误/取消约定。相对基线 `api-tinypost.md`（Electron IPC 渲染层直调 `window.tinypost`）：改为经 `TinyPost.App.Shared` → `TinyPost.Core` 服务接口调用；文件对话框/剪贴板由平台壳端口注入；新增导出集合/环境、复制 cURL、导入 cURL、手动提取、响应搜索等 Action 映射 |
