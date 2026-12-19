# TinyPost 客户端共享核心库契约设计（D3 API 设计文档）

| 属性 | 值 |
|------|-----|
| 版本 | v1.0 |
| 状态 | 稳定 |
| 最后更新 | 2026-12-19 |
| 覆盖模块 | tinypost-client |
| 接口形态 | 共享 .NET 核心库 `TinyPost.Core` 的公开 C# 进程内 API（非 HTTP REST、非 Electron IPC） |
| 契约规约 | 激活栈 dotnet-core：`core-specs/01-contract.md`、`core-specs/02-architecture.md` |
| 输入 | [prd-tinypost-client.md](../prd/prd-tinypost-client.md) v1.0、[domain-model.md](../prd/domain-model.md) v1.0、[04-business-enum.md](../../01-solution/common-spec/04-business-enum.md)、[03-common-enums.md](../../01-solution/common-spec/03-common-enums.md)、v0.2.0 行为 oracle（`src/main/db.ts`、`src/main/http.ts`、`src/shared/*.ts`、`src/renderer/src/lib/*.ts`） |
| 配套契约 | [tinypost-client-ui-contract.md](tinypost-client-ui-contract.md)（双端页面调用契约与平台端口） |

> 本文档按栈规约 `core-specs/01-contract.md` §2 的章节模板组织：1 模块设计概述 → 2 跨聚合根设计 → 3 应用/基础设施层设计 → 4 领域对象与数据模型 → 5 接口清单（按服务分组） → 6 变更摘要（changelog 节）；附录 A 为 D3 Step 6 全局自检结果。

## 1. 模块设计概述

### 1.1 业务背景及目标

- **解决的业务问题**：内网/信创环境缺少可离线使用、数据不出本机的 API 调试工具；现有 Electron 单体客户端（`tinypost` v0.2.0）需拆分为 Windows 原生（WinUI 3）与 Linux 原生（Avalonia UI 11）双端客户端并替换退役，且必须直读旧库、保持便携备份格式互通。
- **服务的用户角色**：单一用户类型 `API 调试者`（内网/信创环境的开发、联调人员；本地单机、无多角色与权限体系）。
- **产生的业务价值**：双端进程内引用同一共享 .NET 核心库 `TinyPost.Core`，把变量渲染、JSONPath 提取、Cookie 罐、导入导出、便携备份、SQLite 访问与 HTTP 传输契约收敛为单一实现，保证 Windows x64、银河麒麟桌面 V10 SP3 arm64、通用 Linux x64 三平台行为等价（TP-BR-03），并保持 v0.2.0 数据与便携备份双向兼容。

### 1.2 边界说明

| 边界 | 内容 |
|------|------|
| 做什么 | 定义 `TinyPost.Core` 公开 C# 服务接口（`I*Service`）、方法签名（含异步与 `CancellationToken`）、DTO/record、枚举引用、错误模型与错误码表、事务/并发语义；定义 SQLite 5 表 schema 与 JSON 列结构、便携备份 JSON 格式、默认数据路径；覆盖 v0.2.0 全部 27 个 IPC 通道与渲染层纯函数对应的操作；给出双端 UI 调用服务方法的映射契约（配套文档）。 |
| 不做什么 | 不定义页面布局/控件/交互（D4 PageSpec 与 [tinypost-client-ui-contract.md](tinypost-client-ui-contract.md)）；不定义与外部目标系统之间的 HTTP 协议细节（被调试对象）；不定义系统文件对话框 UI 实现（由双端壳实现 `IFileDialogService`）；不涉及打包、部署与工程骨架；不提供 HTTP REST/JSON 包络或 Electron IPC 通道形态；不引入遥测、云同步、在线更新。 |

### 1.3 设计决策

| # | 决策点 | 选择 | 理由 |
|---|--------|------|------|
| 1 | 接口形态 | C# 进程内服务接口 + DTO/record + 静态纯函数工具（无 HTTP、无 `Result<T>` 包络） | 单机桌面工具无后端服务；双端引用同一库即可保证行为等价（核心栈规约 §1、TP-BR-03） |
| 2 | 分层 | `Models` / `Abstractions` / `Services` / `Storage` / `Http` / `ImportExport` / `Utilities` | 栈规约命名空间约定；业务逻辑集中 Core，便于 xUnit 单测 |
| 3 | 数据访问 | Microsoft.Data.Sqlite；短连接打开 `tinypost.db`；写操作事务化、写事务串行 | 兼容 v0.2.0 5 表 schema；三平台 RID 资产齐备（TP-BR-03 解禁原生依赖）；避免写冲突 |
| 4 | 执行编排位置 | 单请求发送（`IRequestExecutionService.SendAsync`）与集合运行（`ICollectionRunService.RunAsync`）编排下沉 Core，UI 只提供输入与呈现 | 双端共享同一「渲染→发送→历史→Cookie/提取回写」语义，避免两端复制逻辑（UI-R3） |
| 5 | 文件对话框/平台端口 | Core 不打开任何系统对话框；`IFileDialogService` 由双端壳实现并注入，Core 只接受路径或流 | 平台无关；鸿沟收敛在壳层（desktop-specs 02 §2、核心栈规约 §5） |
| 6 | 取消与并发 | 服务接口异步 `Task`/`ValueTask` + `CancellationToken`；HTTP 按 `requestId` 注册/取消；同 requestId 再发送取消旧请求；集合运行用户中止返回 Cancelled 结果 | 对齐 v0.2.0 `http:cancel` 与集合运行中止保留已完成步语义；`OperationCanceledException` 区分取消与失败 |
| 7 | 错误模型 | 业务错误统一 `TinyPostException(Code, Message)`；错误码 `TP_<AREA>_<CODE>` 全局唯一表（§3.4.2）；用户可见中文文案 | 栈规约 §5；错误码唯一可测可审计；不暴露堆栈/口令 |
| 8 | 数据兼容 | 5 表列名/类型/默认值、JSON 列 camelCase 结构、`tinypost.db` 默认路径、`PORTABLE_VERSION=1` 与 v0.2.0 完全一致；仅允许增量补列（等价 `ensureColumn`） | 栈规约 §4 强制项；旧库直读、旧备份可恢复、新备份旧版可恢复 |
| 9 | 混合模式声明 | **全自管（SELF_MANAGED）**：单机本地工具无外部系统同步数据，混合模式退化为纯自管；无托管数据、无 MQ 消费、无工作流回调 | 产品形态（TP-BR-01 无云同步）；CH1-005 本地化声明 |
| 10 | 权限模型 | 单用户全功能，无角色矩阵、无权限守卫、无数据权限过滤；用户类型统一 `API 调试者` | 单机单用户产品形态；CH3-010~012 本地化豁免 |
| 11 | 序列化 | camelCase、省略 null 可选字段、枚举按 v0.2.0 字符串字面量持久化（`none`/`bearer`/`basic`/`apikey`、`raw`/`form-data`/`urlencoded`、`GET` 等） | 与 `src/shared/types.ts`、`src/main/db.ts`、`src/shared/portable.ts` 一致；未知字段忽略、缺失字段默认值一致 |

### 1.4 领域对象总览

> 角色标注与 [domain-model.md](../prd/domain-model.md) v1.0 一致（聚合根 / 域内对象 / 子流程 / 过程数据）。

| 对象 | 角色 | 说明 / 表 |
|------|------|----------|
| Collection 集合 | 聚合根 | 请求项有序容器；`collections` 表 |
| SavedRequest 请求项 | 域内对象（实体，G1 分区实体） | 持久化请求定义 + `collection_id` + `sort_order` + `meta`；`saved_requests` 表 |
| AuthConfig 认证配置 | 值对象 | 内嵌请求项/历史的 `auth` JSON 列；AuthType 枚举池 |
| HeaderItem / QueryItem / FormField / UrlEncodedField 请求要素 | 值对象 | `headers`/`query` JSON 列与 `meta.formFields`/`meta.urlencodedFields` |
| ExtractRule 提取规则 | 值对象 | 嵌入 `meta.extractors`；JSONPath→变量 |
| Environment 环境 | 聚合根 | `variables` + `tls` + `cookies` + `is_active`；`environments` 表；全局唯一激活 |
| VariableItem 变量 | 值对象 | `variables` JSON 数组 |
| CookieJar Cookie罐 | 域内对象（实体，1:1 环境） | `cookies` JSON 列（`enabled` + `items[]`）；按环境隔离 |
| StoredCookie Cookie条目 | 值对象 | Cookie 罐内条目（name/value/domain/path/expires/secure/hostOnly） |
| TlsConfig TLS 配置 | 值对象 | `tls` JSON 列（certPath/keyPath/caPath）；口令仅会话内存 |
| HistoryEntry 历史条目 | 聚合根 | 请求/响应完整快照，不可变仅插入；`request_history` 表 |
| AppSettings 应用设置 | 域内对象（实体，全局单例） | `settings` 表 KV（timeoutMs/insecure/followRedirects） |
| RequestExecution 请求执行 | 子流程 | 单请求渲染→发送→历史→Cookie/提取回写；不持久化（§4.3.1） |
| CollectionRun 集合运行 | 子流程 | 集合内请求项串行回放；不持久化（§4.3.2） |
| 过程数据 P1~P7 | 过程数据 | 见 §4.3.6（查询条件/展示/UI 状态/请求响应结构/集成载荷/平台托管/计算中间值） |

### 1.5 上下文映射

| 本方上下文 | 对方上下文 | 关系 | 集成方式 / 说明 |
|-----------|-----------|------|----------------|
| `TinyPost.Core`（本契约） | `TinyPost.App.Shared` + WinUI 3 / Avalonia 客户端 | 上游/下游（下游遵奉本契约，进程内调用） | 双端只经 Core 公开服务接口与 DTO 访问数据与 HTTP；不直接读写 SQLite、不自行发 HTTP、不复制核心逻辑 |
| `TinyPost.Core` | 外部目标 HTTP/HTTPS 系统 | 单向出站，防腐层（ACL） | `IHttpService` 传输引擎；请求/响应载荷为过程数据（P4），外部协议模型不进入领域模型；唯一网络访问来源（TP-BR-01） |
| `TinyPost.Core` | 外部工具格式（Postman Collection v2.1 / Postman Environment / cURL / TinyPost 便携 JSON / SQLite 备份） | 防腐层（ACL） | `IImportExportService`、`PostmanParser`、`CurlParser`、`CurlBuilder` 翻译为领域对象/文本；格式不进入持久化模型 |
| `TinyPost.Core` | 操作系统平台能力（文件对话框/剪贴板/主题） | 端口-适配器（接口由 Core/App.Shared 定义、双端壳实现注入） | `IFileDialogService`：只返回路径或 null（取消），Core 只读写路径/流；剪贴板 `IClipboardService` 在 App.Shared 平台端口定义（见 UI 契约） |
| `TinyPost.Core` | 本地 SQLite 文件 `tinypost.db` | 自有持久化存储 | Microsoft.Data.Sqlite；5 表兼容 schema；事务写；默认路径见 §3.4.4 |
| `TinyPost.Core` | 遥测/云/更新服务 | 无 | 不定义、不连接、不实现（TP-BR-01） |

## 2. 跨聚合根设计

### 2.1 聚合根关系图

```
Collection（集合聚合根）
  │ 1:N（删除级联，sort_order 0..n-1）
  ▼
SavedRequest（请求项，域内实体）
  ├── AuthConfig / HeaderItem[] / QueryItem[] / FormField[] / UrlEncodedField[]
  └── ExtractRule[]（meta.extractors）、RunEnabledFlag（meta.runEnabled）

Environment（环境聚合根，全局唯一激活）
  ├── VariableItem[]（1:N）
  ├── CookieJar（1:1，域内实体）── StoredCookie[]（1:N 值对象）
  └── TlsConfig（1:1 值对象）

RequestExecution（子流程，不持久化）
  ├─读─▶ Environment（变量/Cookie/TLS）+ AppSettings（timeout/insecure/followRedirects）
  ├─写─▶ HistoryEntry（新聚合根，不可变）
  └─写─▶ Environment.variables（提取回写）/ Environment.cookies（Set-Cookie 合并）

CollectionRun（子流程，不持久化）
  ├─读─▶ Collection + SavedRequest[]（sort_order / runEnabled / extractors）
  ├─逐步调用─▶ RequestExecution（每步复用单请求执行能力）
  └─写─▶ HistoryEntry[]（每步响应）/ Environment（提取与 Cookie 回写）

HistoryEntry（历史条目聚合根，独立、不可变，仅追加）
```

### 2.2 跨聚合根不变量

| # | 不变量 | 保证机制（服务方法） |
|---|--------|---------------------|
| INV-01 | 全局至多一个 `Environment.is_active = 1` | `IEnvironmentService.SetActiveAsync` / `SaveAsync(MakeActive=true)` 事务内先清后置 |
| INV-02 | 同一集合内 `sort_order` 无重复且连续（0..n-1，重排原子） | `ICollectionService.ReorderRequestsAsync` / `SaveRequestAsync(InsertAfterId)` 单事务批量更新 |
| INV-03 | `HistoryEntry` 创建后任何字段不可变 | `IHistoryService.AppendAsync` 仅 INSERT；无 UPDATE/DELETE（清空为整表删除）接口 |
| INV-04 | 删除集合级联删除其请求项，不残留孤儿 | `ICollectionService.DeleteAsync` 单事务先删 `saved_requests` 再删 `collections` |
| INV-05 | `runEnabled` / 提取规则只存在于请求项 `meta`，运行时只读 | `SaveRequestAsync` 是请求项 meta 唯一写入口；运行时只读取快照 |
| INV-06 | 至少保留一个环境；删除后若存在剩余环境必有且仅有一个激活环境 | `IEnvironmentService.DeleteAsync` 守卫（`TP_ENV_LAST_GUARD`）+ 自动激活剩余第一个 |
| INV-07 | 环境名称唯一（`environments.name UNIQUE`） | `SaveAsync` 事务内唯一性校验（`TP_ENV_NAME_DUPLICATE`） |

### 2.3 跨聚合根编排

| 编排 | 流程 | 一致性 / 事务 |
|------|------|-------------|
| 单请求发送 `RequestExecution` | ① 读激活 Environment + AppSettings → ② 纯函数渲染/准备 → ③ `IHttpService.SendAsync` 发送 → ④ 收到任意 HTTP 响应：`IHistoryService.AppendAsync` 写历史快照 → ⑤ 合并 Set-Cookie 到激活 Environment.cookies 并持久化（若 `jar.Enabled`）→ ⑥ 仅当 2xx 且非二进制：按 `meta.extractors` 提取并写回 Environment.variables 并持久化 | 顺序执行；历史 INSERT 单语句；环境 variables+cookies 更新为单事务（失败回滚环境，已写历史保留）；取消/失败不写历史、不改环境 |
| 集合运行 `CollectionRun` | 读 `ICollectionService.ListRequestsAsync(collectionId)` 按 `sort_order` → 过滤 `meta.runEnabled` → 逐项构造 `RequestDefinition` 调用 `IRequestExecutionService.SendAsync(requestId="collection-run")` → 每步 `proceed = 200≤status<300 && !binary`；`proceed=false` 或步骤异常则停止后续 | 每步经 `SendAsync` 独立事务（历史 + 环境持久化）；运行本身不持久化；中止保留已完成步骤、历史与已回写变量 |
| 导入（Postman/便携 JSON） | `ParseImport*`（纯解析校验）→ `ApplyImportAsync` 逐实体落库：集合 → 请求项（`SaveRequestAsync`）→ 可选环境（`SaveAsync`，重名自动加时间戳后缀）→ 可选设置（`SaveAsync`） | 非整批原子：逐实体各自事务，失败保留已导入部分并抛错（对应 PRD 5.6）；便携备份合并落库前由 UI 执行二次确认 |
| 便携 JSON 导出 | 读 Collection / 请求项（排序）或环境编辑器 DTO → 序列化 `PORTABLE_VERSION=1` JSON 文本 → UI 保存文件 | 只读快照；无事务 |
| 整库备份 / 恢复 | 备份：落盘当前库 → 复制 `tinypost.db` 到目标路径。恢复：校验文件 → 复制当前库为 `<db>.before-restore` → 替换 → 重新打开并迁移 → 成功删安全备份；失败回滚安全备份并重开旧库 | 文件级原子：失败回滚保持原库可用；恢复后需由 UI 重新加载数据与清空内存口令 |
| 环境写操作 | 新建/编辑（含 makeActive）、激活切换、删除、Cookie 罐保存 | 各自单事务；INV-01 / INV-04 / INV-06 / INV-07 在事务内保证 |

## 3. 应用/基础设施层设计

### 3.1 接口规范

| 项 | 规范 |
|----|------|
| 命名空间 | `TinyPost.Core`（`ITinyPostCore` / `TinyPostCoreFactory` / `TinyPostCoreOptions`）；`TinyPost.Core.Models`（DTO/record/枚举/纯函数辅助 record）；`TinyPost.Core.Abstractions`（服务接口、`TinyPostException`、`ErrorCodes`、`IFileDialogService`）；`TinyPost.Core.Services`（服务实现）；`TinyPost.Core.Storage`（SQLite 连接/迁移/仓储实现，internal）；`TinyPost.Core.Http`（传输实现，internal + 公共 `IHttpService` 实现）；`TinyPost.Core.ImportExport`（解析/序列化/备份实现）；`TinyPost.Core.Utilities`（纯函数静态类） |
| 服务接口 | `I*Service` 接口定义在 `TinyPost.Core.Abstractions`，由 `TinyPostCoreFactory.Create(...)` 返回的 `ITinyPostCore` 暴露：`Http` / `Requests` / `Environments` / `Collections` / `CollectionRuns` / `History` / `Settings` / `ImportExport` |
| 调用形态 | C# 进程内方法调用；**禁止**写成 HTTP 路径/JSON 包络（无 `POST /xxx`、无 `Result<T>` 包装）；DTO 为强类型 `record`/`class` |
| 异步约定 | 服务接口默认异步：`Task` / `Task<T>` / `ValueTask`，末尾参数 `CancellationToken cancellationToken = default`；不得使用 `.Result`/`.Wait()` 阻塞；纯函数工具为同步方法 |
| 错误模型 | 业务错误统一抛出 `TinyPostException`（`Code: string` 取 §3.4.2 错误码表、`Message: string` 中文用户可读、`InnerException?: Exception` 仅内部调试）；调用方捕获后直接展示 `Message`，禁止展示堆栈；错误消息不得包含 token/密码/Cookie/证书口令（TP-BR-02） |
| 取消语义 | `OperationCanceledException` 表示调用方取消或 `IHttpService.Cancel` 触发的取消；取消不写历史、不改环境；**唯一例外**：`ICollectionRunService.RunAsync` 用户中止时按业务结果处理——返回 `CollectionRunResult(Status=Cancelled)`，不抛异常（保留已完成 steps 与已回写变量） |
| 对话框取消 | 不是错误：`IFileDialogService.OpenFileAsync/SaveFileAsync` 返回 `null`；`SaveBinaryResponseAsync` 无缓存字节返回 `false`；调用方以提示/空态处理 |
| 用户类型标注 | 单一用户类型 `API 调试者`；全部服务方法可用（单用户全功能，无权限分层）；不设逐方法权限标注 |
| 单次调用约束 | 一次服务方法的业务错误以一个 `TinyPostException.Code` 为主；批量导入/集合运行的内部步骤错误记入结果对象（`RunStepResult.Error` / `ImportApplyResult` 抛出首个失败） |
| 初始化前置 | 调用任一服务方法前必须先 `await core.InitializeAsync()`；否则抛 `TP_CORE_NOT_INITIALIZED`；`InitializeAsync` 幂等 |
| 线程安全 | 服务实现线程安全（可跨线程调用）；不依赖 UI 调度器，不捕获 UI 上下文；进度经 `IProgress<T>`/回调回传；SQLite 写事务串行（`SemaphoreSlim`/单连接锁），事务体内不 `await`、不发 HTTP |

### 3.2 依赖与约束

| 依赖方 | 被依赖方 | 依赖内容 / 约束 |
|--------|---------|----------------|
| `TinyPost.WinUI` / `TinyPost.Avalonia` | `TinyPost.App.Shared` → `TinyPost.Core` | 仅引用公开服务接口与 DTO/工具；不得直接使用 `Microsoft.Data.Sqlite`、不得 `new HttpClient`、不得复制核心业务逻辑（UI-R3） |
| `TinyPost.App.Shared` | `TinyPost.Core` 公开接口 + 平台端口 | ViewModel/命令编排；错误统一捕获 `TinyPostException` / `OperationCanceledException`；平台壳实现并注入 `IFileDialogService`、`IClipboardService`（见 UI 契约） |
| `TinyPost.Core` | BCL（`System.Net.Http`、`System.Text.Json`、`System.Security.Cryptography`、`System.IO` 等） | 允许；三平台可用 |
| `TinyPost.Core` | `Microsoft.Data.Sqlite`（SQLitePCLRaw bundle 含 `win-x64` / `linux-arm64` / `linux-x64` 资产） | 唯一第三方运行时依赖；安全/权限红线 CORE-R6/R7 |
| `TinyPost.Core` | 外部目标系统 HTTP(S) | 仅通过 `IHttpService` 发起用户显式请求；无其他网络访问（TP-BR-01） |
| 禁止 | WinUI 3 / Avalonia / WPF / WinForms / Electron / 遥测/云 SDK / 仅 Windows 或仅 x64 原生库 | CORE-R5/R6/R7；Core 不出现 `System.Windows` 命名空间，不使用 `dynamic`/`unsafe`/`.Result`/`.Wait()` |
| 平台条件 | 仅 `AppPaths` 使用 `OperatingSystem.IsWindows()` 区分默认路径；其余保持平台无关 | 核心库不得散落 `#if WINDOWS` |
| 工程约束 | 解决方案布局按 `core-specs/02-architecture.md`：`dotnet/Core/TinyPost.Core.sln`（`src/TinyPost.Core`、`tests/TinyPost.Core.Tests`） | 不把 UI 代码放进 Core 解决方案；旧 Electron/TS 代码只作行为 oracle 只读参考 |

