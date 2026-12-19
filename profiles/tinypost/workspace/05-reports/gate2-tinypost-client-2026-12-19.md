# Gate 2 验证报告 — 代码→交付门控

| 属性 | 值 |
|------|-----|
| 模块 | tinypost-client |
| 扫描路径 | 后端 `D:\Project\TinyPost\dotnet\Core`（`src/TinyPost.Core`、`tests/TinyPost.Core.Tests`）；前端 `D:\Project\TinyPost\dotnet\Clients`（`src/TinyPost.App.Shared`、`src/TinyPost.WinUI`、`src/TinyPost.Avalonia`、`tests/TinyPost.App.Shared.Tests`）；契约源 `profiles/tinypost/workspace/02-detailed/api/`（`tinypost-client-api.md` v1.0、`tinypost-client-ui-contract.md` v1.0）与 `02-detailed/interaction/api-debugger/tinypost-client/tinypost-client.md` v1.0 |
| 检查时间 | 2026-12-19 |
| 激活链与口径 | 引擎机制（`engine-rules.md` ER-01~04 / GR-01~06）⊕ dotnet-core（`backend-rules.md` CORE-R1~R10 / CORE-W1~W3）⊕ dotnet-desktop（`desktop-frontend-rules.md` UI-R1~R9 / UI-W1~W3）⊕ tinypost（`tinypost-business-rules.md` TP-BR-01~10）。validation skill 中假定 Java/Web 业务系统的 BE-xx / FE-xx 清单在本激活链不适用，按「异栈激活时以该栈 rules 替换」以 CORE-R/UI-R 为判定方法（含规则给出的只读 grep 命令） |
| 构建/测试确定性检查（脚本已运行，结果随 ask 给出） | `dotnet-core: dotnet build dotnet/Core/TinyPost.Core.sln --nologo && dotnet test dotnet/Core/TinyPost.Core.sln --nologo --no-build` → **exitCode=0**；`dotnet-desktop: dotnet build dotnet/Clients/TinyPost.Clients.sln --nologo` → **exitCode=0**（本次未重复运行全量套件） |
| **总体判定** | **WARN** —— CRITICAL 项（CORE-R1~R10、UI-R1~R9、TP-BR-01~03、GR-01~06）全部通过；仅 WARNING 项存在 5 项建议/披露（W-1~W-5，见 §10），按引擎门控语义列建议项、用户确认后交付 |