### 3.3 权限模型

| 项 | 说明 |
|----|------|
| 角色定义 | 单一角色：`API 调试者`（本地单机用户），职责=全部功能操作者 |
| 操作权限矩阵 | 全部服务方法：`API 调试者` 允许（全功能，无权限分层；无权限拒绝分支，故无权限拒绝错误码） |
| 数据权限规则 | 本机全部数据属于本地用户；无部门/租户/数据范围过滤 |
| 权限守卫 | 无（单用户豁免）；安全边界为：Core 不引用 UI、UI 只经 Core 接口、不写日志/外泄敏感数据（TP-BR-02） |
| 用户类型标注 | 下文 §5 每个服务/方法均属于用户类型 `API 调试者`，不再逐条标注 |

### 3.4 公共规范

#### 3.4.1 枚举引用清单

> 所有枚举**引用枚举池，不内联重定义**；`03-common-enums.md` 为公共枚举池，`04-business-enum.md` 为业务枚举池。C# 枚举定义于 `TinyPost.Core.Models`（JSON/持久化字符串字面量见「持久化/线上值」列）。

| 枚举 | 来源池 | C# 枚举（Models） | 持久化 / 线上值 | 使用方 |
|------|--------|------------------|----------------|--------|
| HttpMethod | `03-common-enums.md` | `HttpMethod { GET, POST, PUT, PATCH, DELETE, HEAD, OPTIONS }` | 大写字符串 `GET`/`POST`/`PUT`/`PATCH`/`DELETE`/`HEAD`/`OPTIONS` | RequestDefinition / SavedRequest / HistoryEntry / CurlParser / PostmanParser / CollectionService |
| AuthType | `03-common-enums.md` | `AuthType { None, Bearer, Basic, ApiKey }` | `none` / `bearer` / `basic` / `apikey` | AuthConfig（auth JSON 列）、AuthApplier、PostmanParser |
| BodyMode | `03-common-enums.md` | `BodyMode { Raw, FormData, UrlEncoded }` | `raw` / `form-data` / `urlencoded` | RequestMeta、PortableRequest、RequestPreparation |
| FormFieldType | `03-common-enums.md` | `FormFieldType { Text, File }` | `text` / `file` | FormField（meta.formFields）、MultipartBuilder |
| EnvironmentStatus | `04-business-enum.md` | `EnvironmentStatus { Inactive, Active }` | 未激活 / 激活（由 `EnvironmentInfo.IsActive` 派生，不落库） | EnvironmentInfo.Status、UI 徽标 |
| ResponseBodyKind | `04-business-enum.md` | `ResponseBodyKind { Text, Json, Xml, Html, Binary }` | text / json / xml / html / binary（按 Content-Type 推断，不落库） | ContentTypeHelper / ResponseBodyFormatter |
| RunEnabledFlag | `04-business-enum.md` | `RunEnabledFlag { Enabled, Disabled }` | 参与 / 不参与（由 `RequestMeta.RunEnabled` 派生；落库为 bool） | RequestMeta / CollectionRunService |
| HistoryStatus | `04-business-enum.md` | `HistoryStatus { Success, ClientError, ServerError, Failed }` | 成功 / 客户端错误 / 服务端错误 / 失败（由 `HistoryEntry.Status` 派生） | HistoryEntry.StatusKind、UI 历史列表 |
| BackupAction | `04-business-enum.md` | `BackupAction { Backup, Restore }` | backup / restore | IImportExportService 备份/恢复操作语义 |
| ImportFormat | `04-business-enum.md` | `ImportFormat { PostmanV21, PostmanEnvironment, Curl, Portable }` | `postman-v2.1` / `postman-environment` / `curl` / `portable` | ParsedImport.Format、ImportApplyResult.Format |
| RequestExecutionStatus | `04-business-enum.md` | `RequestExecutionStatus { Pending, Sending, Completed, Failed, Cancelled }` | pending / sending / completed / failed / cancelled（运行态，不持久化） | 请求执行状态机（UI 契约 A-20/21、PRD §6.1） |
| CollectionRunStatus | `04-business-enum.md` | `CollectionRunStatus { Pending, Running, Completed, Stopped, Cancelled }` | pending / running / completed / stopped / cancelled（运行态，不持久化） | CollectionRunResult.Status、RunProgressEvent.Status |
| RunStepStatus | `04-business-enum.md` | `RunStepStatus { Pending, Sending, Succeeded, Stopped, Failed, Cancelled }` | pending / sending / succeeded / stopped / failed / cancelled（运行态，不持久化） | RunStepResult.StepStatus |

#### 3.4.2 错误码表（全局唯一）

> 错误码格式 `TP_<AREA>_<CODE>`；`TinyPostException` 的 `Message` 为下表中的默认消息模板（`{0}` 为占位符，运行时填入具体值，仍保持中文用户可读、不暴露堆栈）。同名错误码只在此表定义一次，其他章节/文档仅引用。

| 错误码 | 默认消息（中文） | 触发场景 | 抛出方 |
|--------|----------------|---------|--------|
| `TP_CORE_NOT_INITIALIZED` | 核心库未初始化，请先调用 InitializeAsync | 未初始化即调用服务 | 全部服务方法 |
| `TP_CORE_INIT_FAILED` | 本地数据库初始化失败：{0} | 创建目录/打开库/建表/迁移异常 | `ITinyPostCore.InitializeAsync` |
| `TP_DB_NOT_INITIALIZED` | 数据库未初始化 | 存储层未打开时执行读写 | 存储层 / 备份恢复 |
| `TP_DB_WRITE_FAILED` | 数据保存失败，请重试 | SQLite 写入/事务失败 | 各写服务 |
| `TP_DB_READ_FAILED` | 数据读取失败，请重试 | SQLite 读取失败 | 各读服务 |
| `TP_REQUEST_URL_REQUIRED` | 请填写请求 URL | 渲染后 URL 为空白 | `PrepareAsync` / `SendAsync` / `IHttpService.SendAsync` |
| `TP_REQUEST_URL_INVALID` | URL 无效 | URL 不能被解析 | `PrepareAsync` / `SendAsync` / `IHttpService.SendAsync` |
| `TP_REQUEST_FORM_FILE_REQUIRED` | 请为「{0}」选择文件 | form-data 文件字段未选文件 | `PrepareAsync` / `SendAsync`（集合运行步骤） |
| `TP_REQUEST_MULTIPART_FIELD_NAME_EMPTY` | multipart 字段名为空 | multipart 部件名空白 | `IHttpService.SendAsync` / `MultipartBuilder.Build` |
| `TP_REQUEST_MULTIPART_FILE_NOT_FOUND` | 文件不存在：{0} | multipart 文件路径不存在 | `IHttpService.SendAsync` |
| `TP_REQUEST_MULTIPART_BOUNDARY_CONFLICT` | multipart boundary 与内容冲突 | boundary 与部件内容冲突 | `IHttpService.SendAsync` / `MultipartBuilder.Build` |
| `TP_TLS_HTTPS_ONLY` | 客户端证书仅适用于 https | 非 https 配置了 TLS 证书字段/口令 | `IHttpService.SendAsync` |
| `TP_TLS_CERT_KEY_REQUIRED` | 客户端证书需要同时选择 cert 与 key | 缺 cert 或 key | `IHttpService.SendAsync` |
| `TP_TLS_CERT_NOT_FOUND` | 证书文件不存在：{0} | certPath 文件不存在 | `IHttpService.SendAsync` |
| `TP_TLS_KEY_NOT_FOUND` | 私钥文件不存在：{0} | keyPath 文件不存在 | `IHttpService.SendAsync` |
| `TP_TLS_CA_NOT_FOUND` | CA 文件不存在：{0} | caPath 文件不存在 | `IHttpService.SendAsync` |
| `TP_TLS_LOAD_FAILED` | 证书或私钥加载失败：{0} | 证书/私钥/口令无法加载 | `IHttpService.SendAsync` |
| `TP_HTTP_TIMEOUT` | 请求超时 | 总 deadline 到期 | `IHttpService.SendAsync` |
| `TP_HTTP_REQUEST_FAILED` | 请求失败: {0} | 连接/网络/协议错误 | `IHttpService.SendAsync` |
| `TP_HTTP_REDIRECT_LOCATION_INVALID` | 重定向 Location 无效 | Location 无法解析为 URL | `IHttpService.SendAsync` |
| `TP_FILE_WRITE_FAILED` | 文件写入失败：{0} | 保存响应/导出/备份文件 IO 失败 | `SaveBinaryResponseAsync` / `IImportExportService` |
| `TP_FORMAT_XML_INVALID` | XML 格式化失败：{0} | XML 标签未闭合/引号未闭合/标签不匹配/为空 | `XmlFormatter.Format` / `ResponseBodyFormatter.FormatXml` |
| `TP_JSONPATH_INVALID_JSON` | 响应不是合法 JSON | 提取时响应体无法解析为 JSON | `JsonPathEvaluator` / `ExtractToActiveEnvironmentAsync` |
| `TP_JSONPATH_VARIABLE_REQUIRED` | 变量名为空 | 提取规则 variable 为空 | `JsonPathEvaluator` |
| `TP_JSONPATH_EXPRESSION_REQUIRED` | JSONPath 为空 | 提取规则 path 为空 | `JsonPathEvaluator` |
| `TP_JSONPATH_BAD_START` | JSONPath 必须以 $ 开头：{0} | 表达式不以 `$` 开头 | `JsonPathEvaluator.Query` |
| `TP_JSONPATH_UNSUPPORTED_SYNTAX` | JSONPath 语法不支持或无法解析：{0} | `..`/`*`/过滤表达式/多下标/切片/负数下标/引号错误/缺 `]`/意外结束等 | `JsonPathEvaluator.Query` |
| `TP_JSONPATH_NOT_OBJECT` | 路径 {0} 作用在非对象值上 | 对非对象取属性 | `JsonPathEvaluator.Query` |
| `TP_JSONPATH_PROPERTY_NOT_FOUND` | 属性不存在：{0} | 属性不存在 | `JsonPathEvaluator.Query` |
| `TP_JSONPATH_NOT_ARRAY` | 下标 [{0}] 作用在非数组值上 | 对非数组取下标 | `JsonPathEvaluator.Query` |
| `TP_JSONPATH_INDEX_OUT_OF_RANGE` | 数组下标越界：[{0}] | 数组下标越界 | `JsonPathEvaluator.Query` |
| `TP_ENV_NAME_REQUIRED` | 请填写环境名称 | 环境名称为空白 | `IEnvironmentService.SaveAsync` / `ExportEnvironmentJsonAsync` |
| `TP_ENV_NAME_DUPLICATE` | 环境名称已存在：{0} | environments.name UNIQUE 冲突 | `IEnvironmentService.SaveAsync` |
| `TP_ENV_NOT_FOUND` | 环境不存在 | 目标环境 id 不存在 | `SetActiveAsync` / `SaveAsync`(更新) / `DeleteAsync` / `GetCookieJarAsync` / `SaveCookieJarAsync` |
| `TP_ENV_LAST_GUARD` | 至少保留一个环境 | 删除最后一个环境 | `IEnvironmentService.DeleteAsync` |
| `TP_ENV_NO_ACTIVE` | 没有活动环境 | 集合运行缺少激活环境 | `ICollectionRunService.RunAsync` |
| `TP_COLLECTION_NAME_REQUIRED` | 集合名称不能为空 | 集合名称 trim 后为空 | `ICollectionService.CreateAsync` / `RenameAsync` |
| `TP_COLLECTION_NOT_FOUND` | 目标集合不存在 | 集合 id 不存在 | `RenameAsync` / `DeleteAsync` / `SaveRequestAsync` / `RunAsync` / `ExportCollectionJsonAsync` |
| `TP_REQUEST_ITEM_NAME_REQUIRED` | 请求名称不能为空 | 请求项名称 trim 后为空 | `ICollectionService.SaveRequestAsync` / `RenameRequestAsync` |
| `TP_REQUEST_ITEM_NOT_FOUND` | 目标请求项不存在 | 请求项 id 不存在 | `SaveRequestAsync`(更新) / `RenameRequestAsync` / `DeleteRequestAsync` |
| `TP_REQUEST_REORDER_MISMATCH` | orderedIds 与集合内请求项不一致 | 排序 id 集合与库内不一致 | `ICollectionService.ReorderRequestsAsync` |
| `TP_RUN_COLLECTION_EMPTY` | 集合里没有请求 | 集合内无请求项 | `ICollectionRunService.RunAsync` |
| `TP_RUN_NO_REQUESTS` | 没有参与运行的请求 | 全部请求项 runEnabled=false | `ICollectionRunService.RunAsync` |
| `TP_RUN_ALREADY_RUNNING` | 已有集合运行正在进行 | 并发调用两个 RunAsync | `ICollectionRunService.RunAsync` |
| `TP_HISTORY_SAVE_FAILED` | 历史记录保存失败 | request_history INSERT 失败 | `IHistoryService.AppendAsync` / 执行编排 |
| `TP_SETTINGS_TIMEOUT_INVALID` | 请求超时必须在 1 到 300 秒之间 | timeoutMs <1000 或 >300000 | `ISettingsService.SaveAsync` |
| `TP_IMPORT_FILE_READ_FAILED` | 无法读取导入文件：{0} | 导入文件读取失败 | `ParseImportFileAsync` |
| `TP_IMPORT_INVALID_JSON` | 不是有效的 JSON 文件 | 导入文本非合法 JSON | `ParseImportJsonAsync` / `PostmanParser` |
| `TP_IMPORT_UNRECOGNIZED` | 无法识别的导入文件 | 顶层非对象或无法识别 | `ParseImportJsonAsync` |
| `TP_IMPORT_POSTMAN_UNRECOGNIZED` | 无法识别为 Postman Collection | 缺 info/item/variable 结构 | `PostmanParser.ParseCollection` |
| `TP_IMPORT_POSTMAN_IS_ENVIRONMENT` | 这是 Postman Environment 文件，请导入 Collection | schema 含 environment 却按 Collection 解析 | `PostmanParser.ParseCollection` |
| `TP_IMPORT_POSTMAN_EMPTY` | Collection 中没有可导入的请求 | 无可导入请求 | `PostmanParser.ParseCollection` |
| `TP_IMPORT_POSTMAN_ENV_IS_COLLECTION` | 这是 Postman Collection 文件，请作为集合导入 | schema 含 collection 或有 item 数组却按 Environment 解析 | `PostmanParser.ParseEnvironment` |
| `TP_IMPORT_POSTMAN_ENV_UNRECOGNIZED` | 无法识别为 Postman Environment | 无 values 数组 | `PostmanParser.ParseEnvironment` |
| `TP_IMPORT_PORTABLE_INVALID_JSON` | 不是有效的 JSON | 便携 JSON 解析失败 | 便携解析 |
| `TP_IMPORT_PORTABLE_VERSION_MISSING` | 缺少 version | 便携 JSON 缺 version | 便携解析 |
| `TP_IMPORT_PORTABLE_VERSION_UNSUPPORTED` | 不支持的文件版本：{0}（当前仅支持 1） | version ≠ 1 | 便携解析 |
| `TP_IMPORT_PORTABLE_KIND_UNKNOWN` | 无法识别的 kind | kind 非三值 | 便携解析 |
| `TP_IMPORT_PORTABLE_FIELD_INVALID` | {0} | 便携 JSON 字段校验失败（消息沿用 v0.2.0：集合缺少名称 / requests 必须是数组 / 请求 #1 缺少名称 / auth.type 无效 / bodyMode 无效 / 表单字段 #1 type 无效 / 变量 #1 缺少 key / 备份集合 #1 缺少名称 / settings.timeoutMs 无效 等） | 便携解析 |
| `TP_IMPORT_CURL_EMPTY` | 请输入 curl 命令 | 输入为空 | `CurlParser.Parse` |
| `TP_IMPORT_CURL_NOT_CURL` | 请粘贴 curl 命令 | 首 token 非 curl/curl.exe | `CurlParser.Parse` |
| `TP_IMPORT_CURL_SYNTAX` | curl 命令语法错误：{0} | 引号未闭合/转义不完整/反斜杠续行不完整 | `CurlParser.Parse` |
| `TP_IMPORT_CURL_UNSUPPORTED_OPTION` | 不支持的 curl 参数：{0} | 未知选项 | `CurlParser.Parse` |
| `TP_IMPORT_CURL_OPTION_VALUE_REQUIRED` | 参数 {0} 缺少取值 | 带值选项无值 | `CurlParser.Parse` |
| `TP_IMPORT_CURL_NO_URL` | curl 中没有 URL | 命令缺 URL | `CurlParser.Parse` |
| `TP_IMPORT_CURL_MULTIPLE_URLS` | curl 中出现多个 URL | 多个位置 URL | `CurlParser.Parse` |
| `TP_IMPORT_CURL_CONFLICT` | {0} | 不能同时使用 -d 与 -F / 不能同时使用 --data-urlencode 与 -d | `CurlParser.Parse` |
| `TP_IMPORT_CURL_UNSUPPORTED_SYNTAX` | {0} | 不支持 curl 的 <file 读入语法，请改用 @file / --data-urlencode 不读取文件 | `CurlParser.Parse` |
| `TP_IMPORT_CURL_INVALID_ARG` | {0} | 无效的 -F 参数 / 无效的请求头 / 参数不接受取值 | `CurlParser.Parse` |
| `TP_IMPORT_METHOD_UNSUPPORTED` | 不支持的方法：{0} | 导入或 cURL 解析得到 HttpMethod 七值之外的方法 | `CurlParser.Parse` / `PostmanParser` |
| `TP_BACKUP_NOT_FOUND` | 备份文件不存在 | 恢复来源路径不存在 | `RestoreDatabaseAsync` |
| `TP_BACKUP_INVALID` | 该文件不是有效的 TinyPost 数据库备份 | 来源不是有效 SQLite 库 | `RestoreDatabaseAsync` |
| `TP_BACKUP_RESTORE_FAILED` | 恢复失败：{0} | 恢复过程异常（已回滚） | `RestoreDatabaseAsync` |

#### 3.4.3 配置项与业务常量

**AppSettings（`settings` 表 KV）**

| 配置项 | 类型 | 默认值 | 存储值 | 约束 |
|--------|------|--------|--------|------|
| timeoutMs | int | 60000 | 十进制整数字符串 | 1000–300000；读取非法时回退默认 |
| insecure | bool | false | `"1"` / `"0"` | 默认关闭；开启须 UI 可见（TP-BR-08） |
| followRedirects | bool | true | `"1"` / `"0"`（非 `"0"` 即 true） | 控制是否跟随 3xx |

**业务常量**

| 常量 | 值 | 说明 |
|------|----|------|
| `PortableVersion` | 1 | 便携 JSON 版本（`src/shared/portable.ts:17`） |
| `PortableKinds` | `tinypost.collection` / `tinypost.environment` / `tinypost.backup` | 便携 JSON `kind` 三值 |
| `MaxRedirects` | 10 | 重定向最多 10 跳（`src/main/http.ts:21`） |
| `DefaultTimeoutMs` | 60000 | 默认请求超时 |
| `MinTimeoutMs` / `MaxTimeoutMs` | 1000 / 300000 | 超时下限/上限（UI 1–300 秒） |
| `DefaultHistoryLimit` | 50 | 历史列表默认条数（`src/main/db.ts:223`） |
| `DefaultRequestId` | `"default"` | `HttpRequestPayload.RequestId` 缺省值（`src/main/http.ts:130`） |
| `ComposerRequestId` | `"composer"` | UI 单请求发送固定 requestId（UI 契约约定） |
| `RunRequestId` | `"collection-run"` | 集合运行固定 requestId（UI 契约约定） |
| `DefaultEnvironmentName` | `"本地"` | `ensureDefaultEnvironment` 创建（`src/main/db.ts:253`） |
| `DefaultVariables` | `baseUrl=http://127.0.0.1:8080`, `token=""` | 默认环境初始变量（`src/main/db.ts:254-257`） |

#### 3.4.4 默认数据路径与序列化规范

| 平台 | 默认数据目录 / 库路径 | 实现 |
|------|---------------------|------|
| Windows | `%APPDATA%\tinypost\tinypost.db` | `Environment.GetFolderPath(SpecialFolder.ApplicationData)` + `tinypost/tinypost.db` |
| Linux（麒麟/通用） | `~/.config/tinypost/tinypost.db`（`XDG_CONFIG_HOME` 优先） | `XDG_CONFIG_HOME` 非空 → `<xdg>/tinypost/tinypost.db`，否则 `<HOME>/.config/tinypost/tinypost.db` |
| 测试/自定义 | `TinyPostCoreOptions.DatabasePath` 指定路径 | 允许注入临时目录；不要求默认路径存在 |

- `AppPaths.GetDefaultDataDirectory()` / `AppPaths.GetDefaultDatabasePath()` 实现上表；目录不存在时创建；库不存在时创建 5 表；库已存在时执行兼容迁移（§4.1.7）。
- **JSON 规范**：camelCase；`JsonIgnoreCondition.WhenWritingNull` 省略 null 可选字段；`JavaScriptEncoder.UnsafeRelaxedJsonEscaping`；未知字段忽略；缺失字段按 v0.2.0 默认值；枚举/字符串字面量按 §3.4.1 持久化值（`none`/`bearer`/`basic`/`apikey`、`raw`/`form-data`/`urlencoded`、`text`/`file`、`GET` 等）。`LocalTime`：`created_at` 由 SQLite 默认 `datetime('now','localtime')` 生成，格式 `YYYY-MM-DD HH:MM:SS`。
- **参数化 SQL**：全部 SQL 使用参数化命令，禁止拼接用户输入；事务体内不 `await`、不发 HTTP。

## 4. 领域对象与数据模型

> 数据兼容强制项（M5）：以下表结构、JSON 列结构、默认路径、便携备份格式与 v0.2.0 `src/main/db.ts`、`src/shared/types.ts`、`src/shared/portable.ts` 逐项一致；**v1.0 不新增表/列，仅允许等价 `ensureColumn` 的兼容补列**。

### 4.1 聚合根详细设计

#### 4.1.1 表结构总览与对象关系

| 表 | 对应领域对象 | 主键/唯一键 | 关系 |
|----|-------------|------------|------|
| `collections` | Collection 集合（聚合根） | `id` INTEGER PK AUTOINCREMENT | 1:N `saved_requests`（应用层级联删除） |
| `saved_requests` | SavedRequest 请求项（域内实体）+ 值对象群 | `id` INTEGER PK AUTOINCREMENT | N:1 `collections`（`collection_id`，可空） |
| `environments` | Environment 环境（聚合根）+ VariableItem/CookieJar/TlsConfig | `id` INTEGER PK AUTOINCREMENT；`name UNIQUE` | 1:N variables（JSON 列）、1:1 cookies/tls（JSON 列） |
| `request_history` | HistoryEntry 历史条目（聚合根，不可变） | `id` INTEGER PK AUTOINCREMENT | 独立（快照冗余） |
| `settings` | AppSettings 应用设置（域内对象，全局单例） | `key` TEXT PK | 独立 KV |

**混合模式声明**：全自管（SELF_MANAGED）——无 `manage_mode` 字段、无托管数据；上表均在本地 SQLite 由本库服务读写。

**冗余策略**：请求项与历史冗余保存完整请求定义（`headers`/`auth`/`query`/`meta`）而非引用编辑器态，保证历史回填与离线复现；不变量见 §2.2。

#### 4.1.2 表 `request_history`（历史条目 HistoryEntry）

来源：`src/main/db.ts:62-73`（CREATE TABLE）+ `:113-115`（ensureColumn）。

| 列名 | SQLite 类型 | 约束 / 默认值 | 中文说明 |
|------|------------|---------------|---------|
| `id` | INTEGER | PRIMARY KEY AUTOINCREMENT | 历史条目主键 |
| `method` | TEXT | NOT NULL | 请求方法（大写字符串，取值受 HttpMethod 枚举池约束） |
| `url` | TEXT | NOT NULL | 请求 URL（保存渲染前编辑器定义） |
| `request_headers` | TEXT | NOT NULL DEFAULT `'[]'` | 请求头 JSON 数组（HeaderItem[]） |
| `request_body` | TEXT | NOT NULL DEFAULT `''` | 请求体原文（raw 文本；urlencoded/form-data 的字段在 `meta` 中） |
| `status` | INTEGER | 可空 | HTTP 响应状态码；NULL 仅兼容旧库/导入历史（派生 HistoryStatus.Failed） |
| `response_headers` | TEXT | NOT NULL DEFAULT `'{}'` | 响应头 JSON 对象 `{headerName: value}`（set-cookie 多行以 `\n` 连接） |
| `response_body` | TEXT | NOT NULL DEFAULT `''` | 响应体文本；二进制响应存占位说明 `[二进制响应 <type>，<N> 字节]` |
| `duration_ms` | INTEGER | 可空 | 请求耗时（毫秒，整链耗时） |
| `created_at` | TEXT | NOT NULL DEFAULT `(datetime('now','localtime'))` | 创建时间（本地时间 `YYYY-MM-DD HH:MM:SS`） |
| `auth` | TEXT | NOT NULL DEFAULT `'{"type":"none"}'` | 认证配置 JSON（AuthConfig）；迁移补列 |
| `query` | TEXT | NOT NULL DEFAULT `'[]'` | 查询参数 JSON 数组（QueryItem[]）；迁移补列 |
| `meta` | TEXT | NOT NULL DEFAULT `'{}'` | 请求元数据 JSON（RequestMeta）；迁移补列 |

**JSON 列格式**：
- `request_headers` / `auth` / `query` / `meta` 结构同 §4.1.3 请求要素（camelCase，省略 null 可选字段）；
- `response_headers`：JSON 对象 `{ "<header>": "<value>" }`；`set-cookie` 多值为 `\n` 连接；
- `meta`：`{ "bodyMode": "raw|form-data|urlencoded", "formFields": [...], "urlencodedFields": [...], "extractors": [...], "runEnabled": true|false }`（缺省同 `RequestMeta.Default`）。

**不变量 / 写入规则**：INV-03 不可变（仅 INSERT）；二进制响应不入文本渲染，仅存占位文本；`status=null` 记录可读可回填，按 HistoryStatus.Failed 派生；历史写入仅由 `IHistoryService.AppendAsync`（请求执行/集合运行编排调用）完成。

#### 4.1.3 表 `saved_requests`（请求项 SavedRequest）

来源：`src/main/db.ts:89-100`（CREATE TABLE）+ `:108-112`（ensureColumn：`auth`/`query`/`meta`/`sort_order` 及首次补列回填）。

| 列名 | SQLite 类型 | 约束 / 默认值 | 中文说明 |
|------|------------|---------------|---------|
| `id` | INTEGER | PRIMARY KEY AUTOINCREMENT | 请求项主键 |
| `collection_id` | INTEGER | 可空 | 所属集合 id（无数据库外键；应用层维护归属与级联） |
| `name` | TEXT | NOT NULL | 请求项名称 |
| `method` | TEXT | NOT NULL | 请求方法（HttpMethod 七值大写） |
| `url` | TEXT | NOT NULL | 请求 URL（可含 `{{变量}}`；编辑器同步后的有效 URL） |
| `headers` | TEXT | NOT NULL DEFAULT `'[]'` | 请求头 JSON：`HeaderItem[]` |
| `body` | TEXT | NOT NULL DEFAULT `''` | 请求体原文（raw 文本） |
| `auth` | TEXT | NOT NULL DEFAULT `'{"type":"none"}'` | 认证配置 JSON：AuthConfig；迁移补列 |
| `query` | TEXT | NOT NULL DEFAULT `'[]'` | 查询参数 JSON：QueryItem[]；迁移补列 |
| `created_at` | TEXT | NOT NULL DEFAULT `(datetime('now','localtime'))` | 创建时间 |
| `meta` | TEXT | NOT NULL DEFAULT `'{}'` | 请求元数据 JSON：RequestMeta；迁移补列 |
| `sort_order` | INTEGER | NOT NULL DEFAULT 0 | 集合内顺序（0 起连续整数；首次迁移补列时按各集合 `id ASC` 回填）；迁移补列 |

**JSON 列格式**（与 `src/shared/types.ts`、`src/shared/requestMeta.ts` 一致）：
- `headers`: `[{"key":string,"value":string,"enabled"?:boolean}]`（缺省 `enabled=true`；保存时由服务过滤空 key 行）；
- `query`: `[{"key":string,"value":string,"enabled"?:boolean}]`（过滤规则：`key.trim() || value || enabled===false`）；
- `auth`: `{"type":"none"|"bearer"|"basic"|"apikey", "bearerToken"?:string, "basicUsername"?:string, "basicPassword"?:string, "apiKeyKey"?:string, "apiKeyValue"?:string}`（null/未设置字段省略）；
- `meta`: `{"bodyMode":"raw"|"form-data"|"urlencoded", "formFields":[{"key","type":"text"|"file","value","fileName"?,"contentType"?,"enabled"?}], "urlencodedFields":[{"key","value","enabled"?}], "extractors":[{"path","variable","enabled"?}], "runEnabled":boolean}`（缺省 `bodyMode=raw`、空数组、`runEnabled=true`；序列化压缩空行，保留 `enabled=false` 行）。

**不变量 / 写入规则**：INV-02 顺序连续无重复；INV-04 集合删除级联；INV-05 meta 仅 `SaveRequestAsync` 写入；新增请求项 `sort_order` 追加末尾、带 `insertAfterId` 复制时插入原项之后并重排。

#### 4.1.4 表 `environments`（环境 Environment）

来源：`src/main/db.ts:75-81` + `:116-117`（ensureColumn：`tls`/`cookies`）。

| 列名 | SQLite 类型 | 约束 / 默认值 | 中文说明 |
|------|------------|---------------|---------|
| `id` | INTEGER | PRIMARY KEY AUTOINCREMENT | 环境主键 |
| `name` | TEXT | NOT NULL UNIQUE | 环境名称（全局唯一；trim 后保存） |
| `variables` | TEXT | NOT NULL DEFAULT `'[]'` | 变量 JSON 数组：VariableItem[]（`[{"key","value"}]`） |
| `is_active` | INTEGER | NOT NULL DEFAULT 0 | 是否激活（0/1；全局至多一行为 1，INV-01）；派生 EnvironmentStatus |
| `created_at` | TEXT | NOT NULL DEFAULT `(datetime('now','localtime'))` | 创建时间 |
| `tls` | TEXT | NOT NULL DEFAULT `'{}'` | TLS 配置 JSON：`{"certPath","keyPath","caPath"}`（缺省空字符串）；迁移补列 |
| `cookies` | TEXT | NOT NULL DEFAULT `'{"enabled":true,"items":[]}'` | Cookie 罐 JSON：`{"enabled":boolean,"items":StoredCookie[]}`；迁移补列 |

**JSON 列格式**：
- `variables`: `[{"key":string,"value":string}]`（解析兼容对象映射 `{key: value}` → 数组；损坏回退 `[]`）；
- `tls`: `{"certPath":string,"keyPath":string,"caPath":string}`（缺省空串；口令不落库）；
- `cookies.items[]`（StoredCookie）：`{"name":string,"value":string,"domain":string,"path":string,"expires":number|null,"secure":boolean,"hostOnly":boolean}`（`path` 缺省 `/`；`expires` 为毫秒时间戳或 null；`hostOnly` 缺省 true）。

**不变量 / 写入规则**：INV-01 唯一激活；INV-06 至少保留一个环境且删除后自动接替激活；INV-07 名称唯一；`MakeActive` 与保存同事务；默认环境「本地」见 §3.4.3。

#### 4.1.5 表 `collections`（集合 Collection）与 `settings`（应用设置 AppSettings）

**collections**（来源 `src/main/db.ts:83-87`）

| 列名 | SQLite 类型 | 约束 / 默认值 | 中文说明 |
|------|------------|---------------|---------|
| `id` | INTEGER | PRIMARY KEY AUTOINCREMENT | 集合主键 |
| `name` | TEXT | NOT NULL | 集合名称（trim 非空；允许重名） |
| `created_at` | TEXT | NOT NULL DEFAULT `(datetime('now','localtime'))` | 创建时间 |

**settings**（来源 `src/main/db.ts:102-105`）

| 列名 | SQLite 类型 | 约束 / 默认值 | 中文说明 |
|------|------------|---------------|---------|
| `key` | TEXT | PRIMARY KEY | 配置键：`timeoutMs` / `insecure` / `followRedirects` |
| `value` | TEXT | NOT NULL | 配置值字符串（见 §3.4.3） |

#### 4.1.6 表结构组合与 SQL/DDL 兼容清单

| 聚合根 | 主表 | 内嵌对象（JSON 列） | 组合说明 |
|--------|------|-------------------|---------|
| Collection 集合 | `collections` | — | 请求项以 `saved_requests.collection_id` 归属，通过 `ICollectionService.ListRequestsAsync` 访问 |
| Environment 环境 | `environments` | `variables`（VariableItem[]）、`cookies`（CookieJar/StoredCookie[]）、`tls`（TlsConfig） | 环境聚合整体保存；激活事务（INV-01） |
| HistoryEntry 历史条目 | `request_history` | `request_headers`/`auth`/`query`/`meta`/`response_headers` | 独立快照，仅插入 |
| AppSettings 应用设置 | `settings` | — | KV 单例（三键） |

**新建库 DDL（等价 `src/main/db.ts:61-106`）**：

```sql
CREATE TABLE IF NOT EXISTS request_history (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  method TEXT NOT NULL,
  url TEXT NOT NULL,
  request_headers TEXT NOT NULL DEFAULT '[]',
  request_body TEXT NOT NULL DEFAULT '',
  status INTEGER,
  response_headers TEXT NOT NULL DEFAULT '{}',
  response_body TEXT NOT NULL DEFAULT '',
  duration_ms INTEGER,
  created_at TEXT NOT NULL DEFAULT (datetime('now', 'localtime'))
);
CREATE TABLE IF NOT EXISTS environments (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  name TEXT NOT NULL UNIQUE,
  variables TEXT NOT NULL DEFAULT '[]',
  is_active INTEGER NOT NULL DEFAULT 0,
  created_at TEXT NOT NULL DEFAULT (datetime('now', 'localtime'))
);
CREATE TABLE IF NOT EXISTS collections (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  name TEXT NOT NULL,
  created_at TEXT NOT NULL DEFAULT (datetime('now', 'localtime'))
);
CREATE TABLE IF NOT EXISTS saved_requests (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  collection_id INTEGER,
  name TEXT NOT NULL,
  method TEXT NOT NULL,
  url TEXT NOT NULL,
  headers TEXT NOT NULL DEFAULT '[]',
  body TEXT NOT NULL DEFAULT '',
  auth TEXT NOT NULL DEFAULT '{"type":"none"}',
  query TEXT NOT NULL DEFAULT '[]',
  created_at TEXT NOT NULL DEFAULT (datetime('now', 'localtime'))
);
CREATE TABLE IF NOT EXISTS settings (
  key TEXT PRIMARY KEY,
  value TEXT NOT NULL
);
```

**兼容迁移（等价 `src/main/db.ts:108-118`，每次 `InitializeAsync` 执行）**：按 `PRAGMA table_info(<table>)` 检查缺列后执行：

```sql
ALTER TABLE saved_requests ADD COLUMN auth TEXT NOT NULL DEFAULT '{"type":"none"}';
ALTER TABLE saved_requests ADD COLUMN query TEXT NOT NULL DEFAULT '[]';
ALTER TABLE saved_requests ADD COLUMN meta TEXT NOT NULL DEFAULT '{}';
ALTER TABLE saved_requests ADD COLUMN sort_order INTEGER NOT NULL DEFAULT 0;
-- 若本次新增了 sort_order：按各集合分组、id ASC 回填 sort_order = 0..n-1（等价 backfillSortOrder）
ALTER TABLE request_history ADD COLUMN auth TEXT NOT NULL DEFAULT '{"type":"none"}';
ALTER TABLE request_history ADD COLUMN query TEXT NOT NULL DEFAULT '[]';
ALTER TABLE request_history ADD COLUMN meta TEXT NOT NULL DEFAULT '{}';
ALTER TABLE environments ADD COLUMN tls TEXT NOT NULL DEFAULT '{}';
ALTER TABLE environments ADD COLUMN cookies TEXT NOT NULL DEFAULT '{"enabled":true,"items":[]}';
```

> 迁移仅增列不删列、不改列名/类型/默认值；列物理顺序以既有库实际为准，不要求顺序一致（SQLite 列按名访问）。DDL 兼容清单同时是 §5 模块清单的 SQL 清单（无独立新 DDL）。

#### 4.1.7 状态模型

- **持久状态**：仅有环境激活状态（`EnvironmentStatus`：未激活/激活，由 `environments.is_active` 派生，INV-01）；其余聚合根无持久业务状态机（本地工具，TP-BR-10）。历史/集合无生命周期状态字段。
- **运行态状态机（不持久化，枚举池引用）**：
  - `RequestExecutionStatus`（请求执行）：`pending` → `sending` → `completed`（收到任意 HTTP 响应）/ `failed`（校验/准备/网络/超时/TLS/文件错误）/ `cancelled`（用户取消或同 requestId 重发）；`completed` 写历史；`failed`/`cancelled` 不写历史。由 `IRequestExecutionService.SendAsync` 实现（调用方据返回/异常映射 UI 状态）。
  - `CollectionRunStatus`（集合运行）：`pending` → `running` → `completed`（全部参与项 2xx 且非二进制）/ `stopped`（某步失败/非 2xx/二进制/准备错误）/ `cancelled`（用户中止）；终态保留已完成步骤与已回写变量。
  - `RunStepStatus`（运行步骤）：`pending` → `sending` → `succeeded`（2xx 且非二进制）/ `stopped`（非 2xx 或二进制响应）/ `failed`（准备失败/网络异常/超时未取得响应）/ `cancelled`（用户中止）。
  - 状态枚举定义见 §3.4.1；流转语义与 PRD §6 一致。

#### 4.1.8 领域服务与业务规则常量

| 项 | 内容 |
|----|------|
| 领域服务 | 纯函数工具（§5.10）：`VariableRenderer`（变量渲染）、`JsonPathEvaluator`（提取）、`CookieJarCodec`（Cookie 匹配/收集）、`ContentTypeHelper`（文本/二进制判定）、`MultipartBuilder`/`UrlEncodedBuilder`（体编码）、`RequestMetaCodec`（元数据编解码）、`RequestOrder`（排序重排）、`CurlParser`/`CurlBuilder`、`PostmanParser`、`QueryBuilder`、`AuthApplier`、`TextSearch` |
| 应用服务 | `IHttpService`、`IRequestExecutionService`、`IEnvironmentService`、`ICollectionService`、`ICollectionRunService`、`IHistoryService`、`ISettingsService`、`IImportExportService`（§5） |
| 业务规则常量 | `PortableVersion=1`、`MaxRedirects=10`、`DefaultHistoryLimit=50`、`DefaultTimeoutMs=60000`、`MinTimeoutMs=1000`、`MaxTimeoutMs=300000`、`DefaultEnvironmentName="本地"` 等（§3.4.3） |
| 标签池 | 无标签体系（本地工具无标签/分类树需求；N/A） |
| 领域不变量 | INV-01~INV-07（§2.2）；以及 `RequestMeta`/JSON 列默认值解析容错、敏感信息不落日志（TP-BR-02） |

### 4.2 状态模型汇总

> 与 PRD §6 一致；持久状态仅 `EnvironmentStatus`，其余为运行态（不持久化）。状态枚举全部引用 `04-business-enum.md`。

| 状态机 | 枚举 | 持久化 | 说明 |
|--------|------|--------|------|
| 环境激活 | `EnvironmentStatus` | 是（`environments.is_active` 派生） | 未激活 ⇄ 激活；事务先清后置（INV-01） |
| 请求执行 | `RequestExecutionStatus` | 否 | 见 §4.1.7；UI 状态由调用方映射 |
| 集合运行 | `CollectionRunStatus` | 否 | 见 §4.1.7 |
| 运行步骤 | `RunStepStatus` | 否 | 见 §4.1.7 |
| 请求项参与运行 | `RunEnabledFlag` | 是（`meta.runEnabled` 布尔） | 缺省参与 |
| 历史状态 | `HistoryStatus` | 派生（`request_history.status`） | 2xx/3xx 成功、4xx 客户端错误、5xx 服务端错误、null 失败（兼容旧库） |
| 响应体类型 | `ResponseBodyKind` | 否（Content-Type 推断） | 二进制走另存为（TP-BR-09） |
| 导入/备份 | `ImportFormat` / `BackupAction` | 否（操作语义） | 解析器路由 / 备份恢复动作标注 |

### 4.3 子流程设计

#### 4.3.1 子流程：请求执行 RequestExecution

**I/O 契约**

| 项 | 内容 |
|----|------|
| 触发条件 | 用户点击发送；或集合运行每步；或手动提取（独立方法） |
| 输入 | `SendRequestInput { Definition: RequestDefinition（Method/Url/Headers/Body/Auth/Query/Meta）, RequestId?, TlsPassphrase?, TlsOverride? }`；内部读取激活 Environment（variables/cookies/tls）与 AppSettings（timeoutMs/insecure/followRedirects） |
| 处理 | ① `PrepareAsync` 纯函数渲染/准备（变量渲染→认证头→Cookie 头→体编码→TLS 解析→执行选项）→ ② `IHttpService.SendAsync`（超时/重定向链/Set-Cookie/二进制/取消）→ ③ 收到任意响应：`IHistoryService.AppendAsync`（二进制写占位文本）→ ④ Cookie 合并写激活环境（若 `jar.Enabled` 且有 Set-Cookie 事件）→ ⑤ 2xx 且非二进制：`JsonPathEvaluator.ExtractByRules` + 命中写回 `Environment.variables`（同名覆盖/不存在追加）并持久化环境 |
| 输出 | `SendRequestResult { Response: HttpResponsePayload, History: HistoryEntry, ExtractionHits: IReadOnlyList<ExtractionHit>, UpdatedEnvironment: EnvironmentInfo? }` |
| 输出写入 | `HistoryEntry`（新建）；`Environment.cookies` / `Environment.variables`（更新并持久化） |
| 错误/取消 | 校验/网络/超时/TLS/文件错误抛 `TinyPostException`（不写历史、不改环境）；用户取消抛 `OperationCanceledException`；无激活环境仍可发送（不写环境，提取命中记 `没有活动环境` 失败） |
| 事务 | 历史 INSERT 单语句；环境 variables/cookies 更新单事务（失败回滚环境；已写历史保留） |

#### 4.3.2 子流程：集合运行 CollectionRun

**I/O 契约**