> 证据路径均相对项目仓根 `D:\Project\TinyPost\`（另注明者除外）；`path:line` 行号以本次检查时文件内容为准。

---

## 1. 引擎机制检查（GR-01~GR-06 / ER-04）

| 编号 | 检查项 | 结果 | 证据 |
|------|--------|------|------|
| GR-01 | 代码提交前必须执行激活层规则扫描 | ✅ PASS | 本次对 `dotnet/Core` 与 `dotnet/Clients` 全量源码执行三层规则逐项扫描（本报告 §2~§6），无跳过项；扫描覆盖本次交付全部代码（模块 `tinypost-client`，两仓：`dotnet/Core/TinyPost.Core.sln`、`dotnet/Clients/TinyPost.Clients.sln`） |
| GR-02 | 代码变更必须编译通过 | ✅ PASS | 脚本已运行 `dotnet build dotnet/Core/TinyPost.Core.sln --nologo`（含测试项目）与 `dotnet build dotnet/Clients/TinyPost.Clients.sln --nologo`（含 `TinyPost.WinUI`、`TinyPost.Avalonia`、`TinyPost.App.Shared` 与 `TinyPost.App.Shared.Tests`，项目清单见 `dotnet/Clients/TinyPost.Clients.sln`）→ 均 exitCode=0（ask 给定） |
| GR-03 | 新增/修改接口必须补 E2E 测试（完整链路） | ✅ PASS（适配为服务级集成测试） | 本产品接口面为 `TinyPost.Core` 进程内服务（D3 §1.3 决策 1/§3.1），无 HTTP 端点；等价以真实 SQLite 临时库的服务级集成测试覆盖完整链路：集合 CRUD+级联/重排/复制（`tests/.../Services/CollectionServiceTests.cs:11,36,112,135`）、环境 CRUD+唯一激活+守卫+接替（`EnvironmentServiceTests.cs:11,30,88,113`）、请求项保存→列表→更新→删除（`RequestExecutionServiceTests.cs:11,95,156,183,241`）、历史追加/列表/清空（`HistoryServiceTests.cs`）、设置读写（`SettingsServiceTests.cs`）、导入/导出往返/备份恢复（`ImportExportServiceTests.cs:15,30,79,106,161,208,245,266`）、集合运行/取消/前置校验（`CollectionRunTests.cs:49,112,152,193,247`）、HTTP 传输（`HttpServiceTests.cs:23,66,93,137,182,218,280+`）、旧库兼容（`DatabaseCompatibilityTests.cs:20,121,243`）；共 111 个 `[Fact]` 用例，脚本 `dotnet test` exitCode=0 |
| GR-04 | 测试代码必须编译通过 | ✅ PASS（Core 测试已运行通过；Clients 测试仅编译未运行） | Core 测试项目随 `dotnet test` 编译并执行（exitCode=0）；`TinyPost.App.Shared.Tests` 在 `dotnet/Clients/TinyPost.Clients.sln` 中，`dotnet build` exitCode=0 说明测试代码编译通过；本次未运行 Clients 27 个 xUnit 用例（脚本未要求，按约束不自行重跑全量套件；测试方法清单见 `dotnet/Clients/tests/TinyPost.App.Shared.Tests/*.cs`） |
| GR-05 | 前后端契约必须逐一对齐 | ✅ PASS（附 W-4 建议） | 见 §7 对齐核对：8 个服务接口 39 方法签名 ↔ D3 §5.2~§5.9 全量一致；73 个错误码名称 73/73 一致；13 个枚举名称/取值一致；UI 契约 §4.2 的 47 个 Action 所引用的 Core 方法/工具均存在且被 Clients 调用（内部/可选方法按 UI 契约 §4.3 声明用途）；XAML 绑定根属性 371 个全量命中、0 缺失。非阻塞偏差（`TP_DB_NOT_INITIALIZED` 无抛出路径等）见 W-4 |
| GR-06 | 前后端对齐检查必须在标记前端任务完成前执行并记录结果 | ✅ PASS | 本次检查执行并记录于本报告 §7（含可复现命令与输出 §8），未跳过记录；`INDEX.md` 同步更新 `stages.validation`、`gates.gate2` 与 pipeline 条目 |

---

## 2. 后端规则扫描（backend-rules CORE-R1~R10，10 项 CRITICAL）

> `backend-rules.md` 为 dotnet-core 栈 Gate 2 等价规则集；判定方法按其检查方法列执行（只读浏览 + 自检 grep；构建/测试结果取脚本给定）。

| 编号 | 检查项 | 结果 | 违规文件 / 证据 |
|------|--------|------|----------------|
| CORE-R1 | 构建与测试门禁全绿 | ✅ PASS | 脚本给定：`dotnet build dotnet/Core/TinyPost.Core.sln --nologo && dotnet test dotnet/Core/TinyPost.Core.sln --nologo --no-build` → exitCode=0；源码扫描 `[Fact(Skip` / `Skip =` 无命中（0 跳过）；`[Fact]` 计数 111（64 + 47），与 `INDEX.md:94` 记录一致 |
| CORE-R2 | 数据兼容（SQLite 5 表 / 列默认值 / JSON camelCase / 默认路径 / 旧库直开） | ✅ PASS | `dotnet/Core/src/TinyPost.Core/Storage/Database.cs:268-313` 新建 DDL 与基线 `src/main/db.ts:62-106` 逐表逐列一致（5 表、`request_history`/`environments`/`collections`/`saved_requests`/`settings`、各 DEFAULT 与 `datetime('now', 'localtime')`）；兼容迁移 `Database.cs:187-257` 等价 `src/main/db.ts:108-118`（`ensureColumn` 补列 + `sort_order` 回填）；JSON 序列化 camelCase/省略 null/枚举字面量 `Storage/JsonCodec.cs:18-37,41-160`；默认路径 `Utilities/AppPaths.cs:10-42`（Windows `%APPDATA%/tinypost`、Linux `XDG_CONFIG_HOME` 优先或 `~/.config/tinypost`、`tinypost.db`）；旧 schema 直开测试 `tests/.../Storage/DatabaseCompatibilityTests.cs:19-118`（旧库补列回填保留列值）、`:120-241`（新库 DDL/JSON 列 camelCase/枚举字面量）、`:243+`（未初始化与幂等） |
| CORE-R3 | 便携备份兼容（PORTABLE_VERSION=1 / kind 三值 / 字段结构 / 校验消息语义 / 往返 / 旧备份） | ✅ PASS | `ImportExport/PortableCodec.cs:11-14`（`PortableVersion=1`、`tinypost.collection` / `tinypost.environment` / `tinypost.backup`）；字段校验与消息 `PortableCodec.cs:16-459`（缺 version/版本≠1/未知 kind/字段级消息等价 `src/shared/portable.ts:17-65`）；导出文档结构 `Services/ImportExportService.cs:242-326`；往返测试 `tests/.../Utilities/PortableTests.cs:10-95`、`tests/.../Services/ImportExportServiceTests.cs:105-159`（便携集合导入导出往返一致）、`:207-243`（备份合并/激活/设置）、`:266+`（整库备份恢复与失败回滚）、`PortableTests.cs:26-35`（旧文件缺 `runEnabled` 视为参与） |
| CORE-R4 | 行为等价（渲染/JSONPath/Cookie/cURL/Postman/multipart/urlencoded/xml/contentType/requestMeta/requestOrder/collectionRun） | ✅ PASS | 基线 16 个 vitest 文件（`src/shared/*.test.ts` 9 个 + `src/renderer/src/lib/*.test.ts` 7 个）逐项映射到 C# 用例并通过（`dotnet test` exitCode=0）：vars→`Utilities/VarsTests.cs`；jsonpath→`JsonPathTests.cs`；cookies→`CookiesTests.cs`；curl→`CurlTests.cs`；postmanImport→`PostmanImportTests.cs`；multipart→`MultipartTests.cs`；urlencoded→`UrlEncodedTests.cs`；contentType→`ContentTypeTests.cs`；requestMeta→`RequestMetaTests.cs`；requestOrder→`RequestOrderTests.cs`；xml→`XmlTests.cs`；collectionRun→`Services/CollectionRunTests.cs`；importFile→`ImportFileTests.cs`；portable→`PortableTests.cs`；query→`QueryTests.cs`；prepareRequest→`Services/PrepareRequestTests.cs`；另有 FormatTests/AuthApplierTests/RequestMetaTests 等覆盖纯函数与格式工具；实现位于 `Utilities/*` 与 `Services/*`，无空壳/占位（CORE-W3 grep 通过） |
| CORE-R5 | 红线（无遥测/云同步；敏感信息不入日志/文案；insecure 默认 false） | ✅ PASS | `grep -rniE "telemetry\|sentry\|analytics\|appcenter\|update.*check" dotnet/Core/src` → 0 命中；Core 源码 `Console.`/`Debug.`/`Trace.`/`ILogger`/`Debugger.` → 0 命中（无日志输出面）；`Models/AppSettings.cs:4` `Insecure = false` 默认；`Services/SettingsService.cs:47` 仅在存储值 `"1"` 时开启；`Services/RequestExecutionService.cs:134` 透传设置；错误消息不拼入口令/令牌（`Http/HttpService.cs:541-545` 口令失败文案不含口令；`Storage/Database.cs:29`、`ImportExport/PortableCodec.cs` 等均无敏感值） |
| CORE-R6 | 分层边界（Core 不引用 UI/平台框架；仅 Microsoft.Data.Sqlite + BCL） | ✅ PASS | `grep -rnE "WinUI\|Avalonia\|System\.Windows\|Electron" dotnet/Core/src` → 0 命中；`dotnet/Core/src/TinyPost.Core/TinyPost.Core.csproj:14` 唯一 PackageReference 为 `Microsoft.Data.Sqlite 8.0.*`；`grep -rnE "\bunsafe\b\|\bdynamic\b" dotnet/Core/src` → 0 命中 |
| CORE-R7 | 三平台可运行（win-x64 / linux-arm64 / linux-x64 原生资产） | ✅ PASS（运行时未在本机验证 Linux） | `Microsoft.Data.Sqlite 8.0.*` → `SQLitePCLRaw.lib.e_sqlite3` 恢复资产含 `runtimes/linux-arm64/native/libe_sqlite3.so`、`runtimes/linux-x64/native/libe_sqlite3.so`、`runtimes/win-x64/native/e_sqlite3.dll`（`dotnet/Core/src/TinyPost.Core/obj/project.assets.json:79,123,151`）；Core 目标框架 `net8.0` 无平台限定；平台分支仅 `Utilities/AppPaths.cs:12` `OperatingSystem.IsWindows()` 区分数据目录（契约 §3.2 平台条件允许）；`Clients/src/TinyPost.Avalonia/TinyPost.Avalonia.csproj` 为 `net8.0` 无 RID 限定，依赖 `Avalonia 11.2.7`/`Avalonia.Desktop` 支持 `linux-arm64`/`linux-x64`；**披露**：本机为 Windows，未在 Linux/麒麟运行验证 |
| CORE-R8 | HTTP 语义完整（总 deadline/重定向/ insecure/客户端证书/取消/Set-Cookie/二进制保留） | ✅ PASS | `Http/HttpService.cs`：总 deadline `:165-167,362-377`；手动重定向最多 10 跳与 301/302/303 转 GET、307/308 保留方法 `:233-249,379-384`；insecure 与客户端证书/CA `:469-633`；按 requestId 取消与同 id 重发取消旧请求 `:77-126,194-221`；Set-Cookie 逐跳事件 `:226-231,635-642`；Content-Type 判定与二进制原始字节按 requestId 缓存 `:283-316,334-360`；响应头字典小写与 `set-cookie` 换行连接 `:653-675`（与 `Models/HttpResponsePayload.cs:6` 注释/基线 Node 行为一致）；用例 `tests/.../Http/HttpServiceTests.cs:23-380`（基本 GET/过滤头、二进制另存与缓存清除、Set-Cookie 与 302、303/307/不跟随/最多 10 跳、超时/取消/同 id 重发、校验/连接失败/文件/TLS 错误、HTTPS insecure/客户端证书、Location 无效与 multipart/urlencoded） |
| CORE-R9 | 写操作事务与不变量（INV-01~07） | ✅ PASS | `Storage/Database.cs:55-87` 写事务串行（`SemaphoreSlim` + `BeginTransaction`/Rollback）；INV-01 `Services/EnvironmentService.cs:109-156,218-241,515-528` 事务先清后置；INV-02 `Services/CollectionService.cs:402-445,482-494` 一致性校验+0..n-1；INV-04 `CollectionService.cs:141-178` 事务先删请求项再删集合；INV-06 `EnvironmentService.cs:277-346` 总数≤1 守卫+自动接替激活；INV-07 `EnvironmentService.cs:194-204,225-234,267-270`；INV-03 `Services/HistoryService.cs:81-96` 仅 INSERT、`:152` 物理清空；备份恢复文件级事务 `Storage/Database.cs:133-185`；用例 `EnvironmentServiceTests.cs:30-86`、`CollectionServiceTests.cs:11-34,112-133`、`ImportExportServiceTests.cs:266+`、`HistoryServiceTests.cs` |
| CORE-R10 | 取消与并发（同 requestId 取消旧请求；OperationCanceledException；无阻塞等待） | ✅ PASS | `grep -rnE "\.Result\b\|\.Wait\(\|GetAwaiter\|Task\.Run" dotnet/Core/src` → 0 命中；`HttpService.cs:110-121` 同 id 新请求取消旧请求，`:194-221,256-279` 取消抛 `OperationCanceledException("已取消")`；`Services/CollectionRunService.cs:133-149` 取消步骤记 `Cancelled` 并返回 `Status=Cancelled` 结果；`:33-36,186` 单飞守卫 `Interlocked`；服务层捕获/透传 `OperationCanceledException`（如 `CollectionService.cs:93-96`）；用例 `HttpServiceTests.cs:181-216`、`CollectionRunTests.cs:193-244,247+` |

> 计数：CORE-R1~R10 通过 **10/10**，失败 0。

### 后端 WARNING（CORE-W1~W3）

| 编号 | 检查项 | 结果 | 证据 |
|------|--------|------|------|
| CORE-W1 | 测试覆盖：每个移植模块有对应测试类；关键服务有正常+异常路径 | ✅ PASS（附覆盖率未测量披露） | 26 个测试类 / 111 `[Fact]`：Storage（`DatabaseCompatibilityTests`）、Http（`HttpServiceTests`）、Services（8 服务对应 `CollectionServiceTests`/`EnvironmentServiceTests`/`RequestExecutionServiceTests`/`PrepareRequestTests`/`CollectionRunTests`/`HistoryServiceTests`/`SettingsServiceTests`/`ImportExportServiceTests`）、Utilities（AuthApplier/ContentType/Cookies/Curl/Format(含 TextSearch/ByteSize/ResponseBody/ApPath)/ImportFile/JsonPath/Multipart/Portable/PostmanImport/Query/RequestMeta/RequestOrder/UrlEncoded/Vars/Xml）均正常+异常用例（如 `CollectionRunTests.cs:247+` 前置校验、`HttpServiceTests.cs:218+` 校验错误、`ImportExportServiceTests.cs:14` 读取错误、`PortableTests.cs:51-76` 拒绝非法输入）；覆盖率工具未配置，数值未测量（见 §6） |
| CORE-W2 | 用户可见错误消息中文、原因+出路，不暴露 .NET 堆栈/系统术语（ER-04） | ⚠️ WARN（W-1） | 绝大多数异常消息为中文直白文案（如「请填写环境名称」「环境名称已存在：{name}」「请求超时」「至少保留一个环境」「请为「{key}」选择文件」）；但以下 D3 默认消息含开发者术语或透传底层异常文本：`CollectionService.cs:427`「orderedIds 与集合内请求项不一致」（字段名）；`Database.cs:29`「核心库未初始化，请先调用 InitializeAsync」（API 名）；`HttpService.cs:212,220,270,278`「请求失败: {ex.Message}」与 `ImportExportService.cs:435`、`Database.cs:177`「恢复失败：{ex.Message}」透传 .NET 原始异常英文描述；`MultipartBuilder.cs`「multipart boundary 与内容冲突」。以上均与 `tinypost-client-api.md:202,220,242,274` 默认模板一致（非实现偏离契约），记建议项 W-1 |
| CORE-W3 | 公开类型/方法有 XML 注释或清晰中文说明；无 TODO/占位 | ✅ PASS | `grep -rnE "TODO\|NotImplementedException\|NotSupportedException\|待实现\|占位" dotnet/Core/src` 仅命中 `Utilities/ContentTypeHelper.cs:74` 注释「二进制响应写入历史时的占位说明」（正常业务注释，非占位实现）；公共类型/DTO/接口/工具均带 XML `<summary>`（如 `Abstractions/*.cs`、`Models/*.cs`、`Utilities/AppPaths.cs:9-42`、`TinyPostCore.cs:9-66`）；csproj 开启 `GenerateDocumentationFile`（`TinyPost.Core.csproj:9`） |

---

## 3. 前端规则扫描（desktop-frontend-rules UI-R1~R9，9 项 CRITICAL）

> `desktop-frontend-rules.md` 为 dotnet-desktop 栈 Gate 2 等价规则集；检查方法按规则列自检命令执行（排除 `bin/`、`obj/` 编译产物）；按模板「前端规则扫描」分区汇总后给出逐条结果。

| 区域 | 通过/总数 | 状态 |
|------|----------|------|
| 模块元信息（PageSpec 模块编码/App/业务类型/页面类型/设计文档路径） | 5/5 | PASS（D4 PageSpec §1，`tinypost-client.md:14-28`；Gate 1 已核，代码按 PageSpec 实现） |
| Action 定义（47 Action 双端映射） | 47/47 | PASS（共享 VM 实现；WinUI/Avalonia 页面控件对照见下） |
| 字典/枚举清单 | 13/13 | PASS（`Display/EnumLabels.cs:19-227` 与枚举池一致，标签引用池；无独立枚举值重定义） |
| 列表/侧栏/编辑器/响应/运行面板/环境/确认页 | 5/5 页 | PASS（P-01~P-05 双端 xaml/axaml 均实现，见 UI-R2 证据） |
| 全局一致性与双端等价 | 7/7 | PASS（共享 `TinyPost.App.Shared` 表现层；双端壳只做平台适配） |
| 文档版本（PageSpec/契约） | 4/4 | PASS（`tinypost-client.md:579-583`、`tinypost-client-ui-contract.md:395-399`、`tinypost-client-api.md:1092-1098`） |

| 编号 | 检查项 | 结果 | 违规文件 / 证据 |
|------|--------|------|----------------|
| UI-R1 | 构建门禁全绿（WinUI 3 与 Avalonia 均编译通过） | ✅ PASS | 脚本给定：`dotnet build dotnet/Clients/TinyPost.Clients.sln --nologo` → exitCode=0（`TinyPost.Clients.sln` 含 `TinyPost.App.Shared`/`TinyPost.WinUI`/`TinyPost.Avalonia`/`TinyPost.Core`/`TinyPost.App.Shared.Tests`） |
| UI-R2 | 双端全功能对齐（PageSpec 每页每 Action 两端实现；行为/确认/快捷键/文案一致） | ✅ PASS（附 W-5 交互细节建议） | 双端共用同一 `MainViewModel` 与子 ViewModel（`TinyPost.App.Shared/ViewModels/*.cs`，`TinyPostApp.cs:13-16` 装配）；触发控件对照：WinUI `MainWindow.xaml:32-44,75-151,203-229,447-575,641-839` 与 Avalonia `MainWindow.axaml:28-41,63-128,165-187,357-467,513-651` 同样绑定所选命令/状态（命令绑定清单对比：双端共同命令 38 个，差异项为 WinUI 通过 `MainWindow.xaml.cs:262-320` 的 ContentDialog 按钮事件与 `OnDialogClosed` 转发对应 `Confirm/CurlImport/ExtractDialog/Prompt/EnvEditor` 命令，属载体差异）；XAML 绑定根属性 371 个全量存在于 `App.Shared`/`Models`（脚本核对缺失 0）；确认文案/空态/快捷键与 PageSpec 一致（见 UI-R7 与 §8）；行为细节建议见 W-5 |
| UI-R3 | 核心边界（UI 只经 Core 公开接口/DTO；不直读写 SQLite、不自行发 HTTP、不复制核心业务逻辑） | ✅ PASS | `grep -rnE "SqliteConnection\|new HttpClient\|HttpClient\(" dotnet/Clients/src`（排除 bin/obj）→ 0 命中；`grep -rn "Microsoft.Data.Sqlite" dotnet/Clients/src` → 0 命中；Clients 无 SQL/JSON 解析/JSON 序列化实现（`grep -rnE "JsonDocument\|JsonSerializer\|JsonConvert\|SELECT \|INSERT \|UPDATE \|DELETE " dotnet/Clients/src` 仅命中枚举 `HttpMethod.DELETE` 的色语义 `Display/EnumLabels.cs:166`）；ViewModel 全部调用 Core 服务/工具（`MainViewModel.*.cs`、`RequestEditorViewModel.cs:283,326,332,370,516,581,780` 使用 `QueryBuilder`/`JsonPathEvaluator` 等 Core 工具）；行为对齐 PageSpec 与 UI 契约 §3.6 |
| UI-R4 | 离线与红线（无 webfont/CDN/远程资源/WebView/在线更新/遥测；insecure 开启态 UI 可见；二进制仅另存） | ✅ PASS | `grep -rniE "WebView\|cdn\.\|telemetry\|sentry\|analytics" dotnet/Clients/src` → 0 命中；`https?://` 扫描仅 XAML xmlns 与默认环境变量数据值 `http://127.0.0.1:8080`（`Dialogs.cs:181`，非远程资源）；字体仅系统字体栈（`App.xaml:65-66`、`App.axaml:51-52`，无 webfont）；insecure 常驻警示条：`MainViewModel.cs:347,395` + WinUI `MainWindow.xaml:51-53`、Avalonia `MainWindow.axaml:47-49`（同文案「已允许不安全证书，TLS 证书校验已关闭——仅建议用于内网自签环境」）；二进制响应不渲染文本仅另存：`ResponseViewModel.cs:188-229,403-415` + WinUI `MainWindow.xaml:570-580`、Avalonia `MainWindow.axaml:462-472`（二进制说明卡 + 「保存原始响应」，文本区隐藏） |
| UI-R5 | 设计系统与可达性（墨水与纸令牌/明暗跟随系统/焦点可见/Escape 关对话框/主要快捷键双端一致） | ✅ PASS（附 W-5 焦点细节建议） | 令牌：WinUI `App.xaml:12-60`、Avalonia `App.axaml:10-48` 明暗两套色板与 `03-ui-conventions.md:9-11` 一致（身份绿 `#0f6b4c`/`#3da87a`、暖纸底 `#f3f1ec`/`#121816`、卡片底 `#fffcf7`/`#1a221e`、分割线 `#d7d0c3`/`#2e3a34`）；圆角仅 6/10 两类（允许集 6/10/14 的子集）；方法色/状态色语义 `EnumLabels.cs:160-217` + `Theme.cs`（WinUI `TonePalette`、Avalonia `TonePalette` 同一映射 GET 绿/POST 蓝/PUT 琥珀/PATCH 紫/DELETE 红）；mono 字体用于 URL/响应/耗时/大小等（`App.xaml:65`、`MonoFontFamily` 引用 50 处；`Display/EnumLabels.cs:229-238` mono 注释 + XAML 绑定）；明暗跟随系统：WinUI `MainWindow.xaml.cs:81,100-117`（UISettings 监听 + `ElementTheme`）、Avalonia `App.axaml:6` `RequestedThemeVariant="Default"` + `Theme.cs:27` `ActualThemeVariant`；`Escape`：WinUI `MainWindow.xaml.cs:49-69,251-259`、Avalonia `MainWindow.axaml.cs:136-140`；快捷键：`Ctrl+Enter` 发送 `MainWindow.xaml.cs:39-43`/`MainWindow.axaml.cs:124-128`，`Ctrl+S` 保存上下文 `MainWindow.xaml.cs:44-48,58-62`/`MainWindow.axaml.cs:130-135`，响应搜索 `Enter`/`Shift+Enter` `MainWindow.xaml.cs:324-338`/`MainWindow.axaml.cs:143-155`；焦点可见：WinUI 显式 `FocusVisualPrimaryBrush`/`FocusVisualSecondaryBrush`（`App.xaml:33-34,57-58`），Avalonia 使用 `FluentTheme` 默认焦点视觉（无自定义 `:focus-visible` 样式，建议见 W-5）；减少动效：两端源码无 `Transition`/`Animation`/`Storyboard`（grep 0 命中），无自定义过渡可禁用 |
| UI-R6 | 无占位符（无 TODO/lorem/空壳页面/未绑定按钮；空态/加载/错误/取消态可见反馈） | ✅ PASS | `grep -rnE "TODO\|lorem\|NotImplementedException\|NotSupportedException\|待实现" dotnet/Clients/src` 仅命中两端 `Converters` 的 `ConvertBack` 单向前向转换常规抛 `NotSupportedException`（WinUI `Converters/Converters.cs:37`、Avalonia `Converters/Converters.cs:17`），非占位实现；`\uFF01`/emoji 扫描 0 命中；空态：集合空/无匹配/请求项空/历史空/响应空/运行面板无步骤（WinUI `MainWindow.xaml:80-81,140,152,492,566`；Avalonia `MainWindow.axaml:68-69,117,129,394,458`）；加载/错误/取消：启动遮罩（`MainWindow.xaml:624-639`/`MainWindow.axaml:653-667`）、响应错误与取消条（`MainWindow.xaml:537-541`/`MainWindow.axaml:429-433`）、弹窗内错误条（如 `MainWindow.xaml:657-659,769-771,788-790`/`MainWindow.axaml:520-522,589-591,603-605`）；所有命令按钮绑定命令（代码后置转发见 UI-R2） |
| UI-R7 | 危险操作二次确认（删除集合/请求项、清空历史、恢复备份、便携备份合并；确认按钮 danger 语义） | ✅ PASS | 5 处确认调用与 PageSpec §9.2 文案逐字一致（脚本比对 True）：A-06 `MainViewModel.Collections.cs:335`「删除集合/删除该集合及其全部请求？/删除/取消/danger」；A-14 `:527`「删除请求/删除请求「{name}」？/删除/取消/danger」；A-44 `:752`「清空历史/清空全部历史记录？/清空/取消/danger」；A-47 `MainViewModel.ImportExport.cs:145-150`「恢复数据库/恢复将用备份覆盖当前全部本地数据（集合、环境、历史、设置），且不能撤销。确定继续？/恢复/取消/danger」；A-45 `:41-46`「导入备份/将导入备份中的集合和环境，不会删除现有数据。完整数据库请用「恢复」。继续？/继续/取消/accent」；danger 语义：WinUI `MainWindow.xaml.cs:225-230`（`DangerButtonStyle`/`AccentButtonStyle`）+ `App.xaml:90-97`，Avalonia `MainWindow.axaml:627`（`ConfirmTone`→`ToneToBrush` bg，danger `#9b2c2c`/accent `#0f6b4c`）+ `App.axaml:78-93`；删除环境按 PageSpec §6.3/§9.2 无确认框、由 `TP_ENV_LAST_GUARD` 守卫拦截（`MainViewModel.Environments.cs:276-302`、`tinypost-client.md:74,365,383`） |
| UI-R8 | 平台隔离（WinUI 不引用 Avalonia；Avalonia 不引用 WinUI/Windows.*；平台无关逻辑在 App.Shared） | ✅ PASS | `grep -rnE "Avalonia" dotnet/Clients/src/TinyPost.WinUI` → 0 命中；`grep -rnE "Microsoft\.UI\.Xaml\|Windows\.UI" dotnet/Clients/src/TinyPost.Avalonia` → 0 命中；`grep -rnE "Avalonia\|Microsoft\.UI\.Xaml\|System\.Windows\|Windows\.UI" dotnet/Clients/src/TinyPost.App.Shared` → 0 命中；项目引用：`TinyPost.WinUI.csproj:22` 与 `TinyPost.Avalonia.csproj:16` 均仅引用 `..\TinyPost.App.Shared`，互不引用；平台端口实现位于各自 `Services/FileDialogService.cs`、`Services/ClipboardService.cs` |
| UI-R9 | 数据路径兼容（默认库位置经 Core 定位；不要求重新导入数据） | ✅ PASS | 两端装配 `TinyPostApp.cs:13-16` → `TinyPostCoreFactory.Create(new TinyPostCoreOptions { DatabasePath = null })`；`Core/TinyPostCore.cs:82` 使用 `AppPaths.GetDefaultDatabasePath()`；`Utilities/AppPaths.cs:10-42` 与 `03-test`/D3 §3.4.4 一致（Windows `%APPDATA%/tinypost`、Linux `~/.config/tinypost`）；`tests/.../Utilities/FormatTests.cs` 含「默认路径遵循平台约定」用例；`Core/TinyPost.Core` 保留旧库兼容迁移（CORE-R2） |

> 计数：UI-R1~UI-R9 通过 **9/9**，失败 0。

### 前端 WARNING（UI-W1~W3）

| 编号 | 检查项 | 结果 | 证据 |
|------|--------|------|------|
| UI-W1 | 视觉一致（同状态同控件两端外观一致；无未使用资源/死样式） | ⚠️ WARN（W-2） | 两端色板/色调/控件样式基本一致；但存在未引用资源：两端均定义 `AppTextBrush`（WinUI `App.xaml:17,41`、Avalonia `App.axaml:15,34`）但全仓无引用；WinUI 另定义未引用的 `AppAccentStrongBrush`（`App.xaml:20,44`）与 `AppAccentBorderBrush`（`App.xaml:22,46`）；文本前景依赖 Fluent 默认前景而非显式墨水与纸文字令牌；本次未做运行态截图/手工视觉走查（无运行环境），视觉一致性仅静态核对 |
| UI-W2 | 用户可见文案直白中文，说清结果/原因/下一步；禁 emoji/感叹号堆叠、空洞夸赞、系统腔（ER-04） | ✅ PASS | 见 §5 ER-04 扫描：全量中文字面量抽查无 emoji/全角感叹号/「操作成功」「太棒」「请确认您」「是否确定」等；空态/错误/取消/成功反馈均为原因+下一步（如「还没有集合。可新建，或导入 Postman / TinyPost JSON。」「当前步骤没有提取结果」「清除搜索后再排序」「请求项不存在，已刷新列表」）；`TinyPostException.Message` 原样展示（`ResponseViewModel.cs:282-295`、各 `MainWindow.*.cs` 的 `ShowToast(ex.Message)`） |
| UI-W3 | 响应式/性能（大列表虚拟化或分页；发送/运行不阻塞 UI 线程） | ⚠️ WARN（W-3） | 集合/请求项/历史列表两端均用非虚拟化 `ItemsControl`（WinUI `MainWindow.xaml:82,106,154`；Avalonia `MainWindow.axaml:70,89,131`），历史有 `limit=50` 上限但集合/请求项无分页/虚拟化；发送/运行经 `await` 异步调用，`HttpService` 使用异步 `HttpClient.SendAsync` 不阻塞 UI 线程；但 Core 读服务在 async 方法内先同步执行 `_db.Read`（如 `CollectionService.cs:19-30`、`EnvironmentService.cs:23-30`、`SettingsService.cs:18-25`），数据量大时同步 SQLite 读取会占用调用线程（当前本地小数据量可接受） |

---

## 4. 业务规则扫描（tinypost-business-rules TP-BR-01~10）

| # | 规则 | 结果 | 证据 |
|---|------|------|------|
| TP-BR-01 | 离线优先：禁止遥测/崩溃上报/云同步/外发统计；网络访问仅限用户显式目标请求 | ✅ PASS（CRITICAL） | Core `telemetry/sentry/analytics/appcenter/update.*check` grep → 0 命中；Clients `WebView/cdn./telemetry/sentry/analytics` grep → 0 命中；Clients 无 `HttpClient`/`new HttpClient`/`SqliteConnection` → 0 命中；唯一网络出站为 `Core/Http/HttpService.cs`（经 `IRequestExecutionService.SendAsync` 由用户显式发送/运行触发，目标即用户请求 URL）；无云同步/在线更新代码；依赖包清单无遥测 SDK（`TinyPost.Core.csproj:14`、`App.Shared.csproj:12`、`WinUI.csproj:20-21`、`Avalonia.csproj:13-15`） |
| TP-BR-02 | 敏感数据仅本机 SQLite，禁止明文写入日志或导出到备份之外 | ✅ PASS（CRITICAL） | Core/Clients 无日志输出语句（`Console.`/`Debug.`/`Trace.`/`ILogger`/`Debugger.` grep 仅命中 `obj` 生成文件，源码 0 命中）；TLS 口令仅存内存字典 `MainViewModel.cs:41`（`_tlsPassphrases`），不进入 `SaveEnvironmentInput`/`TlsConfig`（`Dialogs.cs:196-204`、`Models/TlsConfig.cs` 仅路径字段）；恢复成功后清空 `MainViewModel.ImportExport.cs:165`、关闭/删除环境清除（`MainViewModel.Environments.cs:250-256,285`）；敏感配置仅经 SQLite 列（`saved_requests.auth` 等）与便携备份格式（`PortableRequest` 含 auth/cookies、`PortableEnvironment` 含 cookies）落盘，与 D3 §4.3.5/§3.4.2 一致；错误文案不含令牌/口令（§2 CORE-R5 证据） |
| TP-BR-03 | 三平台等价（Windows x64 / 麒麟 V10 arm64 / 通用 Linux x64 行为一致；允许原生依赖但三平台可运行） | ✅ PASS（CRITICAL，附运行时披露） | Core `net8.0` 与共享 `App.Shared` `net8.0` 平台无关；`Microsoft.Data.Sqlite` 恢复含 `win-x64`/`linux-arm64`/`linux-x64` 原生资产（CORE-R7 证据）；唯一平台分支 `AppPaths.cs:12`（按契约允许）；Avalonia Linux 应用 `net8.0` 无 RID 限定；双端共用同一 `TinyPost.App.Shared` ViewModel，文案/确认/快捷键/状态逻辑同源（UI-R2/R5）；**披露**：本机 Windows 仅运行了 Windows 构建与 Core 测试，未在麒麟 arm64 / Linux x64 上实机运行；WinUI 仅 Windows、Avalonia 对应 Linux 属设计分流 |
| TP-BR-04 | 环境互斥：仅一个激活；变量渲染/cookie/TLS 取自激活环境 | ✅ PASS（CRITICAL） | INV-01 事务先清后置 `EnvironmentService.cs:109-156,218-241,515-528`；`RequestExecutionService.PrepareAsync` 读取 `GetActiveAsync` 取变量/Cookie/TLS（`RequestExecutionService.cs:34-38,64-75,133`）；`SendAsync` 回写激活环境 `:167-207`；用例 `EnvironmentServiceTests.cs:30-86`、`PrepareRequestTests.cs`、`RequestExecutionServiceTests.cs:11-93` |
| TP-BR-05 | Cookie 罐按环境隔离；仅响应含 Set-Cookie 时写入；发出前按 URL 匹配携带 | ✅ PASS | `RequestExecutionService.cs:68-75`（启用且无手写 Cookie 时按 URL 生成 Cookie 头）、`:176-180`（仅 `response.SetCookies` 非空时合并）；`Utilities/CookieJarCodec.cs`（匹配/过期/secure/hostOnly/domain）；用例 `CookiesTests.cs:8-80`、`RequestExecutionServiceTests.cs:11-93`、`CollectionRunTests.cs:49-109` |
| TP-BR-06 | 集合运行严格按 sort_order 串行；runEnabled 过滤；提取写回供后续；非 2xx/二进制即停且不提取 | ✅ PASS | `CollectionRunService.cs:53-62`（`ListRequestsAsync` 按 `sort_order ASC, id ASC` + `Meta.RunEnabled` 过滤）、`:69-132`（串行 `SendAsync`、`ok && !Binary` 才 `Succeeded`、否则 `Stopped` 并 break）、`:100-105` 传固定 `collection-run`；提取写回在 `RequestExecutionService.cs:182-206`；用例 `CollectionRunTests.cs:49-109`（提取写回后续请求使用）、`:112-149`（401 停止不提取仍合并 Cookie）、`:152-190`（二进制停止/异常停止） |
| TP-BR-07 | `{{var}}` 渲染在请求发出前作用于 URL/Query/Headers/Body；未定义原样保留且结果可辨识 | ✅ PASS | `RequestExecutionService.cs:57-63,80-114`（URL/Headers/Auth/Body/urlencoded/form-data 渲染；Query 由 `QueryBuilder.BuildUrl` 同步 URL 后随 URL 渲染）；`Utilities/VariableRenderer.cs` 未命中原样保留；用例 `VarsTests.cs`、`PrepareRequestTests.cs:8-200`、`RequestExecutionServiceTests.cs` |
| TP-BR-08 | insecure 默认关闭、用户显式开启；开启状态 UI 可见 | ✅ PASS | `AppSettings.cs:4` `Insecure = false`；`SettingsService.cs:47` 仅 `"1"` 为真；两端口与设置面板默认 false（`MainViewModel.Environments.cs:12-27`）；开启后常驻警示条 `MainViewModel.cs:347,379-395` + WinUI `MainWindow.xaml:51-53` / Avalonia `MainWindow.axaml:47-49`；`SettingsTests`/`InitializationAndSettingsTests.cs:43+` 覆盖持久化与警示条 |
| TP-BR-09 | 二进制响应体不进文本渲染管线，仅「另存为」；文本响应按 Content-Type 格式化 | ✅ PASS | `HttpService.cs:284-316`（非文本 `Body=""`、`Binary=true`、原始字节缓存）；`HistoryService.cs:65-67` 二进制存占位文本；UI `ResponseViewModel.cs:188-229,403-415`（二进制不展示文本、不可搜索/提取，仅另存按钮）；WinUI `MainWindow.xaml:570-580` / Avalonia `MainWindow.axaml:462-472`；文本格式化 `ResponseBodyFormatter.PresentBody` + `FormatTests.cs` |
| TP-BR-10 | 历史与集合数据软依赖时间倒序/排序号；删除即物理删除 | ✅ PASS | 历史 `HistoryService.cs:26-30` `ORDER BY id DESC LIMIT`、`:148-154` `DELETE FROM request_history`；集合 `CollectionService.cs:26-30` `ORDER BY id DESC`；请求项 `ListRequestsAsync` `ORDER BY sort_order ASC, id ASC`、`DeleteRequestAsync` `DELETE`、`DeleteAsync` 级联 `DELETE`；无软删/审计字段（`Database.cs:268-313`） |

---

## 5. 文案自然性（ER-04）

| 检查范围 | 方法 | 结果 | 证据 |
|----------|------|------|------|
| 前端 UI 文案（WinUI/Avalonia XAML 文本 + ViewModel toast/对话框/空态/错误/占位符） | 全量中文字面量抽取 + 禁词/符号正则扫描（全角感叹号、emoji、`[🎉✅🚀...]`、System 腔词表）+ 人工通读 | ✅ PASS | `grep -rnE "\uFF01\|emoji ranges" dotnet/Core/src dotnet/Clients/src`（cs/xaml/axaml）→ 0 命中；`操作成功\|成功完成\|太棒\|请确认您\|您是否\|这是一个错误\|Oops\|系统错误` → 0 命中；文案示例：「已取消导入」「启动失败」「正在加载本地数据…」「还没有集合。可新建，或导入 Postman / TinyPost JSON。」「没有匹配的集合或请求。试试更短的关键字。」「清除搜索后再排序」「已复制 cURL」「无法保存原始响应」「二进制响应不会在编辑器中打开，只可保存原始字节。」；确认/取消/危险按钮文案与 PageSpec §9.2 固定文案逐字一致（见 UI-R7）；无「暂存」措辞 |
| 后端用户可见错误消息（`TinyPostException.Message` 与 `ExtractionHit.Error`、`CollectionRunResult.Summary`） | 全量异常消息抽取 + 人工通读 | ✅ PASS（附 W-1 建议） | 绝大多数为中文直白、说清原因/出路（如「请填写请求 URL」「URL 无效」「请求超时」「请填写环境名称」「环境名称已存在：{name}」「至少保留一个环境」「请为「{key}」选择文件」「文件不存在：{path}」「这是 Postman Environment 文件，请导入 Collection」「没有活动环境」「集合里没有请求」）；运行摘要「正在运行「X」」「已跑完「X」」「已停止：{step}（detail）」「已取消「X」」符合契约；无 emoji/感叹号堆叠/空洞夸赞/翻译腔；少量技术术语/底层异常透传项与 D3 默认消息一致，列 W-1 建议优化（非阻塞） |
| 代码注释 / commit / 开发文档 | 不在 ER-04 约束范围 | N/A | — |

---

## 6. 测试覆盖率

| 层级 | 覆盖率 | 达标 | 说明 |
|------|--------|------|------|
| 后端 Service 层 | 未测量 | — | 测试项目未配置覆盖率采集器（`TinyPost.Core.Tests.csproj` 仅 `Microsoft.NET.Test.Sdk`/`xunit`/`xunit.runner.visualstudio`），本次按约束未新增依赖/未运行 coverage；已运行用例 111 个（exitCode=0）覆盖 8 个服务与纯函数工具（CORE-W1 映射） |
| 后端 Controller 层 | N/A | — | 无 Controller/HTTP 端点（进程内 C# 服务接口），等价为服务接口集成测试（见 §2 CORE-R1/GR-03） |
| 前端组件 | 未测量 | — | Clients 27 个 xUnit 用例已随解决方案构建编译通过，但本次未运行（脚本只跑了 desktop 构建），也未配置覆盖率采集 |

> **披露**：覆盖率数值与 Clients xUnit 运行结果本次未验证；不编造数值。若需补测，建议在后续增量阶段运行 `dotnet test dotnet/Clients/TinyPost.Clients.sln` 并配置 coverage 采集。

---

## 7. 前后端接口对齐（AL-001~AL-005，等价 Core ↔ Clients）

| 编号 | 检查项 | 结果 | 证据 |
|------|--------|------|------|
| AL-001 | Controller 路径 vs API 文档 | ✅ PASS（等价：服务接口/方法签名 vs D3 §5） | 脚本对比 `tinypost-client-api.md` 接口声明与 `dotnet/Core/src/TinyPost.Core/Abstractions/I*Service.cs`：8 服务 39 方法（`IHttpService` 3、`IRequestExecutionService` 3、`IEnvironmentService` 9、`ICollectionService` 9、`ICollectionRunService` 1、`IHistoryService` 3、`ISettingsService` 2、`IImportExportService` 9）+ `IFileDialogService` 2 方法全部一致；实现类齐全（`Services/*.cs`、`Http/HttpService.cs`）；`ITinyPostCore` 8 服务属性 + `InitializeAsync` 与 D3 §5.1 `:631-642` 一致（`TinyPostCore.cs:10-38`） |
| AL-002 | 前端 Action 路径 vs Controller 路径 | ✅ PASS（等价：UI 契约 47 Action → Core 方法/工具/端口引用） | 47 Action 引用的 36 个服务方法名在 Core 声明；Clients 直接调用 28 个（含 `ITinyPostCore.InitializeAsync`）；其余 7 个按 UI 契约注明为内部/可选/替代路径：`PrepareAsync`/`AppendAsync`（§4.3 无独立 UI Action，内部由 `SendAsync`/集合运行调用）、`RenderTemplateAsync`（A-38 可选预览）、`GetCookieJarAsync`/`SaveCookieJarAsync`（A-39 可选，Clients 走 `EnvironmentInfo.Cookies` + `SaveAsync(Cookies)`）、`ParseImportJsonAsync`（§4.3 供测试/粘贴文本）、`SaveBytesFileAsync`（§4.3 测试/备用）；`ICollectionService`/`IEnvironmentService` 等主链全部命中；工具类在 Clients 的引用：`QueryBuilder`/`AuthApplier`/`RequestOrder`/`JsonPathEvaluator`/`ContentTypeHelper`/`ResponseBodyFormatter`/`ByteSizeFormatter`/`TextSearch`/`CurlParser`/`CurlBuilder`/`VariableRenderer` 均命中；`XmlFormatter`/`PostmanParser`/`RequestMetaCodec`/`VariablesCodec`/`AppPaths` 为 Core 内部或经 `ResponseBodyFormatter`/`ParseImport`/服务内部调用（与 UI 契约 §3.6/§4.3 注一致）；无契约外 Action（47/47，PageSpec §2 `:33`） |
| AL-003 | DTO 字段 vs 前端 VO 字段 | ✅ PASS | 模型 `Models/*.cs` 字段（位置 record 参数）与 D3 §5.1 DTO 总表 `:672-716` 一致（如 `SavedRequest`/`EnvironmentInfo`/`HistoryEntry`/`SendRequestResult`/`RunStepResult`/`CollectionRunResult`/`ImportApplyResult`/`Portable*` 均在 `dotnet/Core/src/TinyPost.Core/Models/` 有对应文件）；Clients 全量 XAML `{Binding ...}` 根属性 371 个存在于 `App.Shared`/`Models`（脚本核对 missing 0）；ViewModel 直接引用 DTO 字段编译通过（`dotnet build` exitCode=0）；`App.Shared` 未新增持久化字段（UI 契约 §6） |
| AL-004 | 枚举值前后端一致 | ✅ PASS | C# 枚举 13 个定义（`Models/*.cs`）名称/顺序与 D3 §3.4.1 `:182-194` 一致；持久化/线上字面量映射 `Utilities/EnumText.cs:6-120` 与 D3 §3.4.1 一致（`none/bearer/basic/apikey`、`raw/form-data/urlencoded`、`text/file`、`text/json/xml/html/binary`、`postman-v2.1/postman-environment/curl/portable`、运行态六/五/六值）；`Storage/JsonCodec.cs:41-160` 枚举转换器覆盖全部 13 枚举；前端 `Display/EnumLabels.cs` 显示标签引用枚举池（如 成功/客户端错误/服务端错误/失败、待发送/发送中/已完成/失败/已取消、待运行/运行中/已跑完/已停止/已取消、待执行/发送中/成功/已停止/失败/已取消）且无另造枚举值 |
| AL-005 | 错误码前端可识别 | ✅ PASS | 73 个错误码名称与 D3 §3.4.2 `:200-274` 双向差集均为 0（脚本核对：API 73、`ErrorCodes.cs` 73，`In API not code: []`、`In code not API: []`）；`TinyPostException` 含 `Code`/`Message`（`Abstractions/TinyPostException.cs:6-18`）；Clients 统一捕获 `TinyPostException` 展示 `Message`（`ResponseViewModel.cs:282-295`、各 `MainWindow.*.cs` 的 `ShowToast(ex.Message)`），符合 PageSpec 各 Action「→ 提示 Message」；`OperationCanceledException` 单独映射为「已取消」（`MainWindow.Execution.cs:49-52`、`ResponseViewModel.cs:297-301`）；未按 `ex.Code` 分支（UI 契约 §3.2 仅示例性提及），无功能影响 |

---

## 8. 本次实测命令与输出（可复现检查）

> 本次门控为静态扫描 + 脚本已运行的构建/测试结果；未在会话内重新跑全量构建/测试套件（按任务约束）；以下 grep/脚本命令均在本次会话内执行。

| 检查 | 命令/方法 | 输出摘要 |
|------|-----------|----------|
| 构建/测试（脚本给定） | `dotnet build dotnet/Core/TinyPost.Core.sln --nologo && dotnet test dotnet/Core/TinyPost.Core.sln --nologo --no-build`；`dotnet build dotnet/Clients/TinyPost.Clients.sln --nologo` | 均 exitCode=0（结果由 ask 提供） |
| CORE-R5 遥测/红线 | `grep -rniE "telemetry\|sentry\|analytics\|appcenter\|update.*check" dotnet/Core/src` | 0 命中 |
| CORE-R6 UI 框架 | `grep -rnE "WinUI\|Avalonia\|System\.Windows\|Electron" dotnet/Core/src` | 0 命中 |
| CORE-R10 阻塞调用 | `grep -rnE "\.Result\b\|\.Wait\(\|GetAwaiter\|Task\.Run" dotnet/Core/src` | 0 命中 |
| CORE-W3/UI-R6 占位 | `grep -rnE "TODO\|NotImplementedException\|NotSupportedException\|待实现\|占位"`（Core/Clients，排除 bin/obj） | Core 仅 `ContentTypeHelper.cs:74` 注释；Clients 仅两端 `Converters.cs` `ConvertBack` 常规抛 `NotSupportedException` |
| UI-R3 边界 | `grep -rnE "SqliteConnection\|new HttpClient\|HttpClient\(" dotnet/Clients/src`（排除 bin/obj）；`grep -rn "Microsoft.Data.Sqlite" dotnet/Clients/src` | 0 命中；0 命中 |
| UI-R4 离线红线 | `grep -rniE "WebView\|cdn\.\|telemetry\|sentry\|analytics" dotnet/Clients/src`；`grep -rnoE "https?://..."` | 0 命中；仅 xmlns 与 `127.0.0.1:8080` 默认变量数据值 |
| UI-R8 平台隔离 | `grep -rnE "Avalonia" dotnet/Clients/src/TinyPost.WinUI`；`grep -rnE "Microsoft\.UI\.Xaml\|Windows\.UI" dotnet/Clients/src/TinyPost.Avalonia`；App.Shared 平台引用 | 均 0 命中 |
| 资源/缓存注入面 | `grep -rnE "Console\.\|Debug\.\|Trace\.\|ILogger\|Debugger\." dotnet/Core/src dotnet/Clients/src`（排除 bin/obj） | 源码 0 命中 |
| 错误码对齐 | Python 抽取 D3 §3.4.2 `TP_*` 与 `ErrorCodes.cs` | API 73、Code 73；双向差集 0 |
| 错误码常量使用 | Python 扫描 Core src `ErrorCodes.\w+` 引用 | 未引用常量 4 个：`DbNotInitialized`、`JsonPathInvalidJson`、`JsonPathVariableRequired`、`JsonPathExpressionRequired`（见 W-4） |
| 接口方法对齐 | Python 解析 D3 `public interface I*Service` 方法名 vs `Abstractions/I*Service.cs` | 8 接口 39 方法一致；`Cancel` 为同步 `bool Cancel(...)`（API 同） |
| 服务方法 Clients 引用 | Python 在 `Clients/src/**/*.cs` 检索 36 服务方法名 | 28 个直接调用；7 个按 UI 契约注明为内部/可选/替代路径（`PrepareAsync`、`AppendAsync`、`RenderTemplateAsync`、`GetCookieJarAsync`、`SaveCookieJarAsync`、`ParseImportJsonAsync`、`SaveBytesFileAsync`；见 AL-002） |
| XAML 绑定属性存在性 | Python 抽取两端 XAML/AXAML 全部 `{Binding ...}` 根名与 `App.Shared`+`Models` 公共属性集合对比 | 371 个属性；`binding roots not found as public property: {}`（缺失 0） |
| 双端命令绑定对比 | `grep -oE 'Command="{Binding [A-Za-z.]+'`（WinUI vs Avalonia） | WinUI 39 个、Avalonia 46 个；差异全部为 WinUI 的 ContentDialog 按钮事件处理（`MainWindow.xaml.cs:262-320`）与 Avalonia 的模态面板命令绑定，语义等价 |
| 确认文案一致性 | Python 将 PageSpec §9.2 5 条确认文案与代码字符串比对 | 5/5 文案逐字一致（`True True` ×5） |
| 文案禁词/符号 | `grep -rnE "！\|emoji ranges\|操作成功\|太棒\|请确认您\|您是否\|系统错误"`（Core/Clients 源码） | 0 命中 |
| 测试用例数量 | `grep -rhE "\[Fact\|\[Theory\|\[InlineData"` Core/Clients tests；`Skip` 扫描 | Core 111 个 `[Fact]`（64+47），26 个测试类；Clients 27 个 `[Fact]`，6 个测试类；Skip 0 |
| SQLite RID 资产 | 检索 `dotnet/Core/src/TinyPost.Core/obj/project.assets.json` | 命中 `runtimes/linux-arm64/native/libe_sqlite3.so`（:79）、`runtimes/linux-x64/native/libe_sqlite3.so`（:123）、`runtimes/win-x64/native/e_sqlite3.dll`（:151） |
| 依赖清单 | `cat` 各 `.csproj` | Core 仅 `Microsoft.Data.Sqlite 8.0.*`；App.Shared `CommunityToolkit.Mvvm 8.4.2` + Core 项目引用；WinUI `Microsoft.WindowsAppSDK`/`Microsoft.Windows.SDK.BuildTools` + App.Shared；Avalonia `Avalonia`/`Avalonia.Desktop`/`Avalonia.Themes.Fluent` 11.2.7 + App.Shared |

---

## 9. 不通过项

无。CORE-R1~R10、UI-R1~UI-R9、TP-BR-01~03 全部通过；无 CRITICAL 违规、无阻断项。

---

## 10. 建议项（WARN，非阻塞）

| # | 位置 | 问题 | 建议 | 影响判定 |
|---|------|------|------|----------|
| W-1 | `dotnet/Core/src/TinyPost.Core/Services/CollectionService.cs:427`；`Storage/Database.cs:29,177`；`Http/HttpService.cs:212,220,270,278`；`Services/ImportExportService.cs:435`；`Utilities/MultipartBuilder.cs` | 部分用户可见错误消息含开发者术语或透传底层异常英文文本（「orderedIds 与集合内请求项不一致」「核心库未初始化，请先调用 InitializeAsync」「multipart boundary 与内容冲突」「请求失败: {ex.Message}」「恢复失败：{ex.Message}」）。这些文案与 D3 §3.4.2 默认模板/`TP_IMPORT_*` 沿用 v0.2.0 消息一致，非实现偏离契约；但按 ER-04/CORE-W2「用户视角、不暴露系统术语」仍有打磨空间 | 在保持错误码不变前提下把默认消息改为用户可读原因+出路（如「请求项顺序已变化，请刷新后重试」「本地数据库尚未就绪」「文件构造失败，请重试」），并对 `ex.Message` 做中文归类或仅在内部调试字段保留；同步更新 `tinypost-client-api.md` §3.4.2 默认消息列 | 非阻塞；CORE-W2 属 WARNING，文案整体自然性通过 |
| W-2 | `dotnet/Clients/src/TinyPost.WinUI/App.xaml:17,41,20,44,22,46`；`dotnet/Clients/src/TinyPost.Avalonia/App.axaml:15,34` | UI-W1：存在未使用资源——两端 `AppTextBrush` 已定义但全仓未引用；WinUI `AppAccentStrongBrush`、`AppAccentBorderBrush` 亦无引用；文本前景依赖 Fluent 默认前景而非墨水与纸文字令牌；且本次未做运行态截图/手工视觉走查（无运行环境） | 清理未引用资源，或在主窗口根节点显式应用 `AppTextBrush`/令牌级前景；若有条件在双端运行态做一次截图/手工走查确认明暗主题、对比度与控件外观一致 | 非阻塞；UI-W1 属 WARNING |
| W-3 | `dotnet/Clients/src/TinyPost.WinUI/MainWindow.xaml:82,106,154`；`dotnet/Clients/src/TinyPost.Avalonia/MainWindow.axaml:70,89,131`；`dotnet/Core/src/TinyPost.Core/Services/CollectionService.cs:19-30`（及 Environment/Settings/History 读服务） | UI-W3：集合/请求项/历史列表两端均为非虚拟化 `ItemsControl`（历史受 50 条上限约束，但请求项/集合无分页/虚拟化）；Core 服务方法在 `async` 方法内先同步执行 `_db.Read`（短连接同步 SQLite 查询），大数据量下会占用 UI 调用线程 | 数据量增长时换用虚拟化列表（WinUI `ListView` / Avalonia `VirtualizingStackPanel`）或分页；将 `_db.Read` 放入 `Task.Run` 或异步 SQLite API，避免 UI 线程同步 I/O | 非阻塞；UI-W3 属 WARNING；当前数据规模可接受 |
| W-4 | `dotnet/Core/src/TinyPost.Core/Abstractions/ErrorCodes.cs:8,50-55`；`Storage/Database.cs:25-31`；`tinypost-client-api.md:204,843,912-913` | GR-05 边界口径：`TP_DB_NOT_INITIALIZED` 在错误码表定义且 D3 §3.4.2/§5.9 将备份/恢复列表为抛出方，但实现中所有未初始化服务调用统一由 `_db.EnsureInitialized()` 抛 `TP_CORE_NOT_INITIALIZED`（`TP_DB_NOT_INITIALIZED` 无任何抛出路径）；D3 §5.1 全局规则与 §3.4.2/§5.9 个别描述本身不一致。另有 4 个错误码常量未被直接引用：`JsonPathInvalidJson`/`JsonPathVariableRequired`/`JsonPathExpressionRequired`（JSONPath 按契约 §5.10.2 以 `ExtractionHit.Error` 文本返回默认消息，不抛出）与 `DbNotInitialized` | 明确未初始化错误码的唯一口径：要么 D3 标注「未初始化统一 `TP_CORE_NOT_INITIALIZED`（§5.1 优先）」并在备份/恢复错误码列删去 `TP_DB_NOT_INITIALIZED`，要么在存储层选择抛出 `TP_DB_NOT_INITIALIZED`；对未引用常量补测试断言或注明保留原因，避免后续误判 | 非阻塞；错误码名称 73/73 对齐、运行时落点与 §5.1 一致 |
| W-5 | `dotnet/Clients/src/TinyPost.Avalonia/MainWindow.axaml.cs:93-119`；`MainWindow.axaml:621-629`；`App.axaml:55-94`；对比 `tinypost-client.md:457` | 可达性细节：Avalonia `FocusActiveModal` 仅聚焦首个 TextBox，P-05 确认对话框无 TextBox，因此未实现 PageSpec §9.3「打开时焦点默认落在取消按钮（危险确认）」（WinUI 通过 `ConfirmDialog DefaultButton="Close"`、`MainWindow.xaml.cs:225-230` 对齐）；Avalonia 未显式覆盖焦点环为 2px 强调色令牌（依赖 `FluentTheme` 默认焦点视觉；WinUI 已显式设置 `FocusVisualPrimaryBrush`） | Avalonia 打开 ConfirmPanel 时聚焦取消按钮并在关闭后归还焦点；如需严格对齐 `03-ui-conventions.md:23` 可补充 `:focus-visible` 样式/焦点装饰器使用 accent 令牌；双端运行态确认焦点环可见 | 非阻塞；UI-R2/UI-R5 规则项通过，属 PageSpec 交互细节增强建议 |

---

## 11. 总结

**判定**：WARN

- 引擎机制 GR-01~GR-06：通过 6/6；ER-04 文案自然性通过（附 W-1 建议）。
- 后端规则 CORE-R1~R10（CRITICAL）：通过 10/10；CORE-W1 通过、CORE-W2 记 W-1、CORE-W3 通过。
- 前端规则 UI-R1~UI-R9（CRITICAL）：通过 9/9；UI-W1 记 W-2、UI-W2 通过、UI-W3 记 W-3。
- 业务规则 TP-BR-01~10：通过 10/10（TP-BR-01/02/03 CRITICAL 全过）。
- 前后端接口对齐 AL-001~AL-005（等价 Core ↔ Clients）：通过 5/5（附 W-4 建议）。
- 通过项合计：CRITICAL 项 28 项（CORE 10 + UI 9 + TP-BR-01~03 3 + GR-01~06 6）全部通过；业务语义规则 TP-BR-04~10 通过 7/7；CRITICAL 违规 **0** 项；WARN **5** 项（W-1~W-5，非阻塞）。
- 披露（不阻塞）：① 测试覆盖率未配置采集工具，数值未测量；② Clients 27 个 xUnit 用例仅编译通过、本次未运行（脚本仅跑 desktop 构建）；③ Linux/麒麟运行态未在本次环境验证（仅静态核对 RID 资产与平台无关代码）；④ UI 运行态视觉/手工走查未执行（仅静态核对 XAML/样式/绑定）。
- 状态索引：`profiles/tinypost/workspace/INDEX.md` 已更新 `modules[tinypost-client].stages.validation` → complete、`gates.gate2` → pass（note 记 WARN 与报告路径）、pipeline 新增 `gate2-tinypost-client` 条目。
- 结论：可交付（记 WARN 附 5 项非阻塞建议，待用户确认后继续；确认记录写入本报告）。