| 项 | 内容 |
|----|------|
| 触发条件 | 用户对某集合点击运行（存在激活环境与参与运行请求项） |
| 输入 | `RunCollectionInput { CollectionId, TlsPassphrase? }`；内部读取 Collection 请求项（`sort_order ASC, id ASC`）、激活 Environment、AppSettings |
| 处理 | 校验（无进行中运行 → 有激活环境 → 集合存在 → 非空 → 有参与项）→ 逐项调用 `IRequestExecutionService.SendAsync(requestId="collection-run")` → 每步按 `proceed = 200≤status<300 && !binary` 判定并上报 `IProgress<RunProgressEvent>` → `proceed=false` 或步骤异常即停止 → 汇总 `CollectionRunResult` |
| 输出 | `CollectionRunResult { CollectionId, CollectionName, Status, Cancelled, Steps[], Summary, UpdatedEnvironment? }`；进度 `RunProgressEvent { CollectionId, CollectionName, Status, Step?, IsFinal }` |
| 输出写入 | 每步 `HistoryEntry`（经 SendAsync）；每步环境 Cookie/变量更新（经 SendAsync）；运行本身不持久化 |
| 错误/取消 | 前置校验抛 `TinyPostException`（`TP_ENV_NO_ACTIVE` / `TP_COLLECTION_NOT_FOUND` / `TP_RUN_COLLECTION_EMPTY` / `TP_RUN_NO_REQUESTS` / `TP_RUN_ALREADY_RUNNING`）；运行中单步错误记入 `RunStepResult.Error` 并停止，不向外抛出；用户中止返回 `Status=Cancelled` 的结果（不抛异常），保留已完成步骤、历史与已回写变量 |
| 事务 | 每步经 `SendAsync` 的子事务；步骤间最终一致（串行无并发写者） |

#### 4.3.3 子流程：导入（Postman / cURL / 便携 JSON / 备份 JSON）

| 项 | 内容 |
|----|------|
| 触发条件 | 用户选择导入文件/粘贴 cURL 命令 |
| 输入 | 导入文件路径或 JSON 文本；cURL 命令文本（`CurlParser.Parse`） |
| 处理 | `ParseImportFileAsync` / `ParseImportJsonAsync` 自动识别格式（`kind` 以 `tinypost.` 开头 → 便携；`info.schema` 含 `environment` 或有 `values` 数组 → Postman Environment；否则 Postman Collection）→ 返回 `ParsedImport`（UI 对 `ParsedPortableBackup` 先二次确认）→ `ApplyImportAsync` 逐实体落库 |
| 输出 | `ParsedImport`（`ParsedPostmanCollection` / `ParsedPostmanEnvironment` / `ParsedPortableCollection` / `ParsedPortableEnvironment` / `ParsedPortableBackup`，携带 `ImportFormat` 枚举）；`ImportApplyResult { Format, CollectionId?, EnvironmentId?, ImportedCollections, ImportedRequests, ImportedEnvironments, AppliedSettings? }` |
| 错误 | 解析错误抛 §3.4.2 中对应的导入错误码（中文消息）；落库错误抛 §3.4.2 中对应的数据库/环境/设置错误码（如 `TP_DB_WRITE_FAILED`、`TP_ENV_NAME_REQUIRED`、`TP_SETTINGS_TIMEOUT_INVALID`）；解析失败不写库；落库中途失败保留已导入部分并抛错 |
| 事务 | 逐实体事务（非整批原子）；便携备份合并需 UI 确认（覆盖/合并确认由 UI 执行，Core 不弹对话框） |

#### 4.3.4 子流程：便携备份与恢复（Backup / Restore）

| 项 | 内容 |
|----|------|
| 触发条件 | 用户点击备份（`BackupAction.Backup`）或恢复（`BackupAction.Restore`）；便携 JSON 导入见 §4.3.3 |
| 输入 | 备份：目标路径（`IFileDialogService.SaveFileAsync` 结果）；恢复：来源路径（`IFileDialogService.OpenFileAsync` 结果，UI 已二次确认） |
| 处理 | 备份：落盘当前库 → 复制 `tinypost.db` 到目标。恢复：存在性校验 → SQLite 有效性探针（`SELECT name FROM sqlite_master LIMIT 1`）→ 复制当前库为 `<db>.before-restore` → 替换 → 重新打开并执行迁移 → 成功删安全备份；失败回滚并重开旧库 |
| 输出 | 备份文件 / 恢复后的完整数据库；`RestoreDatabaseAsync` 返回成功后 UI 重载全部数据与设置并清空内存口令 |
| 错误 | `TP_BACKUP_NOT_FOUND`、`TP_BACKUP_INVALID`、`TP_BACKUP_RESTORE_FAILED`、`TP_DB_NOT_INITIALIZED`、`TP_FILE_WRITE_FAILED` |
| 事务 | 文件级原子（安全备份 + 回滚）；恢复后执行与新建一致的兼容迁移（旧 v0.2.0 库/备份可恢复） |

#### 4.3.5 便携 JSON 数据模型与校验（`PORTABLE_VERSION = 1`）

来源：`src/shared/portable.ts:17-65`。枚举/字段取值遵循 §3.4.1；序列化 camelCase、省略 null 可选字段。

| 文档类型 | 结构 |
|---------|------|
| `PortableCollection`（`kind="tinypost.collection"`） | `{ version:1, kind, name, requests: PortableRequest[] }` |
| `PortableEnvironment`（`kind="tinypost.environment"`） | `{ version:1, kind, name, variables: VariableItem[], tls: TlsConfig, cookies: CookieJar }` |
| `PortableBackup`（`kind="tinypost.backup"`） | `{ version:1, kind, collections: [{name, requests: PortableRequest[]}], environments: [{name, variables, isActive?, tls, cookies}], settings?: AppSettings }` |
| `PortableRequest` | `{ name, method, url, headers, body, auth, query, bodyMode, formFields, urlencodedFields, extractors, runEnabled }`（`runEnabled` 缺省 true；`auth` 缺省 `{type:"none"}`；`bodyMode` 缺省 raw；`headers`/`query` 缺省 `[]`；`cookies` 缺省 `{enabled:true,items:[]}`；`tls` 缺省空路径） |

**校验规则（与原实现一致，失败抛 §3.4.2 中对应的便携解析/导入错误码）**：version 缺失 → `TP_IMPORT_PORTABLE_VERSION_MISSING`；version≠1 → `TP_IMPORT_PORTABLE_VERSION_UNSUPPORTED`；kind 未知 → `TP_IMPORT_PORTABLE_KIND_UNKNOWN`；字段级消息沿用原实现（「集合缺少名称」「requests 必须是数组」「请求 #1 缺少名称」「请求「name」缺少方法」「请求「name」缺少 URL」「auth.type 无效」「bodyMode 无效」「表单字段 #1 type 无效」「变量 #1 缺少 key」「备份集合 #1 缺少名称」「settings.timeoutMs 无效」等）统一以 `TP_IMPORT_PORTABLE_FIELD_INVALID` 抛出；`settings` 校验 timeoutMs 为 number 且 ≥1000、insecure/followRedirects 为 bool。

#### 4.3.6 过程数据分类（P1~P7）

| 数据项 | 类别 | 处理方式 |
|--------|------|---------|
| 历史列表 limit（默认 50）/ 侧栏搜索关键字 / 响应搜索关键字 | P1 查询条件 | 不持久化 |
| 响应格式化视图（JSON/XML 缩进/文本）、提取结果提示、环境状态徽标、运行摘要 | P2 展示数据 | 派生值，随响应/运行缓存于内存 |
| 运行进度/逐步结果面板、编辑器未保存态、对话框开关、选中 Tab、拖拽临时顺序 | P3 UI 交互状态 | 运行/窗口结束即弃 |
| `HttpRequestPayload` / `HttpResponsePayload` / `RedirectHop` / `SetCookieEvent` / `TlsRequestConfig` | P4 请求/响应结构 | 传输载体；快照落历史时序列化（二进制体以占位文本） |
| cURL / Postman / 便携 JSON 解析与序列化中间结构（`ParsedImport` / `Portable*` / `Postman*`） | P5 集成载荷 | 解析后转请求定义/环境/设置；不落库为独立对象 |
| 系统文件对话框选择结果（路径/null）、系统主题（跟随系统） | P6 平台托管 | 由平台壳提供，不落库 |
| 响应二进制缓冲（requestId→bytes）、multipart 构造体与 boundary、客户端证书口令内存映射 | P7 计算中间值 | 仅当次另存/发送使用；口令仅内存不落库（TP-BR-02） |

### 4.4 领域事件与集成

- **领域事件 / MQ**：无（单机工具、单一业务上下文、无跨域集成；`CH2-004` 本地化：跨聚合一致性由串行编排 + 事务化 SQL 保证，无消息中间件）。
- **仓储契约**：不对外暴露独立 `IRepository` 公共接口；`TinyPost.Core.Storage` 为 internal 实现层，各服务经参数化 SQL + 事务封装访问 5 张表；测试可用 `TinyPostCoreOptions.DatabasePath` 指向临时库文件构造真实存储。
- **关联域调用**：无（无其他业务域；外部系统与外部格式经 ACL 承载，不入领域模型）。
- **跨接口复用规则**：

| 复用能力 | 提供方 | 使用方 |
|---------|--------|--------|
| 请求准备/渲染（变量/Auth/Cookie/体编码/TLS/选项） | `IRequestExecutionService.PrepareAsync` + Utilities | 单请求发送、集合运行（经 SendAsync）、测试 |
| HTTP 传输与取消/二进制缓存 | `IHttpService` | `IRequestExecutionService.SendAsync`、UI 直接取消/另存 |
| 提取逻辑 | `JsonPathEvaluator` | `SendAsync`、`ExtractToActiveEnvironmentAsync`、集合运行 step hits |
| 历史追加 | `IHistoryService.AppendAsync` | `RequestExecution`（单请求与集合运行每步） |
| 环境持久化 | `IEnvironmentService.SaveAsync` / 内部事务更新 | 单请求发送（Cookie/变量写回）、导入导出、UI |
| 导入解析/落库 | `IImportExportService` + `PostmanParser` / `CurlParser` | 导入动作（UI 契约 A-42/A-27） |

## 5. 接口清单（按服务分组）

### 5.1 服务总览与装配

```csharp
namespace TinyPost.Core;

public interface ITinyPostCore : IAsyncDisposable
{
    IHttpService Http { get; }
    IRequestExecutionService Requests { get; }
    IEnvironmentService Environments { get; }
    ICollectionService Collections { get; }
    ICollectionRunService CollectionRuns { get; }
    IHistoryService History { get; }
    ISettingsService Settings { get; }
    IImportExportService ImportExport { get; }
    Task InitializeAsync(CancellationToken cancellationToken = default);
}

public sealed record TinyPostCoreOptions(string? DatabasePath = null);

public static class TinyPostCoreFactory
{
    public static ITinyPostCore Create(TinyPostCoreOptions? options = null);
}
```

| 方法 | 入参 | 返回 | 行为与校验 | 错误码 | 事务边界 | 取消 / 并发 |
|------|------|------|-----------|--------|---------|------------|
| `TinyPostCoreFactory.Create` | `TinyPostCoreOptions? options = null`（`DatabasePath` 为空用默认路径，§3.4.4） | `ITinyPostCore` | 仅构造服务容器，不打开数据库；可注入自定义库路径（测试临时目录） | — | 无 | 线程安全构造 |
| `ITinyPostCore.InitializeAsync` | `CancellationToken` | `Task` | 定位库路径→创建目录→打开/创建 `tinypost.db`→建表 5 张→执行兼容迁移（§4.1.6，含 `sort_order` 回填）；幂等；失败时数据保持原状 | `TP_CORE_INIT_FAILED` | 建表/迁移单事务（DDL 失败回滚） | 开始前检查取消；不可重入（并发调用串行化/幂等） |
| `ITinyPostCore.DisposeAsync` | — | `ValueTask` | 释放连接/内部资源；幂等 | — | 无 | 可重复调用；调用后服务不可用 |

**服务依赖清单**

| 服务 | 依赖 | 说明 |
|------|------|------|
| `IHttpService` | BCL `HttpClient`/`SocketsHttpHandler` + `ContentTypeHelper`/`MultipartBuilder`/`UrlEncodedBuilder` | 仅传输与二进制缓存，不读写数据库 |
| `IRequestExecutionService` | `IHttpService`、`IEnvironmentService`、`ISettingsService`、`IHistoryService`、Utilities | 单请求编排；唯一写历史/回写环境的执行入口 |
| `IEnvironmentService` | Storage | 环境聚合 CRUD/激活/变量渲染/Cookie 罐 |
| `ICollectionService` | Storage | 集合与请求项 CRUD/排序 |
| `ICollectionRunService` | `ICollectionService`、`IRequestExecutionService`、`IEnvironmentService`、`ISettingsService` | 集合运行编排；每步复用 `SendAsync` |
| `IHistoryService` | Storage | 历史只追加/列表/清空 |
| `ISettingsService` | Storage | 设置 KV 读写 |
| `IImportExportService` | `ICollectionService`、`IEnvironmentService`、`ISettingsService`、Storage、Utilities | 导入/导出/备份/恢复 |
| `IFileDialogService`（平台端口） | 双端壳实现 | Core 不实现、不调用 OS 对话框 |

**已暴露的 DTO / 辅助 record 总表（`TinyPost.Core.Models`）**

| 类型 | 定义（字段） | 说明 |
|------|-------------|------|
| `HeaderItem` | `record (string Key, string Value, bool Enabled = true)` | 请求头/响应快照头行 |
| `QueryItem` | `record (string Key, string Value, bool Enabled = true)` | 查询参数行 |
| `FormField` | `record (string Key, FormFieldType Type, string Value, string? FileName = null, string? ContentType = null, bool Enabled = true)` | form-data 字段 |
| `UrlEncodedField` | `record (string Key, string Value, bool Enabled = true)` | urlencoded 字段 |
| `AuthConfig` | `record { AuthType Type = None; string? BearerToken; string? BasicUsername; string? BasicPassword; string? ApiKeyKey; string? ApiKeyValue }` | 认证配置（不可变值对象；null 字段省略序列化） |
| `ExtractRule` | `record (string Path, string Variable, bool Enabled = true)` | JSONPath 提取规则 |
| `VariableItem` | `record (string Key, string Value)` | 环境变量 |
| `StoredCookie` | `record (string Name, string Value, string Domain, string Path = "/", long? Expires = null, bool Secure = false, bool HostOnly = true)` | Cookie 条目 |
| `CookieJar` | `record (bool Enabled = true, IReadOnlyList<StoredCookie>? Items = null)`（空列表默认） | Cookie 罐 |
| `TlsConfig` | `record (string CertPath = "", string KeyPath = "", string CaPath = "")` | 环境 TLS 路径 |
| `TlsRequestConfig` | `record (string? CertPath = null, string? KeyPath = null, string? CaPath = null, string? Passphrase = null)` | 请求执行载荷 TLS 覆盖（P4，不落库） |
| `RequestMeta` | `record (BodyMode BodyMode = Raw, IReadOnlyList<FormField>? FormFields = null, IReadOnlyList<UrlEncodedField>? UrlEncodedFields = null, IReadOnlyList<ExtractRule>? Extractors = null, bool RunEnabled = true)`；`RequestMeta.Default` | 请求元数据；`RunEnabledFlag` 派生 |
| `AppSettings` | `record (int TimeoutMs = 60000, bool Insecure = false, bool FollowRedirects = true)`；`AppSettings.Default` | 应用设置 |
| `RequestDefinition` | `record { HttpMethod Method = HttpMethod.GET; string Url = ""; IReadOnlyList<HeaderItem> Headers = []; string Body = ""; AuthConfig Auth = new(); IReadOnlyList<QueryItem> Query = []; RequestMeta Meta = RequestMeta.Default; }` | 编辑器/保存/发送的请求定义 |
| `SavedRequest` | `record (long Id, long? CollectionId, string Name, HttpMethod Method, string Url, IReadOnlyList<HeaderItem> Headers, string Body, AuthConfig Auth, IReadOnlyList<QueryItem> Query, RequestMeta Meta, int SortOrder, string CreatedAt)` | 请求项 DTO（saved_requests 行） |
| `CollectionInfo` | `record (long Id, string Name, string CreatedAt)` | 集合 DTO |
| `EnvironmentInfo` | `record (long Id, string Name, IReadOnlyList<VariableItem> Variables, TlsConfig Tls, CookieJar Cookies, bool IsActive, string CreatedAt)`；`EnvironmentStatus Status => IsActive ? Active : Inactive` | 环境 DTO |
| `HistoryEntry` | `record (long Id, HttpMethod Method, string Url, IReadOnlyList<HeaderItem> RequestHeaders, string RequestBody, AuthConfig Auth, IReadOnlyList<QueryItem> Query, RequestMeta Meta, int? Status, IReadOnlyDictionary<string,string> ResponseHeaders, string ResponseBody, long? DurationMs, string CreatedAt)`；`HistoryStatus StatusKind`（2xx/3xx Success；4xx ClientError；5xx ServerError；null Failed） | 历史条目 DTO |
| `MultipartPartPayload` | `record (string Name, string? Text = null, string? FilePath = null, string? FileName = null, string? ContentType = null)` | multipart 部件载荷（发送） |
| `HttpRequestPayload` | `record { string Method = "GET"; string Url = ""; IReadOnlyList<HeaderItem> Headers = []; string? Body; IReadOnlyList<MultipartPartPayload>? Multipart; bool UrlEncoded; TlsRequestConfig? Tls; bool Insecure; int TimeoutMs = 60000; bool FollowRedirects = true; string? RequestId; }` | HTTP 传输载荷（已渲染/已编码） |
| `HttpResponsePayload` | `record { int Status; string StatusText = ""; IReadOnlyDictionary<string,string> Headers = {}; string Body = ""; long DurationMs; string? Error; string? Url; long? SizeBytes; IReadOnlyList<RedirectHop>? Redirects; bool Binary; string? ContentType; IReadOnlyList<SetCookieEvent>? SetCookies; }` | HTTP 响应载荷 |
| `RedirectHop` | `record (int Status, string Url, string Location)` | 重定向链逐跳记录 |
| `SetCookieEvent` | `record (string Url, string Line)` | Set-Cookie 事件（写入罐原始行） |
| `ExtractionHit` | `record (string Variable, string Path, bool Ok, string? Value = null, string? Error = null)` | 提取结果（单规则命中/失败） |
| `PrepareRequestInput` | `record { RequestDefinition Definition = new(); string? TlsPassphrase; string? RequestId; TlsRequestConfig? TlsOverride; }` | 请求准备入参 |
| `SendRequestInput` | `record { RequestDefinition Definition = new(); string? RequestId = "composer"; string? TlsPassphrase; TlsRequestConfig? TlsOverride; }` | 单请求发送入参 |
| `SendRequestResult` | `record (HttpResponsePayload Response, HistoryEntry History, IReadOnlyList<ExtractionHit> ExtractionHits, EnvironmentInfo? UpdatedEnvironment)` | 单请求发送结果 |
| `ExtractionInput` | `record (string ResponseBody, IReadOnlyList<ExtractRule> Rules)` | 手动提取入参 |
| `SaveRequestInput` | `record { long? Id; long CollectionId; string Name = ""; HttpMethod Method = HttpMethod.GET; string Url = ""; IReadOnlyList<HeaderItem> Headers = []; string Body = ""; AuthConfig? Auth; IReadOnlyList<QueryItem>? Query; RequestMeta? Meta; long? InsertAfterId; }` | 请求项保存/更新/复制入参 |
| `SaveEnvironmentInput` | `record { long? Id; string Name = ""; IReadOnlyList<VariableItem> Variables = []; TlsConfig? Tls; CookieJar? Cookies; bool MakeActive = false; }` | 环境保存入参 |
| `HistoryAppendInput` | `record (HttpMethod Method, string Url, IReadOnlyList<HeaderItem> RequestHeaders, string RequestBody, AuthConfig Auth, IReadOnlyList<QueryItem> Query, RequestMeta Meta, HttpResponsePayload Response)` | 历史追加入参 |
| `RunCollectionInput` | `record { long CollectionId; string? TlsPassphrase; }` | 集合运行入参 |
| `RunStepResult` | `record { long SavedId; string Name; HttpMethod Method; int? Status; long? DurationMs; string? Error; bool Stopped; bool Binary; string? ContentType; long? SizeBytes; RunStepStatus StepStatus; IReadOnlyList<ExtractionHit> ExtractionHits; }` | 运行步骤结果（`ExtractionHits` 为该步 2xx 非二进制时的提取命中/失败，空表示未执行提取） |
| `RunProgressEvent` | `record (long CollectionId, string CollectionName, CollectionRunStatus Status, RunStepResult? Step, bool IsFinal)` | 运行进度回调载荷 |
| `CollectionRunResult` | `record (long CollectionId, string CollectionName, CollectionRunStatus Status, bool Cancelled, IReadOnlyList<RunStepResult> Steps, string Summary, EnvironmentInfo? UpdatedEnvironment)` | 集合运行结果 |
| `FileDialogFilter` / `OpenFileDialogOptions` / `SaveFileDialogOptions` | 见 §5.11 | 平台文件对话框端口 DTO |
| `ParsedImport` 等导入导出 DTO | 见 §5.9 | 导入导出载荷 |
| `ParsedCurl` / `CurlExportInput` | 见 §5.10 | cURL 解析/构造 |
| `ExtractionHit`、`TextSpan`、`TextPos`、`SplitUrlResult`、`BodyPresentation`、`MultipartPart`、`MultipartBuild`、`RequestOrderRef`、`AssignedRequestOrder` | 见 §5.10 | 纯函数辅助 record |

> 所有字段命名与 JSON 列 camelCase 一致（C# 属性 PascalCase，序列化时转 camelCase，见 §3.4.4）。

### 5.2 `IHttpService`（HTTP 传输引擎）

```csharp
namespace TinyPost.Core.Abstractions;

public interface IHttpService
{
    Task<HttpResponsePayload> SendAsync(HttpRequestPayload payload, CancellationToken cancellationToken = default);
    bool Cancel(string? requestId = null);
    Task<bool> SaveBinaryResponseAsync(string requestId, string destinationPath, CancellationToken cancellationToken = default);
}
```

| 方法 | 入参 | 返回 | 行为与校验规则 | 错误码 | 事务边界 | 取消 / 并发 |
|------|------|------|---------------|--------|---------|------------|
| `SendAsync` | `HttpRequestPayload payload`（Method/Url/Headers/Body/Multipart/UrlEncoded/Tls/Insecure/TimeoutMs/FollowRedirects/RequestId；缺省 `Method="GET"`、`TimeoutMs=60000`、`FollowRedirects=true`、`RequestId="default"`） | `Task<HttpResponsePayload>` | ① 校验 URL 非空/可解析；② `timeoutMs = max(1000, payload.TimeoutMs)`，总 deadline 覆盖整条重定向链；③ 请求头过滤空 key/`Enabled=false`，剔除已有 `Content-Length`，有 body 且非 GET/HEAD 时补 `Content-Length`；④ `Multipart` 非空且非 GET/HEAD：校验部件名非空、文件存在，构造 multipart 并覆盖 `Content-Type`；`UrlEncoded=true` 且非 GET/HEAD：Body UTF-8 发送并覆盖 `Content-Type: application/x-www-form-urlencoded`；⑤ TLS：仅 https 可配；cert+key 必须同时提供且文件存在；加载证书/私钥/CA，口令仅内存；`insecure=true` 跳过证书校验；⑥ 重定向：`FollowRedirects=true` 且状态 ∈ {301,302,303,307,308} 且有 Location 且跳数 <10 时跟随（303 一律转 GET；301/302 非 GET/HEAD 转 GET；转 GET 丢弃 body；相对 Location 以当前 URL 解析；记录 `RedirectHop`）；Location 不可解析报错；`FollowRedirects=false` 直接返回 3xx；⑦ 响应头转字典（`set-cookie` 多行 `\n` 连接），收集每跳 `SetCookieEvent{Url,Line}`；按 `ContentTypeHelper.IsTextContentType` 判定文本/二进制：文本按 UTF-8 解码 `Body`，二进制 `Body=""` 且原始字节按 requestId 缓存供另存（TP-BR-09）；计算 `DurationMs`（整链耗时）、`SizeBytes`、`Url`（最终 URL）、`StatusText`；⑧ 返回 `HttpResponsePayload{Error=null}` | `TP_REQUEST_URL_REQUIRED`, `TP_REQUEST_URL_INVALID`, `TP_REQUEST_MULTIPART_FIELD_NAME_EMPTY`, `TP_REQUEST_MULTIPART_FILE_NOT_FOUND`, `TP_REQUEST_MULTIPART_BOUNDARY_CONFLICT`, `TP_TLS_HTTPS_ONLY`, `TP_TLS_CERT_KEY_REQUIRED`, `TP_TLS_CERT_NOT_FOUND`, `TP_TLS_KEY_NOT_FOUND`, `TP_TLS_CA_NOT_FOUND`, `TP_TLS_LOAD_FAILED`, `TP_HTTP_TIMEOUT`, `TP_HTTP_REQUEST_FAILED`, `TP_HTTP_REDIRECT_LOCATION_INVALID`；取消抛 `OperationCanceledException` | 无 | 按 `requestId` 维护在途取消令牌：同 id 新 SendAsync 先取消旧请求（旧调用抛 `OperationCanceledException`）；`cancellationToken` 触发取消同效；每次发送独立请求对象；二进制缓存在新发送同 id 时清除旧的，完成后保留最新；线程安全 |
| `Cancel` | `string? requestId = null`（null 取消最近一个在途请求） | `bool`（找到并触发取消返回 true，否则 false） | 同步触发取消在途请求；不抛异常；无在途时返回 false | — | 无 | 非阻塞、线程安全；不删除历史/环境 |
| `SaveBinaryResponseAsync` | `requestId`、`destinationPath`（由 UI 通过文件对话框选出） | `Task<bool>` | 取 requestId 对应原始字节缓存：无缓存 → 返回 false；有 → 写入目标路径（覆盖）并返回 true | `TP_FILE_WRITE_FAILED`；取消 `OperationCanceledException` | 无（文件 IO） | 先检查取消；线程安全快照；不删除缓存 |

### 5.3 `IRequestExecutionService`（单请求执行编排）

```csharp
public interface IRequestExecutionService
{
    Task<HttpRequestPayload> PrepareAsync(PrepareRequestInput input, CancellationToken cancellationToken = default);
    Task<SendRequestResult> SendAsync(SendRequestInput input, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ExtractionHit>> ExtractToActiveEnvironmentAsync(ExtractionInput input, CancellationToken cancellationToken = default);
}
```

| 方法 | 入参 | 返回 | 行为与校验规则 | 错误码 | 事务边界 | 取消 / 并发 |
|------|------|------|---------------|--------|---------|------------|
| `PrepareAsync` | `PrepareRequestInput { Definition, TlsPassphrase?, RequestId?, TlsOverride? }` | `Task<HttpRequestPayload>` | 读取激活环境（无激活则变量空表、Cookie 空罐、无 TLS）与设置；渲染变量（`{{key}}` trim 匹配、未定义原样保留；作用于 URL/Headers/Auth/Body/form-data 字段 key/value/fileName/contentType；TP-BR-07）；方法按 HttpMethod 枚举；GET/HEAD 不发送体；form-data 文件字段渲染后为空 → 文件必选校验；Auth 应用（bearer 非空覆盖 `Authorization: Bearer`；basic 覆盖 `Authorization: Basic base64(user:pass)`；apikey key 默认 `X-API-Key`、value 非空覆盖该头；none 不改；同名头大小写不敏感替换）；Cookie：`jar.Enabled` 且头中无 `Cookie` 时按 URL 匹配生成 `Cookie` 头（请求手写 Cookie 优先）；体：raw 渲染文本、urlencoded 渲染+编码并置 `UrlEncoded=true`、form-data 生成 `Multipart` 列表；TLS：环境 TlsConfig+口令与 `TlsOverride` 合并（override 非空字段覆盖），全空则 null；`Insecure/TimeoutMs/FollowRedirects` 取 AppSettings；`RequestId = input.RequestId ?? "composer"`；URL 非空且可解析校验 | `TP_REQUEST_URL_REQUIRED`, `TP_REQUEST_URL_INVALID`, `TP_REQUEST_FORM_FILE_REQUIRED`, `TP_DB_READ_FAILED`, `TP_CORE_NOT_INITIALIZED`；取消 `OperationCanceledException` | 无（只读） | 读快照、无副作用；可并发调用（线程安全） |
| `SendAsync` | `SendRequestInput { Definition, RequestId="composer", TlsPassphrase?, TlsOverride? }` | `Task<SendRequestResult>` | ① `PrepareAsync` → ② `IHttpService.SendAsync(payload, ct)`（收到响应即 `Response`）→ ③ `History.AppendAsync`（任何状态码都写快照；二进制存占位文本）；④ 取激活环境：若 `jar.Enabled` 且有 `SetCookies` → `CookieJarCodec.MergeSetCookies` 合并并准备持久化；若 2xx 且非二进制且存在 extractors → `JsonPathEvaluator.ExtractByRules(response.Body, meta.Extractors)`，命中且 `Ok && Value != null` 的写回 variables（同名覆盖/不存在追加）；若 2xx 且非二进制、有规则但无激活环境 → hits 各 `Ok=false, Error="没有活动环境"`；非 2xx 或二进制 → 不提取（hits 为空）；⑤ 若 Cookie 变化或存在成功提取 → 持久化环境（单事务）并返回 `UpdatedEnvironment`，否则 null；⑥ 返回 `SendRequestResult` | 同 `PrepareAsync` + `IHttpService.SendAsync` 全部错误码 + `TP_HISTORY_SAVE_FAILED`（历史写入失败）+ `TP_DB_WRITE_FAILED`（环境持久化失败）；校验/准备/传输错误不写历史不改环境；取消抛 `OperationCanceledException`（不写历史、不改环境） | 历史 INSERT 单语句；环境更新单事务（失败回滚，不写部分变量/Cookie） | 同 requestId 由 `IHttpService` 取消旧请求；UI 层保证发送与运行互斥（见 UI 契约）；`cancellationToken` 取消当前执行；运行态 `RequestExecutionStatus` 由调用方映射：调用前 Pending→调用中 Sending→正常返回 Completed / `TinyPostException` Failed / `OperationCanceledException` Cancelled |
| `ExtractToActiveEnvironmentAsync` | `ExtractionInput { ResponseBody, Rules }` | `Task<IReadOnlyList<ExtractionHit>>` | 手动提取到激活环境（响应区「提取到变量」）：`ExtractByRules(ResponseBody, Rules)` → 有激活环境：命中且 `Ok && Value != null` 的变量写入环境（同名覆盖/不存在追加）并持久化；无激活环境：命中项改为 `Ok=false, Error="没有活动环境"` 不写入；逐条返回 `ExtractionHit`（含每条规则错误原因） | `TP_DB_READ_FAILED`, `TP_DB_WRITE_FAILED`；规则错误不抛出（写入 hits）；取消 `OperationCanceledException` | 有写入时单事务（变量列表） | 线程安全；无持久化时只读 |

**行为等价说明**：变量渲染、认证头、Cookie 头、体编码、multipart/urlencoded 构造与 v0.2.0 `prepareRequest.ts`/`auth.ts`/`vars.ts`/`multipart.ts`/`urlencoded.ts`/`cookies.ts` 语义一致；二进制历史占位文本格式 `[二进制响应 <mediaType 或 application/octet-stream>，<N> 字节]` 与 `src/shared/contentType.ts:43-46` 一致。

### 5.4 `IEnvironmentService`（环境与执行上下文）

```csharp
public interface IEnvironmentService
{
    Task<IReadOnlyList<EnvironmentInfo>> ListAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<EnvironmentInfo>> EnsureDefaultEnvironmentAsync(CancellationToken cancellationToken = default);
    Task<EnvironmentInfo?> GetActiveAsync(CancellationToken cancellationToken = default);
    Task SetActiveAsync(long id, CancellationToken cancellationToken = default);
    Task<long> SaveAsync(SaveEnvironmentInput input, CancellationToken cancellationToken = default);
    Task DeleteAsync(long id, CancellationToken cancellationToken = default);
    Task<string> RenderTemplateAsync(string template, CancellationToken cancellationToken = default);
    Task<CookieJar> GetCookieJarAsync(long environmentId, CancellationToken cancellationToken = default);
    Task<EnvironmentInfo> SaveCookieJarAsync(long environmentId, CookieJar cookies, CancellationToken cancellationToken = default);
}
```

| 方法 | 入参 | 返回 | 行为与校验规则 | 错误码 | 事务边界 | 取消 / 并发 |
|------|------|------|---------------|--------|---------|------------|
| `ListAsync` | `CancellationToken` | `Task<IReadOnlyList<EnvironmentInfo>>` | 按 `id ASC` 列出环境；解析 `variables`/`tls`/`cookies` JSON（损坏或非结构回退默认：`[]` / 空路径 / `{enabled:true,items:[]}`）；`IsActive = is_active == 1` | `TP_DB_READ_FAILED` | 只读 | 读快照；线程安全 |
| `EnsureDefaultEnvironmentAsync` | `CancellationToken` | `Task<IReadOnlyList<EnvironmentInfo>>` | 若环境表为空：创建默认环境 `name="本地"`、`variables=[{baseUrl:"http://127.0.0.1:8080"},{token:""}]`、`is_active=1`、`tls={}`、`cookies` 默认；然后返回 `ListAsync`；幂等 | `TP_DB_READ_FAILED`, `TP_DB_WRITE_FAILED` | 单事务插入默认环境 | 并发调用串行化，确保只创建一个默认环境 |
| `GetActiveAsync` | `CancellationToken` | `Task<EnvironmentInfo?>` | 返回 `is_active=1` 的环境（无则 null）；解析规则同 `ListAsync` | `TP_DB_READ_FAILED` | 只读 | 线程安全 |
| `SetActiveAsync` | `id` | `Task` | 校验目标存在（抛 `TP_ENV_NOT_FOUND`）→ 事务：`UPDATE environments SET is_active=0` → `UPDATE ... SET is_active=1 WHERE id=?`（INV-01） | `TP_ENV_NOT_FOUND`, `TP_DB_WRITE_FAILED` | 单事务（先清后置，失败回滚） | 写事务串行 |
| `SaveAsync` | `SaveEnvironmentInput { Id?, Name, Variables, Tls?, Cookies?, MakeActive }` | `Task<long>` | `Name.Trim()` 非空（`TP_ENV_NAME_REQUIRED`）；`Variables` 过滤空 key 并 trim key；`Tls ?? new TlsConfig()` 写入；更新（Id 有值）：目标须存在（`TP_ENV_NOT_FOUND`），`Cookies == null` 保持原 cookies，`Cookies != null` 覆盖；新建：`Cookies ?? 空罐`、`is_active=0`；名称唯一冲突（`TP_ENV_NAME_DUPLICATE`，基于 UNIQUE）；`MakeActive=true` 时同一事务内先清后置激活（INV-01）；返回 id | `TP_ENV_NAME_REQUIRED`, `TP_ENV_NAME_DUPLICATE`, `TP_ENV_NOT_FOUND`, `TP_DB_WRITE_FAILED` | 单事务（新增/更新 + 可选激活切换） | 写事务串行；`is_active` 更新原子 |
| `DeleteAsync` | `id` | `Task` | 若环境总数 ≤ 1 → `TP_ENV_LAST_GUARD`；目标不存在 → `TP_ENV_NOT_FOUND`；事务删除；若删除后无激活环境且剩余 >0 → 激活剩余第一个（`id ASC`）（INV-06） | `TP_ENV_LAST_GUARD`, `TP_ENV_NOT_FOUND`, `TP_DB_WRITE_FAILED` | 单事务（删除 + 激活接替） | 写事务串行 |
| `RenderTemplateAsync` | `template` | `Task<string>` | 读取激活环境变量（无激活 → 空表）→ `VariableRenderer.Render`；未定义变量原样保留（TP-BR-07） | `TP_DB_READ_FAILED` | 只读 | 线程安全 |
| `GetCookieJarAsync` | `environmentId` | `Task<CookieJar>` | 环境须存在（`TP_ENV_NOT_FOUND`）；解析 `cookies` JSON 回退空罐（enabled=true） | `TP_ENV_NOT_FOUND`, `TP_DB_READ_FAILED` | 只读 | 线程安全 |
| `SaveCookieJarAsync` | `environmentId`, `cookies` | `Task<EnvironmentInfo>` | 环境须存在；事务更新 `environments.cookies = CookieJarCodec.Serialize(cookies)`（过滤 name 空条目）；返回更新后环境（同 `ListAsync` 映射） | `TP_ENV_NOT_FOUND`, `TP_DB_WRITE_FAILED`, `TP_DB_READ_FAILED` | 单事务（UPDATE cookies） | 写事务串行 |

> 变量读写：`ListAsync`/`GetActiveAsync` 读取 `Variables`，`SaveAsync` 写入；TLS 配置读写同样经 `SaveAsync`/`ListAsync`（口令不经服务持久化，只随执行入参传入）。Cookie 罐读写见 `GetCookieJarAsync`/`SaveCookieJarAsync`（按环境隔离，TP-BR-05）。

### 5.5 `ICollectionService`（集合与请求项）

```csharp
public interface ICollectionService
{
    Task<IReadOnlyList<CollectionInfo>> ListAsync(CancellationToken cancellationToken = default);
    Task<CollectionInfo> CreateAsync(string name, CancellationToken cancellationToken = default);
    Task RenameAsync(long id, string name, CancellationToken cancellationToken = default);
    Task DeleteAsync(long id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SavedRequest>> ListRequestsAsync(long? collectionId = null, CancellationToken cancellationToken = default);
    Task<SavedRequest> SaveRequestAsync(SaveRequestInput input, CancellationToken cancellationToken = default);
    Task RenameRequestAsync(long id, string name, CancellationToken cancellationToken = default);
    Task DeleteRequestAsync(long id, CancellationToken cancellationToken = default);
    Task ReorderRequestsAsync(long collectionId, IReadOnlyList<long> orderedIds, CancellationToken cancellationToken = default);
}
```

| 方法 | 入参 | 返回 | 行为与校验规则 | 错误码 | 事务边界 | 取消 / 并发 |
|------|------|------|---------------|--------|---------|------------|
| `ListAsync` | `CancellationToken` | `Task<IReadOnlyList<CollectionInfo>>` | 按 `id DESC` 列出集合；字段 `Id/Name/CreatedAt` | `TP_DB_READ_FAILED` | 只读 | 线程安全 |
| `CreateAsync` | `name` | `Task<CollectionInfo>` | `name.Trim()` 非空（`TP_COLLECTION_NAME_REQUIRED`）；插入并返回（含新 id/created_at） | `TP_COLLECTION_NAME_REQUIRED`, `TP_DB_WRITE_FAILED` | 单条 INSERT | 写事务串行 |
| `RenameAsync` | `id`, `name` | `Task` | `name.Trim()` 非空（`TP_COLLECTION_NAME_REQUIRED`）；目标存在（`TP_COLLECTION_NOT_FOUND`）；更新名称 | `TP_COLLECTION_NAME_REQUIRED`, `TP_COLLECTION_NOT_FOUND`, `TP_DB_WRITE_FAILED` | 单条 UPDATE | 写事务串行 |
| `DeleteAsync` | `id` | `Task` | 目标存在（`TP_COLLECTION_NOT_FOUND`）；事务内先删 `saved_requests WHERE collection_id=?` 再删 `collections WHERE id=?`（INV-04） | `TP_COLLECTION_NOT_FOUND`, `TP_DB_WRITE_FAILED` | 单事务（级联两表删除） | 写事务串行 |
| `ListRequestsAsync` | `collectionId?`（null = 全部） | `Task<IReadOnlyList<SavedRequest>>` | 指定集合时过滤 `collection_id`；按 `sort_order ASC, id ASC`；解析 JSON 列（`headers`/`auth`/`query`/`meta` 损坏回退默认：`[]`/`{type:none}`/`[]`/`RequestMeta.Default`） | `TP_DB_READ_FAILED` | 只读 | 线程安全 |
| `SaveRequestAsync` | `SaveRequestInput { Id?, CollectionId, Name, Method, Url, Headers, Body, Auth?, Query?, Meta?, InsertAfterId? }` | `Task<SavedRequest>` | 校验 `Name.Trim()` 非空（`TP_REQUEST_ITEM_NAME_REQUIRED`）；`CollectionId` 存在（`TP_COLLECTION_NOT_FOUND`）；新增（Id=null）：`sort_order = MAX(sort_order)+1`（无记录 0），事务内插入，若 `InsertAfterId` 给定则把新 id 插入其后（afterId 不在集合则追加末尾）并重写同集合 `sort_order` 为 0..n-1（INV-02）；更新（Id 有值）：目标存在（`TP_REQUEST_ITEM_NOT_FOUND`），更新 `collection_id/name/method/url/headers/body/auth/query/meta`，不改 `sort_order`；序列化：headers 过滤 `key.Trim()` 非空；query 过滤规则：`key.trim()` 非空、`value` 非空或 `enabled` 为 false 的项保留；auth 缺省 `{type:none}`；meta 经 `RequestMetaCodec.Serialize`；`Name` trim；`Method` 取 HttpMethod 枚举；返回保存后的 `SavedRequest` | `TP_REQUEST_ITEM_NAME_REQUIRED`, `TP_COLLECTION_NOT_FOUND`, `TP_REQUEST_ITEM_NOT_FOUND`, `TP_DB_WRITE_FAILED` | 新增：单事务（INSERT + 可选重排）；更新：单事务 UPDATE | 写事务串行 |
| `RenameRequestAsync` | `id`, `name` | `Task` | `name.Trim()` 非空（`TP_REQUEST_ITEM_NAME_REQUIRED`）；目标存在（`TP_REQUEST_ITEM_NOT_FOUND`）；更新 `name` | `TP_REQUEST_ITEM_NAME_REQUIRED`, `TP_REQUEST_ITEM_NOT_FOUND`, `TP_DB_WRITE_FAILED` | 单条 UPDATE | 写事务串行 |
| `DeleteRequestAsync` | `id` | `Task` | 目标存在（`TP_REQUEST_ITEM_NOT_FOUND`）；物理删除（TP-BR-10） | `TP_REQUEST_ITEM_NOT_FOUND`, `TP_DB_WRITE_FAILED` | 单条 DELETE | 写事务串行 |
| `ReorderRequestsAsync` | `collectionId`, `orderedIds` | `Task` | 若 `orderedIds.Count == 0` 直接返回（v0.2.0 兼容 no-op）；否则校验 `orderedIds` 与集合内现有请求项数量一致且成员完全一致，否则 `TP_REQUEST_REORDER_MISMATCH`；事务内按顺序写 `sort_order = 0..n-1`（INV-02） | `TP_REQUEST_REORDER_MISMATCH`, `TP_DB_WRITE_FAILED` | 单事务批量 UPDATE | 写事务串行 |

### 5.6 `ICollectionRunService`（集合运行编排）

```csharp
public interface ICollectionRunService
{
    Task<CollectionRunResult> RunAsync(RunCollectionInput input, IProgress<RunProgressEvent>? progress = null, CancellationToken cancellationToken = default);
}
```

| 方法 | 入参 | 返回 | 行为与校验规则 | 错误码 | 事务边界 | 取消 / 并发 |
|------|------|------|---------------|--------|---------|------------|
| `RunAsync` | `RunCollectionInput { CollectionId, TlsPassphrase? }`；`IProgress<RunProgressEvent>? progress`；`CancellationToken cancellationToken` | `Task<CollectionRunResult>` | ① 并发守卫：已有运行中 → `TP_RUN_ALREADY_RUNNING`；② 激活环境存在 → 否则 `TP_ENV_NO_ACTIVE`；③ 集合存在 → `TP_COLLECTION_NOT_FOUND`；读取请求项（`sort_order ASC, id ASC`）；空 → `TP_RUN_COLLECTION_EMPTY`；过滤 `Meta.RunEnabled==true`（`RunEnabledFlag`），为空 → `TP_RUN_NO_REQUESTS`；④ 逐项串行：上报 `RunProgressEvent(Running, Step(Sending), false)` → 构造 `RequestDefinition` → `Requests.SendAsync(SendRequestInput(def, RequestId:"collection-run", TlsPassphrase))`；成功：`StepStatus = (200≤status<300 && !binary) ? Succeeded : Stopped`；`Stopped = StepStatus==Stopped`；`ExtractionHits = result.ExtractionHits`；`proceed = StepStatus==Succeeded`；`SendAsync` 抛 `TinyPostException` → StepStatus=Failed、Error=Message、Stopped=true、proceed=false；抛 `OperationCanceledException`（或 token 取消）→ StepStatus=Cancelled、Error="已取消"、Stopped=true、run Cancelled、break；每步完成回调 `progress.Report`；⑤ 运行状态流转：Pending→Running→（全部成功到末尾 Completed / 否则 Stopped / 中止 Cancelled）；⑥ 汇总 `Summary`：运行中「正在运行「集合名」」；取消「已取消「集合名」」；停止「已停止：<步骤名>（<error 或 status>）」；完成「已跑完「集合名」」；`UpdatedEnvironment` 取最后一步返回的更新环境（无则 null）；最终回调 `IsFinal=true` 后返回结果 | 前置校验：`TP_RUN_ALREADY_RUNNING`, `TP_ENV_NO_ACTIVE`, `TP_COLLECTION_NOT_FOUND`, `TP_RUN_COLLECTION_EMPTY`, `TP_RUN_NO_REQUESTS`, `TP_DB_READ_FAILED`；运行中单步 `TinyPostException` 记入步骤 Error 并停止（不再向外抛） | 每步经 `SendAsync` 的事务（历史 INSERT + 环境更新）；运行记录不持久化 | 用户中止通过 `cancellationToken` 取消：返回 `CollectionRunResult{Status=Cancelled, Cancelled=true}`（不抛异常），保留已完成步骤/历史/已回写变量；已开始时取消同样返回 Cancelled；同一时刻仅一个运行（单飞守卫，`TP_RUN_ALREADY_RUNNING`） |

### 5.7 `IHistoryService`（历史记录）

```csharp
public interface IHistoryService
{
    Task<IReadOnlyList<HistoryEntry>> ListAsync(int limit = 50, CancellationToken cancellationToken = default);
    Task<long> AppendAsync(HistoryAppendInput input, CancellationToken cancellationToken = default);
    Task ClearAsync(CancellationToken cancellationToken = default);
}
```

| 方法 | 入参 | 返回 | 行为与校验规则 | 错误码 | 事务边界 | 取消 / 并发 |
|------|------|------|---------------|--------|---------|------------|
| `ListAsync` | `int limit = 50` | `Task<IReadOnlyList<HistoryEntry>>` | `limit<1` 返回空列表；否则 `ORDER BY id DESC LIMIT ?`；解析 JSON 列（`request_headers`/`auth`/`query`/`meta`/`response_headers` 损坏回退默认）；映射 `HistoryEntry`（`StatusKind` 派生：2xx/3xx Success、4xx ClientError、5xx ServerError、null Failed） | `TP_DB_READ_FAILED` | 只读 | 线程安全 |
| `AppendAsync` | `HistoryAppendInput { Method, Url, RequestHeaders, RequestBody, Auth, Query, Meta, Response }` | `Task<long>`（新历史 id） | 仅 INSERT（INV-03）；`request_headers/auth/query/meta/response_headers` 序列化 JSON；`CreatedAt` 由 SQLite 默认本地时间；二进制响应（`Response.Binary==true`）：`response_body = ContentTypeHelper.BinaryHistoryNote(Response.ContentType, Response.SizeBytes ?? 0)`，`status/duration_ms/response_headers` 照存；非二进制存 `Response.Body`；`status = Response.Status` 可空 | `TP_HISTORY_SAVE_FAILED`（写失败包装）, `TP_DB_READ_FAILED`（回读返回 DTO）, `TP_DB_WRITE_FAILED` | 单条 INSERT | 写事务串行；无更新/删除单条接口 |
| `ClearAsync` | — | `Task` | `DELETE FROM request_history` 物理清空全部（TP-BR-10）；不影响集合/环境/设置 | `TP_DB_WRITE_FAILED` | 单条 DELETE | 写事务串行 |

### 5.8 `ISettingsService`（应用设置）

```csharp
public interface ISettingsService
{
    Task<AppSettings> GetAsync(CancellationToken cancellationToken = default);
    Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default);
}
```

| 方法 | 入参 | 返回 | 行为与校验规则 | 错误码 | 事务边界 | 取消 / 并发 |
|------|------|------|---------------|--------|---------|------------|
| `GetAsync` | — | `Task<AppSettings>` | 读取 `settings` KV：`timeoutMs` 数值有限且 1000–300000 且为整数 → 采用，否则 60000；`insecure == "1"`；`followRedirects != "0"`；缺失/非法回退默认（§3.4.3） | `TP_DB_READ_FAILED` | 只读 | 线程安全 |
| `SaveAsync` | `AppSettings settings` | `Task` | 校验 `TimeoutMs` ∈ [1000,300000] 否则 `TP_SETTINGS_TIMEOUT_INVALID`；`INSERT OR REPLACE` 写三键：`timeoutMs`=十进制字符串、`insecure`="1"/"0"、`followRedirects`="1"/"0"` | `TP_SETTINGS_TIMEOUT_INVALID`, `TP_DB_WRITE_FAILED` | 单事务写入三键 | 写事务串行 |

### 5.9 `IImportExportService`（导入导出与备份恢复）

```csharp
public interface IImportExportService
{
    Task<ParsedImport> ParseImportFileAsync(string filePath, CancellationToken cancellationToken = default);
    Task<ParsedImport> ParseImportJsonAsync(string rawJson, CancellationToken cancellationToken = default);
    Task<ImportApplyResult> ApplyImportAsync(ParsedImport import, CancellationToken cancellationToken = default);
    Task<string> ExportCollectionJsonAsync(long collectionId, CancellationToken cancellationToken = default);
    Task<string> ExportEnvironmentJsonAsync(ExportEnvironmentInput input, CancellationToken cancellationToken = default);
    Task SaveTextFileAsync(string destinationPath, string contents, CancellationToken cancellationToken = default);
    Task SaveBytesFileAsync(string destinationPath, ReadOnlyMemory<byte> contents, CancellationToken cancellationToken = default);
    Task BackupDatabaseAsync(string destinationPath, CancellationToken cancellationToken = default);
    Task RestoreDatabaseAsync(string sourcePath, CancellationToken cancellationToken = default);
}
```

**导入/导出 DTO（`TinyPost.Core.Models`）**

```csharp
public abstract record ParsedImport(ImportFormat Format);
public sealed record ParsedPostmanCollection(PostmanCollectionImport Data) : ParsedImport(ImportFormat.PostmanV21);
public sealed record ParsedPostmanEnvironment(PostmanEnvironmentImport Data) : ParsedImport(ImportFormat.PostmanEnvironment);
public sealed record ParsedPortableCollection(PortableCollection Data) : ParsedImport(ImportFormat.Portable);
public sealed record ParsedPortableEnvironment(PortableEnvironment Data) : ParsedImport(ImportFormat.Portable);
public sealed record ParsedPortableBackup(PortableBackup Data) : ParsedImport(ImportFormat.Portable);

public sealed record PostmanCollectionImport(string CollectionName, IReadOnlyList<PostmanImportRequest> Requests, IReadOnlyList<VariableItem> Variables);
public sealed record PostmanEnvironmentImport(string Name, IReadOnlyList<VariableItem> Variables);
public sealed record PostmanImportRequest(string Name, HttpMethod Method, string Url, IReadOnlyList<HeaderItem> Headers, string Body, AuthConfig Auth, BodyMode BodyMode, IReadOnlyList<FormField> FormFields, IReadOnlyList<UrlEncodedField> UrlEncodedFields);

public sealed record PortableRequest(string Name, HttpMethod Method, string Url, IReadOnlyList<HeaderItem> Headers, string Body, AuthConfig Auth, IReadOnlyList<QueryItem> Query, BodyMode BodyMode, IReadOnlyList<FormField> FormFields, IReadOnlyList<UrlEncodedField> UrlEncodedFields, IReadOnlyList<ExtractRule> Extractors, bool RunEnabled);
public sealed record PortableCollection(int Version, string Kind, string Name, IReadOnlyList<PortableRequest> Requests);
public sealed record PortableEnvironment(int Version, string Kind, string Name, IReadOnlyList<VariableItem> Variables, TlsConfig Tls, CookieJar Cookies);
public sealed record PortableBackupCollection(string Name, IReadOnlyList<PortableRequest> Requests);
public sealed record PortableBackupEnvironment(string Name, IReadOnlyList<VariableItem> Variables, bool IsActive, TlsConfig Tls, CookieJar Cookies);
public sealed record PortableBackup(int Version, string Kind, IReadOnlyList<PortableBackupCollection> Collections, IReadOnlyList<PortableBackupEnvironment> Environments, AppSettings? Settings);

public sealed record ImportApplyResult(ImportFormat Format, long? CollectionId, long? EnvironmentId, int ImportedCollections, int ImportedRequests, int ImportedEnvironments, AppSettings? AppliedSettings);
public sealed record ExportEnvironmentInput(string Name, IReadOnlyList<VariableItem> Variables, TlsConfig Tls, CookieJar Cookies);
```

| 方法 | 入参 | 返回 | 行为与校验规则 | 错误码 | 事务边界 | 取消 / 并发 |
|------|------|------|---------------|--------|---------|------------|
| `ParseImportFileAsync` | `filePath` | `Task<ParsedImport>` | 读取文件 UTF-8 文本 → 调用 `ParseImportJsonAsync`；文件不存在/不可读 → `TP_IMPORT_FILE_READ_FAILED` | `TP_IMPORT_FILE_READ_FAILED` + `ParseImportJsonAsync` 全部错误码 | 无（只读解析） | 先检查取消；线程安全 |
| `ParseImportJsonAsync` | `rawJson` | `Task<ParsedImport>` | ① `JSON.parse` 失败 → `TP_IMPORT_INVALID_JSON`；② 非对象/数组 → `TP_IMPORT_UNRECOGNIZED`；③ `kind` 以 `tinypost.` 开头 → 便携解析（§4.3.5）：version/kind/字段校验 → 返回对应 `ParsedPortable*`，`ImportFormat.Portable`；④ `info.schema` 含 `environment` 或存在 `values` 数组 → `PostmanParser.ParseEnvironment` → `ParsedPostmanEnvironment`；⑤ 否则 `PostmanParser.ParseCollection` → `ParsedPostmanCollection`（文件夹用 ` / ` 拼接名、缺名「未命名请求」、auth 继承集合、method 大写校验、url/body/headers/query 映射见 §8.2 PRD 与 `src/renderer/src/lib/postmanImport.ts`）；cURL 不经此方法（用 `CurlParser.Parse`） | `TP_IMPORT_INVALID_JSON`, `TP_IMPORT_UNRECOGNIZED`, `TP_IMPORT_POSTMAN_UNRECOGNIZED`, `TP_IMPORT_POSTMAN_IS_ENVIRONMENT`, `TP_IMPORT_POSTMAN_EMPTY`, `TP_IMPORT_POSTMAN_ENV_IS_COLLECTION`, `TP_IMPORT_POSTMAN_ENV_UNRECOGNIZED`, `TP_IMPORT_PORTABLE_INVALID_JSON`, `TP_IMPORT_PORTABLE_VERSION_MISSING`, `TP_IMPORT_PORTABLE_VERSION_UNSUPPORTED`, `TP_IMPORT_PORTABLE_KIND_UNKNOWN`, `TP_IMPORT_PORTABLE_FIELD_INVALID`, `TP_IMPORT_METHOD_UNSUPPORTED` | 无（纯解析，不写库） | 纯解析；可并发；先检查取消 |
| `ApplyImportAsync` | `ParsedImport import` | `Task<ImportApplyResult>` | 按 `ParsedImport` 类型落库：`ParsedPostmanCollection` → 新建集合 `CollectionName` + 逐请求 `Collections.SaveRequestAsync`（query 为空时用 `QueryBuilder.QueryFromUrl(url)`；meta 默认 `BodyMode/FormFields/UrlEncodedFields/Extractors=[]/RunEnabled=true`）；若 variables 非空 → 保存环境 `<CollectionName> 变量`（不激活，重名自动加时间戳后缀重试）；`ParsedPostmanEnvironment`/`ParsedPortableEnvironment` → 保存环境（不激活，重名重试）；`ParsedPortableCollection` → 新建集合 + 请求项（含 query/extractors/runEnabled）；`ParsedPortableBackup` → 逐集合、逐环境（`IsActive=true` 时保存后 `SetActiveAsync`）、若有 settings → `Settings.SaveAsync`；返回计数与 id；**便携备份合并确认由 UI 在调用前完成** | `TP_DB_WRITE_FAILED`, `TP_DB_READ_FAILED`, `TP_COLLECTION_NAME_REQUIRED`, `TP_COLLECTION_NOT_FOUND`, `TP_REQUEST_ITEM_NAME_REQUIRED`, `TP_REQUEST_ITEM_NOT_FOUND`, `TP_ENV_NAME_REQUIRED`, `TP_ENV_NAME_DUPLICATE`, `TP_ENV_NOT_FOUND`, `TP_SETTINGS_TIMEOUT_INVALID`, `TP_CORE_NOT_INITIALIZED` | 逐实体事务（非整批原子；中途失败保留已导入部分并抛出首个错误） | 写事务串行；先检查取消（步骤间可取消，已导入保留） |
| `ExportCollectionJsonAsync` | `collectionId` | `Task<string>` | 校验集合存在（`TP_COLLECTION_NOT_FOUND`）；读取请求项（`sort_order ASC, id ASC`）→ 映射 `PortableRequest`（query 取已存 query；无则 `QueryFromUrl(url)`，过滤有效项；meta → bodyMode/formFields/urlencodedFields/extractors/runEnabled）→ 序列化 `{version:1, kind:"tinypost.collection", name, requests}`（2 空格缩进、camelCase、省略 null） | `TP_COLLECTION_NOT_FOUND`, `TP_DB_READ_FAILED` | 只读 | 线程安全 |
| `ExportEnvironmentJsonAsync` | `ExportEnvironmentInput { Name, Variables, Tls, Cookies }` | `Task<string>` | `Name.Trim()` 非空（`TP_ENV_NAME_REQUIRED`）；variables 过滤空 key；cookies 规范化（name trim/过滤空 name、domain trim 小写、path 缺省 `/`、domain 为空则 hostOnly=true）；序列化 `{version:1, kind:"tinypost.environment", name, variables, tls, cookies}` | `TP_ENV_NAME_REQUIRED` | 只读（纯序列化） | 线程安全 |
| `SaveTextFileAsync` | `destinationPath`, `contents` | `Task` | UTF-8（无 BOM）写文本到目标路径（覆盖）；IO 失败 → `TP_FILE_WRITE_FAILED` | `TP_FILE_WRITE_FAILED` | 无（文件 IO） | 先检查取消；线程安全 |
| `SaveBytesFileAsync` | `destinationPath`, `contents` | `Task` | 原始字节写文件（覆盖）；IO 失败 → `TP_FILE_WRITE_FAILED` | `TP_FILE_WRITE_FAILED` | 无（文件 IO） | 先检查取消；线程安全 |
| `BackupDatabaseAsync` | `destinationPath` | `Task` | `BackupAction.Backup` 语义：将当前库落盘后复制 `tinypost.db` 到目标路径（完整 SQLite 文件副本）；库未初始化 → `TP_DB_NOT_INITIALIZED`；IO 失败 → `TP_FILE_WRITE_FAILED` | `TP_DB_NOT_INITIALIZED`, `TP_FILE_WRITE_FAILED` | 文件复制；写库落盘后执行 | 单飞（与恢复互斥）；先检查取消 |
| `RestoreDatabaseAsync` | `sourcePath` | `Task` | `BackupAction.Restore` 语义：来源不存在 → `TP_BACKUP_NOT_FOUND`；探针打开并 `SELECT name FROM sqlite_master LIMIT 1` 失败 → `TP_BACKUP_INVALID`；当前库落盘并复制 `<db>.before-restore` 安全备份 → 用来源覆盖库文件 → 重新打开并执行兼容迁移 → 成功删除安全备份；任何失败：回滚安全备份、重开旧库 → `TP_BACKUP_RESTORE_FAILED`；成功后内存状态（连接/缓存）切换至新库；调用方负责重载数据与清空口令 | `TP_BACKUP_NOT_FOUND`, `TP_BACKUP_INVALID`, `TP_BACKUP_RESTORE_FAILED`, `TP_DB_NOT_INITIALIZED` | 文件级原子（安全备份 + 回滚）+ 迁移事务 | 单飞（与备份互斥）；恢复中忽略/排队其他写调用需 UI 保证无进行中发送/运行（UI 契约前置条件） |

> Postman 解析细节（字段映射、校验消息）与 `src/renderer/src/lib/postmanImport.ts` 等价；便携校验消息与 `src/shared/portable.ts` 等价；cURL 解析/构造由 §5.10 纯函数工具提供（`CurlParser.Parse` / `CurlBuilder.Build`）。

### 5.10 纯函数工具（`TinyPost.Core.Utilities`）

> 纯函数静态类，无 IO、无状态、无线程问题、无事务；除标注外不抛异常。全部在 `dotnet/Core/src/TinyPost.Core/Utilities/` 下，对应 v0.2.0 `src/shared/*.ts` 与 `src/renderer/src/lib/*.ts` 行为移植。

#### 5.10.1 变量与变量列表

| 方法 | 入参 | 返回 | 行为 | 错误 |
|------|------|------|------|------|
| `VariableRenderer.Render(template, variables)` | `string template`, `IReadOnlyDictionary<string,string> variables` | `string` | 正则 `\{\{\s*([^{}]+?)\s*\}\}`；key trim 后命中则替换（含空串值），未命中原样保留 `{{key}}`（均化为 trim 后形式）；null/空模板返回原值 | 无 |
| `VariableRenderer.ToMap(variables)` | `IEnumerable<VariableItem>` | `IReadOnlyDictionary<string,string>` | key trim、空 key 忽略；重复 key 后者覆盖 | 无 |
| `VariablesCodec.ParseJson(raw)` | `string? raw` | `IReadOnlyList<VariableItem>` | JSON 数组 `[{key,value}]` 或对象映射 `{key: value}`；损坏/非数组回退 `[]`；value 转字符串 | 无 |
| `VariablesCodec.Serialize(variables)` | `IEnumerable<VariableItem>` | `string` | JSON 数组 `[{key,value}]` | 无 |

#### 5.10.2 JSONPath 与提取

| 方法 | 入参 | 返回 | 行为 | 错误码 |
|------|------|------|------|--------|
| `JsonPathEvaluator.Query(data, expression)` | `object? data`, `string expression` | `object?` | 支持 `$`、`.property`、`['key']`/`["key"]`、`[index]`；禁止 `..`、`*`、过滤表达式、切片、多下标、负数下标、转义引号键 | `TP_JSONPATH_BAD_START`, `TP_JSONPATH_UNSUPPORTED_SYNTAX`, `TP_JSONPATH_NOT_OBJECT`, `TP_JSONPATH_PROPERTY_NOT_FOUND`, `TP_JSONPATH_NOT_ARRAY`, `TP_JSONPATH_INDEX_OUT_OF_RANGE` |
| `JsonPathEvaluator.ValueToVariable(value)` | `object? value` | `string` | string 原样；number/boolean → 字符串；null → `"null"`；对象/数组 → JSON 字符串；undefined → `""` | 无 |
| `JsonPathEvaluator.ExtractByRules(body, rules)` | `string body`, `IReadOnlyList<ExtractRule> rules` | `IReadOnlyList<ExtractionHit>` | 仅处理 `Enabled != false` 且 path/variable 非空的规则；JSON 解析失败→所有规则 `Ok=false, Error="响应不是合法 JSON"`；逐条校验/查询，失败记 `Error` 且不抛出；成功返回 `Value`（`ValueToVariable`） | 不抛出；错误写入 `ExtractionHit.Error`（对应 `TP_JSONPATH_INVALID_JSON`、`TP_JSONPATH_VARIABLE_REQUIRED`、`TP_JSONPATH_EXPRESSION_REQUIRED` 或 `Query` 所列 JSONPath 错误码的默认消息） |

#### 5.10.3 Cookie 罐

| 方法 | 入参 | 返回 | 行为 | 错误 |
|------|------|------|------|------|
| `CookieJarCodec.Empty()` | — | `CookieJar` | `{Enabled=true, Items=[]}` | 无 |
| `CookieJarCodec.ParseJson(raw)` | `string? raw` | `CookieJar` | 解析 `{enabled,items:[StoredCookie]}`；损坏/非对象回退空罐；过滤 name 空条目；`path` 缺省 `/`、`hostOnly` 缺省 true、`domain` 小写、`expires` 非有限数→null | 无 |
| `CookieJarCodec.Serialize(jar)` | `CookieJar jar` | `string` | `{enabled,items:[...]}`（过滤 name 空条目） | 无 |
| `CookieJarCodec.ApplySetCookie(jar, line, requestUrl, now?)` | `CookieJar`, `string line`, `string requestUrl`, `DateTimeOffset? now = null` | `CookieJar` | `enabled=false` 原样返回；解析首段 `name=value`（非法忽略）；默认 `path` 为请求路径最后 `/` 前、`domain=请求 host`、`hostOnly=true`、`secure=false`、`expires=null`；`Path` 以 `/` 开头覆盖；`Domain` 去前导 `.` 小写且须匹配请求 host（否则忽略该条）、匹配则 `hostOnly=false`；`Max-Age` 优先于 `Expires`：合法数值 → `expires=now+seconds*1000`，≤0 删除该条；`Expires` 可解析且 ≤now 删除、否则作为过期时间；按 `name+hostOnly/domain/path` 身份覆盖；写入后过滤过期条目 | 无 |
| `CookieJarCodec.MergeSetCookies(jar, events, now?)` | `CookieJar`, `IReadOnlyList<SetCookieEvent>`, `DateTimeOffset? now = null` | `CookieJar` | 依次 `ApplySetCookie` | 无 |
| `CookieJarCodec.BuildCookieHeader(jar, requestUrl, now?)` | `CookieJar`, `string requestUrl`, `DateTimeOffset? now = null` | `string` | `enabled=false` 或 URL 无效返回空串；过滤未过期、secure 仅 https、hostOnly 精确 host 否则域名后缀匹配、path 前缀匹配；按 path 长度降序、name 升序；拼接 `name=value; ...` | 无 |

#### 5.10.4 Content-Type、响应格式化与文本搜索

| 方法 | 入参 | 返回 | 行为 | 错误码 |
|------|------|------|------|--------|
| `ContentTypeHelper.GetMediaType(contentType)` | `string?` | `string` | 取 `;` 前部分 trim 小写；null→"" | 无 |
| `ContentTypeHelper.IsTextContentType(contentType)` | `string?` | `bool` | 空、`text/*`、`application/json` 或 `+json`、`application/xml`/`application/xhtml+xml` 或 `+xml`、`application/javascript`/`application/x-javascript`、`application/x-www-form-urlencoded`、`application/graphql`/`application/graphql-response+json` 为文本，否则二进制 | 无 |
| `ContentTypeHelper.GetBodyKind(contentType)` | `string?` | `ResponseBodyKind` | `json`→Json；`xml`/`xhtml`/`+xml`→Xml；`text/html`→Html；`IsTextContentType` 其余→Text；否则 Binary | 无 |
| `ContentTypeHelper.ExtensionForContentType(contentType)` | `string?` | `string` | 按 `src/shared/contentType.ts:17-41` 映射表（pdf/zip/gz/bin/png/jpg/gif/webp/svg/xls/xlsx/doc/docx；image/* → 子类型；其余 bin） | 无 |
| `ContentTypeHelper.BinaryHistoryNote(contentType, sizeBytes)` | `string?`, `long` | `string` | `[二进制响应 <mediaType 或 application/octet-stream>，<N> 字节]` | 无 |
| `ResponseBodyFormatter.LooksLikeJson(text)` / `LooksLikeXml(text)` | `string` | `bool` | 去空白后首尾 `{...}`/`[...]`，或首尾 `<...>` | 无 |
| `ResponseBodyFormatter.PresentBody(text, pretty)` | `string`, `bool pretty` | `BodyPresentation(Text, Language, Error?)` | 语言 JSON/XML/text；pretty=true 时 JSON 解析失败回退原文；XML 失败返回原文 + `Error`；`Language` ∈ `json`/`xml`/`text` | 无（XML 错误写入 `BodyPresentation.Error`） |
| `XmlFormatter.Format(input)` | `string` | `string` | XML 2 空格缩进（文本节点 ≤80 字符且无换行时内联）；空/引号未闭合/标签未闭合/不匹配抛 `TinyPostException` | `TP_FORMAT_XML_INVALID` |
| `TextSearch.FindSpans(text, query)` | `string text`, `string query` | `IReadOnlyList<TextSpan(From,To)>` | query 为空返回空；大小写不敏感不重叠匹配 | 无 |
| `TextSearch.IndexToPos(text, offset)` | `string`, `int` | `TextPos(Line, Ch)` | 0 基行/列（越界钳制） | 无 |
| `ByteSizeFormatter.Format(bytes)` | `long` | `string` | `<1024` → `N B`；`<1024*1024` → `x.x KB`；否则 `x.x MB`；非法负数→`0 B` | 无 |

#### 5.10.5 cURL 与 Postman 解析

| 方法 | 入参 | 返回 | 行为 | 错误码 |
|------|------|------|------|--------|
| `CurlParser.Parse(command)` | `string command` | `ParsedCurl { HttpMethod Method; string Url; IReadOnlyList<HeaderItem> Headers; string Body; BodyMode BodyMode; IReadOnlyList<FormField> FormFields; IReadOnlyList<UrlEncodedField> UrlEncodedFields; bool Insecure; AuthConfig Auth }` | 词法（单/双引号、反斜杠续行、`\n\r\t\"\\\$` 与反引号转义、短选项合并）→ 支持 `-X/--request`、`-H/--header`、`-d/--data/--data-ascii`、`--data-raw/--data-binary`、`--data-urlencode`、`-F/--form`（`@file`、`;type=`、`;filename=`）、`-u/--user`、`-A/--user-agent`、`-e/--referer`、`-b/--cookie`、`--url`、`-G/--get`、`-k/--insecure`、`-m/--max-time`、`--connect-timeout`、`-o/--output` 与常见无值选项忽略；映射规则与 `src/shared/curl.ts:258-500` 等价（-d 数据：-G/GET 拼到 URL query，否则 urlencoded 可解析则拆字段，否则 raw + 补 `Content-Type: application/x-www-form-urlencoded`；-F→form-data；-u→basic；-k→Insecure=true；未指定方法有 body→POST 否则 GET）；解析后方法须属 HttpMethod 七值 | `TP_IMPORT_CURL_EMPTY`, `TP_IMPORT_CURL_NOT_CURL`, `TP_IMPORT_CURL_SYNTAX`, `TP_IMPORT_CURL_UNSUPPORTED_OPTION`, `TP_IMPORT_CURL_OPTION_VALUE_REQUIRED`, `TP_IMPORT_CURL_NO_URL`, `TP_IMPORT_CURL_MULTIPLE_URLS`, `TP_IMPORT_CURL_CONFLICT`, `TP_IMPORT_CURL_UNSUPPORTED_SYNTAX`, `TP_IMPORT_CURL_INVALID_ARG`, `TP_IMPORT_METHOD_UNSUPPORTED` |
| `CurlBuilder.Build(input)` | `CurlExportInput { HttpMethod Method; string Url; IReadOnlyList<HeaderItem> Headers; string Body; BodyMode BodyMode; IReadOnlyList<FormField> FormFields; IReadOnlyList<UrlEncodedField> UrlEncodedFields }` | `string` | 生成 `curl -X METHOD 'url'` + `-H` + 视 bodyMode 输出 `-F`/`--data-urlencode`/`--data-raw`；shell 单引号转义（`'`→`'\''`）；GET/HEAD 不输出体；multipart/urlencoded 模式移除 `Content-Type` 头；禁用/空 key 行跳过 | 无 |
| `CurlBuilder.ShellQuote(value)` | `string` | `string` | 单引号包裹并转义 | 无 |
| `PostmanParser.ParseCollection(rawJson)` | `string` | `PostmanCollectionImport` | 与 `src/renderer/src/lib/postmanImport.ts:224-263` 等价：集合名缺省「导入的 Collection」、递归文件夹名 ` / ` 拼接、缺名「未命名请求」、method 大写校验、url 字符串/对象（raw 优先；protocol+host+path+query）、headers（有 key；disabled→enabled=false）、body raw/urlencoded/formdata、auth bearer/basic/apikey 继承集合 auth；无请求报错 | `TP_IMPORT_INVALID_JSON`, `TP_IMPORT_UNRECOGNIZED`, `TP_IMPORT_POSTMAN_UNRECOGNIZED`, `TP_IMPORT_POSTMAN_IS_ENVIRONMENT`, `TP_IMPORT_POSTMAN_EMPTY`, `TP_IMPORT_METHOD_UNSUPPORTED` |
| `PostmanParser.ParseEnvironment(rawJson)` | `string` | `PostmanEnvironmentImport` | 与 `src/renderer/src/lib/postmanImport.ts:277-304` 等价：拒绝 collection 文件；读 name（缺省「导入的环境」）、values 中 enabled!==false 且 key 非空变量 | `TP_IMPORT_INVALID_JSON`, `TP_IMPORT_POSTMAN_ENV_IS_COLLECTION`, `TP_IMPORT_POSTMAN_ENV_UNRECOGNIZED` |

#### 5.10.6 请求体构造、元数据、排序、URL 查询与 Auth

| 方法 | 入参 | 返回 | 行为 | 错误码 |
|------|------|------|------|--------|
| `MultipartBuilder.Build(parts, preferredBoundary?)` | `IReadOnlyList<MultipartPart { string Name; byte[] Data; string? FileName; string? ContentType }>`, `string? preferredBoundary` | `MultipartBuild { byte[] Body; string ContentType; string Boundary }` | boundary 缺省 `TinyPost`+12 字节随机 hex；与部件名/文件名/内容冲突时重试至多 4 次；`name` 空报错；`Content-Disposition` 转义（去 `\r\n`、`"`→`%22`）；文件部件含 filename 与 Content-Type（缺省 `application/octet-stream`） | `TP_REQUEST_MULTIPART_FIELD_NAME_EMPTY`, `TP_REQUEST_MULTIPART_BOUNDARY_CONFLICT` |
| `MultipartBuilder.ApplyContentType(headers, contentType)` | `IEnumerable<HeaderItem>`, `string` | `IReadOnlyList<HeaderItem>` | 移除已有 `Content-Type`（大小写不敏感），追加新头 | 无 |
| `UrlEncodedBuilder.Encode(fields)` | `IEnumerable<UrlEncodedField>` | `string` | `encodeURIComponent` 后用 `+` 表示空格；空 key 只输出值；`key=value` 以 `&` 连接 | 无 |
| `UrlEncodedBuilder.ParseBody(body)` | `string` | `IReadOnlyList<UrlEncodedField>?` | 单行、含 `=`、非 `{`/`[`/`<` 开头时按 form 解析，返回字段；否则 null（`src/shared/urlencoded.ts:16-29`） | 无 |
| `UrlEncodedBuilder.ApplyContentType(headers)` | `IEnumerable<HeaderItem>` | `IReadOnlyList<HeaderItem>` | 移除并设置 `Content-Type: application/x-www-form-urlencoded` | 无 |
| `RequestMetaCodec.Default()` | — | `RequestMeta` | `{Raw, [], [], [], RunEnabled=true}` | 无 |
| `RequestMetaCodec.Parse(rawJson)` | `string?` | `RequestMeta` | 解析 `meta` JSON（camelCase）；字段类型容错（`type` 非 file→text；`enabled` 非 false→true；`bodyMode` 仅 form-data/urlencoded，其余 raw；`runEnabled` 仅 false→false）；损坏/非对象→Default | 无 |
| `RequestMetaCodec.Serialize(meta)` | `RequestMeta` | `string` | JSON `{bodyMode, formFields(压缩空行，保留 disabled), urlencodedFields(同), extractors(同), runEnabled}`；camelCase | 无 |
| `RequestOrder.BackfillSortOrder(rows)` | `IReadOnlyList<RequestOrderRef { long Id; long? CollectionId }>` | `IReadOnlyList<AssignedRequestOrder { Id, CollectionId, SortOrder }>` | 按集合分组，组内 `id ASC` 分配 0..n-1 | 无 |
| `RequestOrder.InsertIdAfter(ids, afterId, newId)` | `IReadOnlyList<long>`, `long`, `long` | `IReadOnlyList<long>` | afterId 不在列表则追加末尾 | 无 |
| `RequestOrder.MoveId(ids, activeId, overId)` | `IReadOnlyList<long>`, `long`, `long` | `IReadOnlyList<long>` | 把 activeId 移到 overId 当前位置；无效 id 原样返回副本 | 无 |
| `RequestOrder.Compare(a, b)` | `(int SortOrder, long Id)` 对 | `int` | `sort_order` 升序、`id` 升序 | 无 |
| `QueryBuilder.SplitUrl(url)` | `string` | `SplitUrlResult { string Base; string Query; string Hash }` | 分离 `#` 与 `?` | 无 |
| `QueryBuilder.ParseQuery(query)` | `string` | `IReadOnlyList<QueryItem>` | 按 `&` 拆分；首 `=` 分 key/value；`+`→空格并 `decodeURIComponent`（失败保留原值）；无 `=` → value 空；全 enabled=true | 无 |
| `QueryBuilder.QueryFromUrl(url)` | `string` | `IReadOnlyList<QueryItem>` | 解析 query + 末尾追加空行 | 无 |
| `QueryBuilder.WithTrailingEmpty(items)` | `IEnumerable<QueryItem>` | `IReadOnlyList<QueryItem>` | 过滤中间空行并在末尾保证一个空行 | 无 |
| `QueryBuilder.BuildUrl(url, params)` | `string`, `IReadOnlyList<QueryItem>` | `string` | 仅启用且 key.trim 非空参数；含 `{{`/`}}` 的片段不编码，其余 `encodeURIComponent`；`base?qs#hash` | 无 |
| `QueryBuilder.MergeQueryFromUrl(url, previous)` | `string`, `IReadOnlyList<QueryItem>` | `IReadOnlyList<QueryItem>` | 以 URL query 为准合并，保留 previous 中被禁用且 URL 未出现的 key | 无 |
| `QueryBuilder.ParseQueryJson(raw)` | `string?` | `IReadOnlyList<QueryItem>?` | 解析 query JSON 数组；空/`[]`/损坏/非数组→null；结果补空行 | 无 |
| `QueryBuilder.SerializeQuery(items)` | `IEnumerable<QueryItem>` | `string` | 过滤 `key.trim() \|\| value \|\| enabled===false` 后 JSON 序列化 | 无 |
| `AuthApplier.Apply(headers, auth, variables)` | `IReadOnlyList<HeaderItem>`, `AuthConfig`, `IReadOnlyDictionary<string,string>` | `IReadOnlyList<HeaderItem>` | `bearer`：token 渲染后 trim 非空 → 覆盖 `Authorization: Bearer <token>`；`basic`：总是覆盖 `Authorization: Basic base64(utf8(user:pass))`；`apikey`：key 渲染后 trim 缺省 `X-API-Key`，value 渲染后非空 → 覆盖该头；`none` 不变；同名头大小写不敏感替换 | 无 |
| `AuthApplier.ParseJson(raw)` | `string?` | `AuthConfig` | 解析 auth JSON；损坏/无 type → `{None}` | 无 |
| `AppPaths.GetDefaultDataDirectory()` / `GetDefaultDatabasePath()` | — | `string` | Windows `%APPDATA%\\tinypost`；Linux `$XDG_CONFIG_HOME/tinypost` 否则 `$HOME/.config/tinypost`；库文件 `tinypost.db` | 无 |

### 5.11 平台端口 `IFileDialogService`（由双端壳实现注入）

```csharp
namespace TinyPost.Core.Abstractions;

public interface IFileDialogService
{
    Task<string?> OpenFileAsync(OpenFileDialogOptions? options = null, CancellationToken cancellationToken = default);
    Task<string?> SaveFileAsync(SaveFileDialogOptions? options = null, CancellationToken cancellationToken = default);
}

public sealed record FileDialogFilter(string Name, IReadOnlyList<string> Extensions);
public sealed record OpenFileDialogOptions(string? Title = null, IReadOnlyList<FileDialogFilter>? Filters = null);
public sealed record SaveFileDialogOptions(string? Title = null, string? SuggestedFileName = null, IReadOnlyList<FileDialogFilter>? Filters = null);
```

| 方法 | 入参 | 返回 | 行为与校验 | 错误码 | 事务 / 取消 |
|------|------|------|-----------|--------|-------------|
| `OpenFileAsync` | `OpenFileDialogOptions?`（Title/Filters） | `Task<string?>`（选中路径；取消返回 null） | 由平台壳调用原生文件打开对话框（WinUI 3 `FileOpenPicker` / Avalonia `StorageProvider.OpenFilePickerAsync`）；Core 不使用该接口（App.Shared 使用） | 无（取消返回 null，不是错误） | 用户取消返回 null；壳层异常转为 UI 提示 |
| `SaveFileAsync` | `SaveFileDialogOptions?`（Title/SuggestedFileName/Filters） | `Task<string?>`（目标路径；取消返回 null） | 由平台壳调用原生保存对话框；不自动写文件（文件内容由 Core `SaveTextFileAsync`/`SaveBytesFileAsync`/`SaveBinaryResponseAsync`/`BackupDatabaseAsync` 写入） | 无 | 取消返回 null |

> 各场景过滤器与默认文件名见 [tinypost-client-ui-contract.md](tinypost-client-ui-contract.md) §2。

## 6. 变更摘要（changelog 节）

### 6.1 与基线 v0.2.0 Electron IPC 契约（`api-tinypost.md` v1.1）的映射

> 基线 27 个 IPC 通道（`{http: 2, db: 19, dialog: 6}`）全部有对应新服务方法；IPC 通道形态本身被取代（不再作为契约形态）。

| 基线 IPC 通道 | 新服务方法 | 形态变化 / 说明 |
|--------------|-----------|----------------|
| `http:send` | `IHttpService.SendAsync`（传输）；`IRequestExecutionService.PrepareAsync` + `SendAsync`（渲染+编排） | IPC 拆分为「传输」与「执行编排」两层；新增参数校验错误码；返回 DTO 强类型 |
| `http:cancel` | `IHttpService.Cancel` + `CancellationToken` | 仍按 requestId；同 id 重发取消旧请求 |
| `db:saveHistory` | `IHistoryService.AppendAsync` | 改为 `HistoryAppendInput` 强类型；二进制占位规则内聚；仅由执行服务/测试调用 |
| `db:listHistory` | `IHistoryService.ListAsync(limit = 50)` | 返回 `HistoryEntry`（解析 JSON 列，含派生 HistoryStatus） |
| `db:clearHistory` | `IHistoryService.ClearAsync` | 行为不变（物理删除全部） |
| `db:ensureDefaultEnvironment` | `IEnvironmentService.EnsureDefaultEnvironmentAsync` | 行为不变（默认「本地」+ 默认变量 + 激活） |
| `db:listEnvironments` | `IEnvironmentService.ListAsync` | 返回 `EnvironmentInfo`（含解析后的 Variables/Tls/Cookies） |
| `db:setActiveEnvironment` | `IEnvironmentService.SetActiveAsync` | 事务先清后置（INV-01）；目标不存在报 `TP_ENV_NOT_FOUND` |
| `db:upsertEnvironment` | `IEnvironmentService.SaveAsync` | 强类型 `SaveEnvironmentInput`；名称唯一冲突显式错误码；`MakeActive` 同事务 |
| `db:deleteEnvironment` | `IEnvironmentService.DeleteAsync` | 保留「至少保留一个环境」守卫 + 自动接替激活（INV-06） |
| `db:listCollections` | `ICollectionService.ListAsync` | 按 id DESC；返回 `CollectionInfo` |
| `db:createCollection` | `ICollectionService.CreateAsync` | 名称 trim 非空校验 |
| `db:renameCollection` | `ICollectionService.RenameAsync` | 名称 trim 非空 + 目标存在校验 |
| `db:deleteCollection` | `ICollectionService.DeleteAsync` | 事务级联删除请求项（INV-04） |
| `db:listSavedRequests` | `ICollectionService.ListRequestsAsync(collectionId?)` | 返回 `SavedRequest`（解析 headers/query/auth/meta） |
| `db:saveRequest` | `ICollectionService.SaveRequestAsync` | 强类型 `SaveRequestInput`；新增 `InsertAfterId` 复制路径；事务重排（INV-02） |
| `db:renameSavedRequest` | `ICollectionService.RenameRequestAsync` | 名称 trim 非空 + 目标存在校验 |
| `db:deleteSavedRequest` | `ICollectionService.DeleteRequestAsync` | 目标存在校验；物理删除 |
| `db:reorderSavedRequests` | `ICollectionService.ReorderRequestsAsync` | 列表一致性校验 + 单事务 0..n-1（INV-02） |
| `db:getSettings` | `ISettingsService.GetAsync` | 返回 `AppSettings`（非法值回退默认） |
| `db:saveSettings` | `ISettingsService.SaveAsync` | 新增 timeoutMs 范围校验 `TP_SETTINGS_TIMEOUT_INVALID` |
| `dialog:saveResponse` | UI 组合：`IFileDialogService.SaveFileAsync` + `IImportExportService.SaveTextFileAsync` | 对话框与文件写入解耦；默认文件名规则见 UI 契约 |
| `dialog:saveBinaryResponse` | `IHttpService.SaveBinaryResponseAsync` + `IFileDialogService.SaveFileAsync` | 二进制缓存归 `IHttpService`；无缓存返回 false |
| `dialog:pickFile` | `IFileDialogService.OpenFileAsync` | 平台壳实现；Core 不再管理对话框 |
| `dialog:saveText` | `IFileDialogService.SaveFileAsync` + `IImportExportService.SaveTextFileAsync` | 用于导出集合/环境 JSON |
| `dialog:backupDatabase` | `IFileDialogService.SaveFileAsync` + `IImportExportService.BackupDatabaseAsync` | `BackupAction.Backup`；备份逻辑归 Core |
| `dialog:restoreDatabase` | `IFileDialogService.OpenFileAsync` + `IImportExportService.RestoreDatabaseAsync` | `BackupAction.Restore`；覆盖确认由 UI 执行；失败回滚 |
| 渲染层纯函数（vars/prepare/auth/query/jsonpath/cookies/contentType/multipart/urlencoded/curl/postman/portable/requestMeta/requestOrder/textSearch/xml） | `TinyPost.Core.Utilities` 同名能力 + 范围扩展 | 全部移植为 C# 纯函数静态类；新增 `QueryBuilder`/`AuthApplier`/`ResponseBodyFormatter`/`VariablesCodec`/`PostmanParser`/`CurlBuilder` 公开面（§5.10） |

### 6.2 新增的核心能力（相对基线契约）

| 能力 | 说明 | 对应方法 |
|------|------|---------|
| 执行编排服务化 | 单请求发送编排（渲染→发送→历史→Cookie/提取回写）与集合运行编排（串行、停止条件、中止保留、摘要）下沉 Core | `IRequestExecutionService.SendAsync`、`ICollectionRunService.RunAsync` |
| 集合运行结果/进度 DTO | `RunStepResult`（含 `ExtractionHits` 支撑「提取结果查看」）、`RunProgressEvent`、`CollectionRunResult`、摘要文案 | `RunAsync` |
| 导入导出服务化 | `ParseImportJsonAsync`/`ParseImportFileAsync`/`ApplyImportAsync` 统一识别（Postman Collection/Environment、便携 JSON）；`ExportCollectionJsonAsync`/`ExportEnvironmentJsonAsync` 文本导出；`SaveTextFileAsync`/`SaveBytesFileAsync` | `IImportExportService` |
| 备份/恢复文件编排 | 整库备份落盘复制、恢复校验/安全备份/失败回滚/兼容迁移 | `BackupDatabaseAsync`、`RestoreDatabaseAsync` |
| 强类型 DTO 与派生状态 | `SavedRequest`/`EnvironmentInfo`/`HistoryEntry`/`AppSettings` 及 `EnvironmentStatus`/`HistoryStatus`/`RunEnabledFlag` 派生属性；枚举池登记三个运行态枚举与 `postman-environment` | §3.4.1、§5.1 |
| 统一错误码 | 全部业务错误码全局唯一表 + `TinyPostException` | §3.4.2 |
| 纯函数工具公开面 | 供双端 ViewModel 预览/格式化/搜索/复制 cURL 直接复用 | §5.10 |

### 6.3 被取代 / 移除的接口形态

| 基线形态 | 处置 | 替代 |
|----------|------|------|
| Electron IPC 通道 `http:` / `db:` / `dialog:`（27 个） | 移除 | `TinyPost.Core` 公开 C# 服务接口（§5） |
| `contextBridge` preload 白名单 / `window.tinypost` | 移除 | 双端仅引用 `TinyPost.App.Shared` → `TinyPost.Core` |
| 主进程独占 sql.js WASM 数据库 | 移除 | `TinyPost.Core.Storage`（Microsoft.Data.Sqlite，平台无关库内实现） |
| 主进程 Node http/https | 移除 | `TinyPost.Core.Http`（`HttpClient`/`SocketsHttpHandler`） |
| 主进程 `dialog.*` 直接返回业务结果（saveResponse/backup/restore） | 移除 | `IFileDialogService` 仅返回路径（null=取消）；文件写入/备份/恢复归 Core 服务 |
| 渲染进程 `lib/*` 业务纯函数（vars/prepare/query/auth/collectionRun/postmanImport/importFile/format） | 移除 | `TinyPost.Core.Utilities` 与 `IRequestExecutionService`/`ICollectionRunService`/`IImportExportService` |

### 6.4 变更类型词汇表与版本号规则

**变更类型词汇表**（同 `d3-api.md`）：`initial`、`structural`、`table_added`/`table_changed`、`field_added`/`field_changed`/`field_removed`、`enum_added`/`enum_value_added`/`enum_value_changed`、`interface_added`/`interface_changed`/`interface_removed`、`state_added`/`state_changed`/`flow_added`/`flow_changed`、`rule_added`/`rule_changed`、`event_added`/`event_changed`。

**版本号规则**：`v{major}.{minor}`；major 变更=不兼容的接口/数据模型/错误码语义变更；minor 变更=向后兼容的新增（新方法/DTO 可选字段/新错误码）。每次变更在本节追加版本行并更新文档头「版本/最后更新」。

**变更记录表**

| 版本 | 日期 | 变更类型 | 目标节号 | 变更说明 |
|------|------|---------|---------|---------|
| v1.0 | 2026-12-19 | `initial` | §1-§6 | 新模块 `tinypost-client` 共享核心库契约首版：C# 服务接口 8 组 + 纯函数工具 12 组 + 平台端口 1 组；覆盖 v0.2.0 全部 27 IPC 通道与渲染层纯函数能力；5 表 schema/JSON 列/便携 JSON/默认路径兼容清单；跨聚合不变量 INV-01~07；错误码全局表 |
| v1.0（相对基线 v0.2.0 IPC 契约 `api-tinypost.md` v1.1） | 2026-12-19 | `structural` / `interface_changed` / `enum_added` / `rule_added` | §3.4.1、§5、§6.1 | Electron IPC 27 通道形态整体被 C# 进程内服务接口取代（映射见 §6.1）；枚举新增 `RequestExecutionStatus`、`CollectionRunStatus`、`RunStepStatus`，`ImportFormat` 增加 `postman-environment`；新增执行编排/集合运行/导入导出/备份恢复/纯函数工具公开契约；数据表与 JSON 结构零变更（兼容） |
| v1.0（相对基线 v0.2.0 IPC 契约 `api-tinypost.md` v1.1） | 2026-12-19 | `rule_added` | §3.4.2、§3.4.3、§5 | 新增统一错误码体系（`TP_<AREA>_<CODE>`，全局唯一表）；新增 `ISettingsService.SaveAsync` timeoutMs 范围校验、环境/集合/请求项不存在显式错误码、`RunAsync` 单飞与取消结果语义；请求级 TLS 覆盖保留为 `SendRequestInput.TlsOverride` |

### 6.5 被取代的旧设计决策标注

- D-01 Electron 32、D-02 sql.js、D-03 Vite 5、D-04 主进程 Node http/https、D-06 contextBridge IPC、D-07 Electron 麒麟启动器已由 D1 AA v3.0 与知识库 `design-decisions`（D-13~D-21）取代；本契约的 IPC 映射仅用于行为对照与变更摘要，不再作为目标接口形态。

## 附录A：D3 Step 6 全局自检结果（机械自检 M1~M5 + 逐条核查）

### A.1 机械自检表（引擎分册 M1~M5 等价映射 + 栈适配 M1~M5）

| 编号 | 自检项（引擎分册） | 等价映射 / 检查方式 | 结果 | 证据 |
|------|------------------|-------------------|------|------|
| M1 | 章节结构完整 | 按栈模板 §2 六章核对：1 概述（1.1-1.5）/ 2 跨聚合（2.1-2.3）/ 3 应用基础设施（3.1-3.4）/ 4 数据模型（4.1-4.4）/ 5 接口清单（5.1-5.11）/ 6 变更摘要（6.1-6.5）全部存在 | ✅ 通过 | 本文件目录结构 |
| M2 | 接口路径格式 `/domain/resource/action` | **等价映射（C# 进程内 API）**：无 HTTP 路径/JSON 包络；检查全部服务方法均以 `namespace + I*Service.Method` 声明且含入参/返回/错误码/事务/取消并发语义 | ✅ 通过（等价） | §3.1、§5.2-§5.11 |
| M3 | 枚举引用有定义且无重复 | 将本文引用的 13 个枚举逐一对照 `03-common-enums.md` / `04-business-enum.md`；无内联重定义 | ✅ 通过 | §3.4.1（13/13 有定义） |
| M4 | 占位符残留 | 🔒 必填章节无 `{按需填写}` / TODO / 未替换占位符 | ✅ 通过 | 全文扫描无命中 |
| M5 | 变更记录 | 第 6 章 changelog 节存在且含 v1.0 本次更新行与相对基线变更记录 | ✅ 通过 | §6.4 变更记录表 |

| 编号 | 自检项（栈适配 M1~M5） | 通过标准 | 结果 | 证据 |
|------|---------------------|---------|------|------|
| 栈 M1 | 每张表/每个字段都有中文注释与类型 | 5 张表逐列列出 列名/类型/约束默认值/中文说明；JSON 列子结构逐字段列出类型与说明 | ✅ 通过 | §4.1.2-§4.1.5 |
| 栈 M2 | 每个接口方法有入参、返回、错误码、事务/取消语义 | §5.2-§5.11 每个方法表格均含「入参/返回/行为与校验规则/错误码/事务边界/取消·并发」六列且无空缺；纯函数工具列出错误与纯函数/并发说明 | ✅ 通过 | §5.1-§5.11 方法表 |
| 栈 M3 | 枚举均引用枚举池（引用清单完整） | 枚举引用清单 13 个枚举逐一标注来源池与持久化值，无内联枚举值重定义 | ✅ 通过 | §3.4.1 |
| 栈 M4 | D4 PageSpec 的每个 Action 都能映射到至少一个 Core 服务方法（双向可追溯） | D4 PageSpec 尚未生成：以 D1 FL 36 个菜单项 + PRD 功能点作为 Action 需求基线，已在配套 `tinypost-client-ui-contract.md` §4 建立 FL 菜单 36/36 → Action → Core 方法映射与反向覆盖表；D4 生成后逐项对齐 | ✅ 通过（前置矩阵已覆盖，待 D4 复核） | `tinypost-client-ui-contract.md` §4 |
| 栈 M5 | 数据兼容项逐项写明且与 `src/main/db.ts`、`src/shared/portable.ts` 一致 | 5 表列名/类型/默认值、JSON 列结构、`PORTABLE_VERSION=1` 三 kind、默认路径、迁移补列逐项列出并标注来源行号 | ✅ 通过 | §3.4.4、§4.1.2-§4.1.6、§4.3.5 |

### A.2 逐条核查（栈模板必填项 / 逐章检查项，按产品形态等价映射）

| 章节/项 | 结果 | 说明与证据 |
|--------|------|-----------|
| CH1-001 业务背景三要素（问题/角色/价值） | ✅ | §1.1 |
| CH1-002/003 边界做什么/不做什么 | ✅ | §1.2 |
| CH1-004 设计决策（决策点/选择/理由） | ✅ | §1.3（11 条） |
| CH1-005 混合模式声明 | ✅ | §1.3 第 9 条、§4.1.1（全自管 SELF_MANAGED，无托管数据） |
| CH1-006 领域对象总览（标注角色） | ✅ | §1.4（聚合根/实体/值对象/子流程/过程数据） |
| CH1-007 子流程表（触发条件+所属聚合根/编排） | ✅ | §4.3.1-§4.3.4（触发条件、输入/输出/写入对象；跨聚合编排显式声明无父聚合根，沿用基线偏差声明） |
| CH1-008/009 关联领域对象表/无服务集成关系对象 | ✅ | §1.4/§4.4（无关联领域对象） |
| CH1-010 上下游集成关系 | ✅ | §1.5 |
| CH1-011/012 上下文映射说明无技术实现词/同步方向正确 | ✅ | §1.5（关系模式 + 集成方式） |
| CH2-001 聚合根关系图 | ✅ | §2.1 |
| CH2-002 跨聚合根不变量 | ✅ | §2.2（INV-01~07） |
| CH2-003 跨聚合根编排 | ✅ | §2.3 |
| CH2-004 跨聚合一致性（领域事件+MQ 为 Web 形态；本项目等价：事务化 SQL+串行编排） | ✅（等价） | §2.3、§4.4 |
| CH3-001~004 基础路径/POST/Result 包装/三级路径 | ✅（等价映射） | 单机 C# 进程内 API：无 HTTP 路径/POST/Result 包装；§3.1 规范（namespace + I*Service.Method + DTO） |
| CH3-005 operList 规则 | N/A | 单机桌面无 operList/状态驱动操作按钮列表；页面 Action 映射见 UI 契约 |
| CH3-006 权限守卫规则 | N/A（单用户豁免） | §3.3：单用户全功能、无权限分层（产品形态等价映射） |
| CH3-007 用户类型标注规则 | ✅ | §3.1/§3.3（单一用户类型 API 调试者，统一豁免） |
| CH3-008/009 依赖方/被依赖方表 | ✅ | §3.2 |
| CH3-010~012 角色定义/操作权限矩阵/数据权限规则 | ✅ | §3.3 |
| CH3-013/014 枚举引用清单/来源池 | ✅ | §3.4.1 |
| CH3-015 错误码定义（含权限拒绝错误码） | ✅（权限拒绝码 N/A） | §3.4.2 全局唯一错误码表；无权限拒绝分支（§3.3） |
| CH3-016 配置项 | ✅ | §3.4.3（AppSettings 默认值与约束） |
| CH4-001 混合模式声明表 | ✅ | §4.1.1（全自管） |
| CH4-002 表结构组合 | ✅ | §4.1.1、§4.1.6 |
| CH4-003/004 领域对象角色/对象关系 | ✅ | §1.4、§4.1、§2.1 |
| CH4-005a~e 审计字段/乐观锁/软删除/业务编码/业务编号 | N/A | 本地工具：无审计人、无乐观锁、无软删除（TP-BR-10 物理删除）、无业务编码/编号；主键沿用 v0.2.0 `id`（数据兼容优先） |
| CH4-006 业务字段表 | ✅ | §4.1.2-§4.1.5 + §5.1 DTO 总表 |
| CH4-007 主键命名 `{module}_id` | N/A（兼容偏离说明） | 强制沿用 v0.2.0 列名 `id`（CORE-R2 数据兼容优先，不新增/改名） |
| CH4-008 主键类型 VARCHAR(32)/禁 AUTO_INCREMENT | N/A（兼容偏离说明） | 强制沿用 SQLite `INTEGER PRIMARY KEY AUTOINCREMENT`（v0.2.0 schema） |
| CH4-009 状态/分类/类型字段定义为枚举 | ✅ | §3.4.1、§4.2（派生/运行态枚举引用池） |
| CH4-010~013 枚举池核对/来源/无重复 | ✅ | §3.4.1（13 枚举全部来自池，无重复） |
| CH4-014~017 冗余字段 8 组/部门/冗余成组/数据溯源 | N/A | 本地工具无组织/伙伴/物料/币种等冗余字段，无外部数据溯源；冗余策略见 §4.1.1 |
| CH4-018 领域不变量 | ✅ | §2.2（INV-01~07）+ §4.1.7 |
| CH4-019 领域服务表 | ✅ | §4.1.8、§4.4 |
| CH4-020 业务规则常量表 | ✅ | §3.4.3 |
| CH4-021/022 标签池 | N/A | 无标签体系 |
| CH4-023/024 状态定义/流转 | ✅ | §4.1.7、§4.2 |
| CH4-025~027 审批类状态/驳回撤回/状态历史 | N/A | 无审批、无驳回撤回、无状态历史（单机工具无审计诉求） |
| CH4-028/029 子流程清单/I/O 契约 | ✅ | §4.3.1-§4.3.4 |
| CH4-030 子流程内部状态模型 | ✅ | §4.1.7、§4.2（运行态枚举） |
| CH4-031 子流程内部接口 | ✅ | §5.3、§5.6、§5.9 |
| CH4-032 子流程内部领域模型 | ✅ | §4.3.6 过程数据表 + §5.1 DTO 总表 |
| CH4-033 接口清单按三层模型分组 | ✅（等价映射） | 按 Core 服务接口分组 §5.2~§5.11 |
| CH4-034~036 管理接口/服务接口/workflow-callback | N/A（工作流无） | 无工作流/回调；服务接口即对外接口见 §5；管理接口概念不适用于 C# 库 |
| CH4-037 写操作接口权限范围 | ✅（单用户全功能） | §3.3 |
| CH4-038~040 动作接口/对应管理接口/独立 HTTP 端点 | N/A | 进程内 C# API 无动作接口/HTTP 端点概念 |
| CH4-041/042 服务依赖清单/与规格引用一致 | ✅ | §5.1 服务依赖清单、§4.4 复用规则 |
| CH4-043/044 请求参数表/分页参数 | ✅（无分页） | §5 每方法入参列；本地小数据，仅 `limit` 参数（默认 50），无 pageNum/pageSize |
| CH4-045/046 响应表/字典 key+value | ✅（等价） | §5 每方法返回列 + §5.1 DTO 总表；枚举返回 C# 枚举（标签引用枚举池） |
| CH4-047 operList | N/A | 同 CH3-005 |
| CH4-048 options 接口 | ✅（等价） | 选择器数据由 `ListAsync` 与枚举池常量提供（UI 契约 §4/§5） |
| CH4-049/050 枚举注释/不内联枚举值表 | ✅ | §3.4.1（仅引用池，不重定义） |
| CH4-051 业务规则 | ✅ | §1.3、§3.4.3、§4.1.7、§4.4（对应 PRD TP-BR-01~10） |
| CH4-052 跨接口复用规则 | ✅ | §4.4 跨接口复用规则表 |
| CH4-053 校验规则表 | ✅ | §5 各方法「行为与校验规则」列 |
| CH4-054 写操作权限校验规则 | N/A（单用户全功能） | §3.3 |
| CH4-055 错误码格式 | ✅（适配 `TP_<AREA>_<CODE>`） | §3.4.2（栈规约 §5 优先） |
| CH4-056 服务方法规格表 | ✅ | §5.2-§5.11 |
| CH4-057 触发来源仅用于审计日志 | N/A | 无审计日志 |
| CH4-058a~c 事务边界（Web 事务模板） | ✅（等价） | §5 每方法「事务边界」列（SQLite 单事务：激活互斥/级联/重排/备份恢复/环境增改） |
| CH4-059a/b MQ 发送 | N/A | 无 MQ |
| CH4-060~062 标签重建/diff | N/A | 无标签体系 |
| CH4-063 操作日志 | N/A（TP-BR-10） | 本地工具无操作日志诉求 |
| CH4-064 跨接口复用规则 | ✅ | §4.4 |
| CH4-065~070 枚举定义表/领域事件/MQ/businessType | N/A（枚举引用见 3.4.1） | 无领域事件/MQ；枚举引用见 §3.4.1 |
| CH4-071 仓储契约 | ✅（等价） | §4.4：不暴露独立仓储公共接口；Storage internal 直接参数化 SQL 封装 |
| CH4-072/073 关联域调用 | N/A | 单一业务上下文，无关联域 |
| CH5-001 对外服务清单 | ✅ | §5.1 + §5.2-§5.11 服务接口 |
| CH5-002/003 主数据/单据对外服务 | N/A | 非 Web 主数据/单据模块；对外服务=§5 服务接口 |
| CH5-004/005 SQL 清单/DDL | ✅ | §4.1.6 新建 DDL + 兼容迁移清单（v0.2.0 兼容，无新增 DDL） |
| CH5-006~018 字段 COMMENT/标准字段/主键/字符集/索引/扩展表/日志表 | N/A（表名与结构兼容优先） | SQLite 无 COMMENT/字符集/InnoDB；表/列/主键沿用 v0.2.0 schema；列中文说明见 §4.1.2-§4.1.5 |
| GL-001a 头日期≥changelog 最新日期 | ✅ | 头 2026-12-19 ≥ §6.4 2026-12-19 |
| GL-001b 必填章节非空 | ✅ | 六章齐全 |
| GL-002 选填/未填章节注明原因 | ✅ | N/A 项均在 A.1/A.2 注明原因 |
| GL-003 混合模式一致 | ✅ | 全自管一致（§1.3、§4.1.1） |
| GL-004 领域对象总览与第 4 章一致 | ✅ | §1.4 ↔ §4.1 |
| GL-005 子流程与第 4 章一致 | ✅ | §1.4 ↔ §4.3 |
| GL-006 关联领域对象与关联域调用一致 | ✅ | 均为无 |
| GL-007~012 角色/依赖方/接口路径/POST/Result 包装/权限校验 | ✅（等价） | 单用户全功能、C# 接口无 HTTP 路径/Result 包装，理由见 §3.1/§3.3；A.2 CH3 项 |
| GL-021~028 枚举引用/池/来源/去重 | ✅ | §3.4.1（13 枚举全部有来源池，无重复，无内联重定义） |
| GL-029~032 详情开关/子表开关/options/dict 批量 | N/A | Web 表单类检查项，本产品为单机工具 API，无 detail AO/dict 端点；等价选择器数据见 §5 与 UI 契约 |

**Step 6 结论**：引擎 M1~M5 等价检查全部通过；栈适配 M1~M5 全部通过；逐条核查无 ❌；N/A 项均有产品形态等价原因说明。**全局模板合规性检查：通过。**

## 附录B：并行的前端页面调用契约

双端页面（WinUI 3 / Avalonia）所需的调用契约、平台端口（`IFileDialogService`/`IClipboardService`）、FL 菜单 36 项 → Action → Core 服务方法映射矩阵、页面数据加载/刷新矩阵、错误处理与 DTO 绑定约定见 [tinypost-client-ui-contract.md](tinypost-client-ui-contract.md) v1.0。其变更记录见该文档 §7。
