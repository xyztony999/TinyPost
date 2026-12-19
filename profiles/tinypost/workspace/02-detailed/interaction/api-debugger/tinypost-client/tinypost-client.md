# TinyPost 客户端 PageSpec（交互设计文档）— tinypost-client

| 属性 | 值 |
|------|-----|
| 版本 | v1.0 |
| 状态 | 稳定 |
| 最后更新 | 2026-12-19 |
| 用户类型 | API 调试者 |
| 模块 | tinypost-client（Windows WinUI 3 + Linux Avalonia UI 11 双端原生客户端 + 共享核心库） |
| 信息来源 | [tinypost-client-api.md](../../api/tinypost-client-api.md) v1.0 + [tinypost-client-ui-contract.md](../../api/tinypost-client-ui-contract.md) v1.0（唯一信息来源）；[prd-tinypost-client.md](../../prd/prd-tinypost-client.md) v1.0；[04-business-enum.md](../../../01-solution/common-spec/04-business-enum.md)、[03-common-enums.md](../../../01-solution/common-spec/03-common-enums.md)；基线交互参照 `api-debugger/tinypost/tinypost.md` v1.1（只作行为参照，接口面已改为 Core 服务） |
| 组件规约 | `desktop-specs/01-component-mapping.md`、`03-ui-conventions.md`（墨水与纸令牌、双端组件映射、快捷键/可达性/离线纪律） |
| 说明 | `api-debugger/tinypost/tinypost.md`（v0.2.0 Electron 基线）保留为历史基线；本文件为模块 `tinypost-client` 的双端 PageSpec |

## 1. 模块元信息（FX-001~005）

| 项 | 值 |
|----|-----|
| 模块编码 | tinypost-client |
| App | TinyPost 双端原生桌面客户端（Windows x64 WinUI 3 / 银河麒麟桌面 V10 SP3 arm64 与通用 Linux x64 Avalonia UI 11）；单窗口，默认 1280×840，最小 960×640 |
| 业务类型 | 单机工具（本地数据资产生命周期管理 + 工具执行；无审批流、无 MQ、无多角色） |
| 页面类型 | **hybrid**（单窗口多区块 + 侧栏 Tab + 编辑器五 Tab + 模态框）叠加 **code** 交互（拖拽排序、等宽多行编辑、响应搜索高亮） |
| 用户类型 | API 调试者（唯一角色，全功能可见、无权限分层） |
| 顶栏 | 品牌标识 + 环境下拉 + 「编辑变量」「新建环境」按钮 + 超时（秒）+「跟随重定向」「允许不安全证书」复选框（全部内联即改即存；无菜单栏、无独立设置页） |
| 警示条 | `AppSettings.Insecure == true` 时顶栏下方显示常驻警示条（TP-BR-08），双端同文案与同显隐逻辑 |
| 双端映射 | 每个页面/区块/字段/Action 均给出 WinUI 3 与 Avalonia UI 11 两列组件/触发点；行为、文案、确认规则、快捷键双端一致；平台差异仅限控件实现、文件对话框 API、窗口装饰与系统字体回退 |
| Action 基线与编号 | 与 `tinypost-client-ui-contract.md` §4.2 的 A-01~A-47 一一对应（47 个，无契约外 Action）；Core 方法/工具与 DTO 字段以 `tinypost-client-api.md` v1.0 为准，不臆造字段 |

> 文案约束（ER-04）：本文所有用户可见文案（按钮/标签/placeholder/空态/错误/确认）直白、有信息量、用户视角；无 emoji 与感叹号堆叠、无空洞夸赞、无系统腔；Core 抛出的 `TinyPostException.Message` 原样展示。

## 2. Action 定义（FX-006~016）

- **无后端 `operList`、无权限 key**：全部 Action 为本地 ViewModel 命令，单用户全功能；按钮/入口可见性由本地状态（空闲/发送中/运行中/已绑定请求项/已选集合/模态框上下文）控制（详见各页 Action 表与控件表）。
- **去重后 Action 共 47 个**：A-01~A-47 全部来自 `tinypost-client-ui-contract.md` §4.2；每个 Action 映射到至少一个 Core 服务方法/纯函数工具/平台端口（双向可追溯见 UI 契约 §4.3）。
- **危险操作二次确认**：A-06 删除集合、A-14 删除请求项、A-44 清空历史、A-47 恢复数据库、A-45 便携备份合并（`ParsedPortableBackup`）统一由 P-05 确认对话框执行；确认按钮使用 danger 语义（A-45 为非破坏合并，使用主按钮语义）。
- **权限 key**：无（单用户全功能，无需权限 key）。

| Action | Action 名称 | 所属页面 | Core 服务 / 工具 / 端口（契约） | 确认 | 快捷键 |
|--------|------------|---------|------------------------------|------|--------|
| A-01 | 启动初始化 | P-01 | `TinyPostCoreFactory.Create` → `ITinyPostCore.InitializeAsync` → `Settings.GetAsync` → `Environments.EnsureDefaultEnvironmentAsync` → `Collections.ListAsync` → `ListRequestsAsync(null)` → `History.ListAsync(50)` | 无 | — |
| A-02 | 设置面板加载/保存 | P-01 顶栏 | `ISettingsService.GetAsync` / `SaveAsync` | 无 | — |
| A-03 | 集合列表/搜索 | P-01 侧栏 | `ICollectionService.ListAsync` + `TextSearch.FindSpans` | 无 | — |
| A-04 | 新建集合 | P-01 侧栏 | `ICollectionService.CreateAsync` | 无 | — |
| A-05 | 重命名集合 | P-01 侧栏 | `ICollectionService.RenameAsync` | 无 | — |
| A-06 | 删除集合 | P-01 侧栏 | `ICollectionService.DeleteAsync` | **二次确认（P-05）** | — |
| A-07 | 导出集合 | P-01 侧栏 | `IImportExportService.ExportCollectionJsonAsync` + `IFileDialogService.SaveFileAsync` + `SaveTextFileAsync` | 无 | — |
| A-08 | 请求项列表 | P-01 侧栏 | `ICollectionService.ListRequestsAsync` | 无 | — |
| A-09 | 加载请求项到编辑器 | P-01 侧栏→编辑器 | 已加载 `SavedRequest` DTO 绑定（无新服务调用） | 无 | — |
| A-10 | 保存/覆盖保存请求项 | P-01 编辑器 | `ICollectionService.SaveRequestAsync` | 无 | `Ctrl+S` |
| A-11 | 另存请求项到集合 | P-01 编辑器 | `ICollectionService.ListAsync` + `SaveRequestAsync` | 无 | — |
| A-12 | 重命名请求项 | P-01 侧栏 | `ICollectionService.RenameRequestAsync` | 无 | — |
| A-13 | 复制请求项 | P-01 侧栏 | `ICollectionService.SaveRequestAsync`（`InsertAfterId`） | 无 | — |
| A-14 | 删除请求项 | P-01 侧栏 | `ICollectionService.DeleteRequestAsync` | **二次确认（P-05）** | — |
| A-15 | 拖拽排序 | P-01 侧栏 | `RequestOrder.MoveId` + `ICollectionService.ReorderRequestsAsync` | 无 | — |
| A-16 | 参与运行开关 | P-01 侧栏/编辑器 | `ICollectionService.SaveRequestAsync`（`Meta.RunEnabled`） | 无 | — |
| A-17 | 请求编辑器（方法/URL/查询参数） | P-01 编辑器 | 草稿；`QueryBuilder.SplitUrl/ParseQuery/QueryFromUrl/WithTrailingEmpty/BuildUrl/MergeQueryFromUrl` | 无 | — |
| A-18 | 请求体编辑 | P-01 编辑器 | 草稿；`IFileDialogService.OpenFileAsync`（文件字段）；`MultipartBuilder`/`UrlEncodedBuilder`（预览/校验） | 无 | — |
| A-19 | 认证配置 | P-01 编辑器 | 草稿；`AuthApplier.Apply`（复制 cURL/发送内部）；`AuthConfig` | 无 | — |
| A-20 | 请求级 TLS/选项 | P-01 编辑器 | `IEnvironmentService.ListAsync`/`GetActiveAsync`、`ISettingsService.GetAsync`；`SendRequestInput.TlsOverride`（契约保留） | 无 | — |
| A-21 | 发送 | P-01 编辑器 | `IRequestExecutionService.SendAsync` | 无 | `Ctrl+Enter` |
| A-22 | 取消发送 | P-01 编辑器 | 取消 `CancellationTokenSource` + `IHttpService.Cancel("composer")` | 无 | — |
| A-23 | 响应查看/重定向链/Set-Cookie 事件 | P-01 响应区 | 无服务调用；`ContentTypeHelper.*`、`ResponseBodyFormatter.PresentBody`、`XmlFormatter.Format`、`ByteSizeFormatter.Format` | 无 | — |
| A-24 | 响应搜索 | P-01 响应区 | 无服务调用；`TextSearch.FindSpans`/`IndexToPos` | 无 | `Enter`/`Shift+Enter`（搜索框内） |
| A-25 | 手动提取到变量 | P-04 | `IRequestExecutionService.ExtractToActiveEnvironmentAsync` | 无 | — |
| A-26 | 响应另存为 | P-01 响应区 | 文本：`IFileDialogService.SaveFileAsync` + `IImportExportService.SaveTextFileAsync`；二进制：`IFileDialogService.SaveFileAsync` + `IHttpService.SaveBinaryResponseAsync` | 无 | — |
| A-27 | 复制 cURL | P-01 编辑器 | `IEnvironmentService.GetActiveAsync`、`VariableRenderer.ToMap/Render`、`AuthApplier.Apply`、`CurlBuilder.Build`、`IClipboardService.SetTextAsync` | 无 | — |
| A-28 | 导入 cURL | P-03 | `CurlParser.Parse`；若 `Insecure=true` → `ISettingsService.SaveAsync` | 无 | `Ctrl+S`（弹窗内） |
| A-29 | 运行入口/运行集合 | P-01 侧栏 | `ICollectionRunService.RunAsync`（`IProgress<RunProgressEvent>`） | 无 | — |
| A-30 | 运行结果面板 | P-01 运行面板 | 无额外服务调用；绑定 `RunProgressEvent`/`RunStepResult`/`CollectionRunResult` | 无 | — |
| A-31 | 中止运行 | P-01 运行面板 | 取消运行 `CancellationTokenSource`（`RunAsync` 返回 `Status=Cancelled`） | 无 | — |
| A-32 | 提取规则配置 | P-01 编辑器 | 草稿；保存随 A-10/A-16；`JsonPathEvaluator.ExtractByRules`（试算/校验） | 无 | — |
| A-33 | 提取结果查看 | P-01 运行面板/响应区 | 无服务调用；`ExtractionHit`（`SendRequestResult.ExtractionHits`/`RunStepResult.ExtractionHits`） | 无 | — |
| A-34 | 环境管理器-加载/打开编辑/新建 | P-02 | `IEnvironmentService.ListAsync`/`GetActiveAsync`；`VariableRenderer`（可选预览） | 无 | — |
| A-35 | 保存环境（新建/编辑 + 激活） | P-02 | `IEnvironmentService.SaveAsync`（`MakeActive=true`） | 无 | `Ctrl+S` |
| A-36 | 删除环境 | P-02 | `IEnvironmentService.DeleteAsync` | 守卫（至少保留一个环境），无确认框 | — |
| A-37 | 环境切换 | P-01 顶栏 | `IEnvironmentService.SetActiveAsync` → `ListAsync` | 无 | — |
| A-38 | 变量编辑 | P-02 | 草稿；`VariableRenderer.ToMap/Render`（可选预览）；保存随 A-35 | 无 | — |
| A-39 | Cookie 罐查看/编辑 | P-02 | `IEnvironmentService.GetCookieJarAsync` / `SaveCookieJarAsync`（或随 A-35 `SaveAsync(Cookies)`）；`CookieJarCodec.ParseJson/Serialize` | 无 | — |
| A-40 | TLS 配置（选证书/私钥/CA + 会话口令） | P-02 | `IFileDialogService.OpenFileAsync`；`IEnvironmentService.SaveAsync(Tls)`；口令仅内存 | 无 | — |
| A-41 | 导出环境 | P-02 | `IImportExportService.ExportEnvironmentJsonAsync` + `IFileDialogService.SaveFileAsync` + `SaveTextFileAsync` | 无 | — |
| A-42 | 历史列表/搜索 | P-01 侧栏 | `IHistoryService.ListAsync(50)` + `TextSearch.FindSpans` | 无 | — |
| A-43 | 回填到编辑器 | P-01 侧栏→编辑器 | 已加载 `HistoryEntry` DTO 绑定（无新服务调用） | 无 | — |
| A-44 | 清空历史 | P-01 侧栏 | `IHistoryService.ClearAsync` | **二次确认（P-05）** | — |
| A-45 | 导入文件（Postman Collection / Postman Environment / 便携 JSON / 备份 JSON） | P-01 侧栏 | `IFileDialogService.OpenFileAsync` → `ParseImportFileAsync` →（`ParsedPortableBackup` 确认）→ `ApplyImportAsync` | **便携备份合并二次确认（P-05）** | — |
| A-46 | 备份数据库 | P-01 侧栏 | `IFileDialogService.SaveFileAsync` + `BackupDatabaseAsync` | 无 | — |
| A-47 | 恢复数据库 | P-01 侧栏 | `IFileDialogService.OpenFileAsync` + `RestoreDatabaseAsync` + 全量重载 | **二次确认（P-05）** | — |

## 3. 字典 Key / 枚举清单（FX-017~020）

**无后端 dict 接口**：下拉/选择器数据源为本地常量或 Core `ListAsync`（见 `05-select-service-pool.md`）；枚举定义来自 `03-common-enums.md` / `04-business-enum.md`，C# 枚举在 `TinyPost.Core.Models`，显示标签取枚举池 label，页面不另造枚举值。

| 字典 key / 枚举 | 来源池 | 取值（引用池，不在页面重定义） | 页面使用处 | 双端绑定方式 |
|----------------|--------|------------------------------|-----------|-------------|
| `HttpMethod` | `03-common-enums.md` | GET / POST / PUT / PATCH / DELETE / HEAD / OPTIONS | 请求编辑器方法下拉；请求项行/历史行/运行步骤行方法徽标（`SavedRequest.Method`、`HistoryEntry.Method`、`RunStepResult.Method`） | `ComboBox` 绑定 `RequestDefinition.Method`；徽标由方法色语义渲染 |
| `AuthType` | `03-common-enums.md` | none / bearer / basic / apikey | 请求编辑器 Auth Tab 类型选择 | `ComboBox` 绑定 `AuthConfig.Type`；条件显隐凭据字段 |
| `BodyMode` | `03-common-enums.md` | raw / form-data / urlencoded | 请求编辑器 Body Tab 模式选择 | `ComboBox`（或分段按钮）绑定 `RequestMeta.BodyMode` |
| `FormFieldType` | `03-common-enums.md` | text / file | 请求编辑器 Body Tab form-data 行类型 | `ComboBox` 绑定 `FormField.Type` |
| `EnvironmentStatus` | `04-business-enum.md` | 未激活 / 激活 | 顶栏环境下拉、环境编辑器（`EnvironmentInfo.Status` 派生） | 徽标/文本绑定 `EnvironmentInfo.Status` |
| `ResponseBodyKind` | `04-business-enum.md` | text / json / xml / html / binary | 响应区 Body 展示分支（`ContentTypeHelper.GetBodyKind`） | `ContentTypeHelper` 返回枚举，视图按枚举分支 |
| `RunEnabledFlag` | `04-business-enum.md` | 参与 / 不参与 | 请求项行/编辑器「参与运行」开关（`RequestMeta.RunEnabled` 派生） | `CheckBox`/`ToggleSwitch` 绑定 `RequestMeta.RunEnabled` |
| `HistoryStatus` | `04-business-enum.md` | 成功(2xx/3xx) / 客户端错误(4xx) / 服务端错误(5xx) / 失败(网络异常) | 历史列表状态徽标（`HistoryEntry.StatusKind` 派生） | 文本/色语义绑定 `StatusKind` |
| `BackupAction` | `04-business-enum.md` | backup / restore | 备份/恢复动作语义（A-46/A-47） | 动作语义标注（无持久化字段） |
| `ImportFormat` | `04-business-enum.md` | postman-v2.1 / postman-environment / curl / portable | 导入结果识别（`ParsedImport.Format`，用于提示/确认分支） | 模式匹配 `ParsedImport` 子类 + `Format` |
| `RequestExecutionStatus` | `04-business-enum.md` | pending / sending / completed / failed / cancelled | 请求发送运行态（A-21/A-22 的发送按钮/错误/取消态） | ViewModel 状态映射：调用前 Pending、在途 Sending、返回 Completed、异常 Failed、取消 Cancelled |
| `CollectionRunStatus` | `04-business-enum.md` | pending / running / completed / stopped / cancelled | 运行结果面板总体状态（`RunProgressEvent.Status`、`CollectionRunResult.Status`） | 徽标/摘要绑定状态枚举 |
| `RunStepStatus` | `04-business-enum.md` | pending / sending / succeeded / stopped / failed / cancelled | 运行结果面板步骤行（`RunStepResult.StepStatus`） | 步骤徽标绑定 `StepStatus` |

**状态/方法色语义（不输出样式十六进制值；令牌见 `03-ui-conventions.md`）**

| 语义 | 使用处 | 色语义 |
|------|--------|--------|
| 方法色 | method 徽标（请求项/历史/运行步骤/编辑器） | GET=绿、POST=蓝、PUT=琥珀、PATCH=紫、DELETE=红；HEAD/OPTIONS=中性墨色（沿用设计令牌语义） |
| 成功 / 2xx / succeeded | 历史/运行步骤/响应状态 | 绿（accent/成功语义） |
| 重定向 / 3xx / sending / running | 响应状态/运行中 | 蓝 |
| 客户端错误 / 4xx / stopped | 历史/步骤停止/状态 | 橙（警告语义） |
| 服务端错误 / 5xx / failed | 历史/步骤失败/错误条 | 红（危险语义） |
| 未激活/待执行/已取消/失败(null) | 环境徽标/步骤 pending/cancelled | 中性灰 |

## 4. 页面结构总览

### 4.1 页面清单

| 页面 | 类型 | 载体（WinUI 3 / Avalonia） | 说明 |
|------|------|---------------------------|------|
| P-01 主窗口·集合调试页 | 主页面（hybrid + code 交互） | `Window` / `Window`（单窗口 1280×840，最小 960×640） | 顶栏 + 侧栏（集合/历史 Tab）+ 主列（请求编辑器 / 响应区 / 运行结果面板）+ 反馈条 |
| P-02 环境编辑器 | 模态表单页 | `ContentDialog`（绑定 `XamlRoot`） / 模态 `Window.ShowDialog(owner)` | 名称、变量列表、客户端证书 TLS、Cookie 罐；保存/删除/导出/关闭 |
| P-03 cURL 导入 | 模态表单页 | `ContentDialog` / 模态 `Window.ShowDialog(owner)` | 粘贴 cURL 命令 → 解析回填编辑器（不落库） |
| P-04 提取到变量 | 模态表单页 | `ContentDialog` / 模态 `Window.ShowDialog(owner)` | JSONPath + 变量名 → 写入激活环境 |
| P-05 确认对话框 | 通用模态 | `ContentDialog` / 模态 `Window.ShowDialog(owner)` | 5 类危险/合并操作二次确认（A-06/A-14/A-44/A-47/A-45） |

### 4.2 导航与布局总则

- 单窗口两栏：左侧 280px 侧栏（集合/历史 Tab 切换 + 搜索 + 工具栏 + 列表）；右侧主列上下堆叠（请求编辑器在上；响应区与运行结果面板在下，运行面板存在时显示于响应区上方或下方由实现按主列滚动布局确定，双端同布局）。
- 顶栏横跨窗口：品牌 + 环境选择 + 环境操作 + 内联设置；`Insecure=true` 时顶栏下方显示警示条（占整行）。
- 模态框由页面级 ViewModel 统一管理：同一时刻仅存在一个活动模态框；模态打开期间屏蔽底层主操作快捷键（除 `Escape` 关闭/`Ctrl+S` 弹窗内保存/导入）。
- 所有列表数据来自 Core 查询结果（见各页字段表）；编辑器草稿与 UI 状态属于 `TinyPost.App.Shared` 内存态（P3），不持久化。

## 5. 页面 P-01：主窗口·集合调试页

### 5.1 页面布局与双端组件映射

| 区域 | 规格 | WinUI 3 组件 | Avalonia UI 11 组件 |
|------|------|-------------|---------------------|
| 应用窗口 | 标题 `TinyPost`；默认 1280×840、最小 960×640；两栏布局（左 280px 侧栏 + 右主列） | `Window`（`Grid` 两列） | `Window`（`Grid` 两列） |
| 顶栏 | 品牌标识 + 环境选择 + 环境按钮 + 超时/跟随重定向/允许不安全证书（内联即改即存） | `Grid` + `StackPanel`（`ComboBox`、`Button`、`NumberBox`、`CheckBox`） | `Grid` + `StackPanel`（`ComboBox`、`Button`、`NumericUpDown`、`CheckBox`） |
| 警示条 | `AppSettings.Insecure == true` 时常驻；整行 | `InfoBar`（`Severity=Warning`，`IsOpen` 绑定）或自绘 `Border`+`TextBlock` | 自绘 `Border`+`TextBlock`（`IsVisible` 绑定） |
| 侧栏 Tab | 「集合」「历史」页签；顶部搜索框；工具栏按钮；列表 | `TabView`（或 `Grid` + `ToggleButton`）、`TextBox`、`Button`、`ListView`/`TreeView`、`ItemsRepeater` | `TabControl`（或 `Grid` + `ToggleButton`）、`TextBox`、`Button`、`ListBox`/`TreeView`、`ItemsControl` |
| 请求编辑器 | 头部（方法下拉 + URL + 操作按钮）+ 五 Tab 卡片 | `Grid`、`ComboBox`、`TextBox`、`Button`、`TabView`/`TabControl` | 同布局；`ComboBox`、`TextBox`、`Button`、`TabControl` |
| 响应区 | 概要行 + 工具行 + Tab（Body/Headers/Redirects/Set-Cookie） | `ScrollViewer` + `TextBlock`/`ItemsRepeater` + 只读多行 `TextBox` + `TabView` | `ScrollViewer` + `TextBlock`/`ItemsControl` + `TextBox`（`IsReadOnly`）+ `TabControl` |
| 运行结果面板 | 运行开始自动出现；结束后可关闭；步骤列表 + 每步提取结果 | `Border` + `StackPanel` + `ListView`/`ItemsRepeater` + `ProgressRing` | `Border` + `StackPanel` + `ListBox`/`ItemsControl` + `ProgressBar`（`IsIndeterminate`） |
| 提示/错误条 | 成功/失败/取消反馈（页内通知或底部 Toast 区） | `InfoBar` 或自绘 `Border`+`TextBlock`（`ItemsRepeater`） | 自绘 `Border`+`TextBlock`（`ItemsControl`） |
| 拖拽排序 | 请求项行拖拽把手；搜索态禁用 | `ListView` 拖拽事件（`DragItemsStarting`/`Drop`）或指针事件 | `ListBox` + `AllowDrop`/`DragDrop.DoDragDrop` 或指针事件 |
| 图标 | 内嵌矢量/系统图标 | `FontIcon` / `PathIcon` | `PathIcon` / `Path` |
| 模态框 | P-02/P-03/P-04/P-05 | `ContentDialog`（绑定 `XamlRoot`） | 模态 `Window.ShowDialog(owner)` 或应用内遮罩层 |
| 文件选择/剪贴板 | 平台端口注入 | `IFileDialogService`（`FileOpenPicker`/`FileSavePicker`）、`IClipboardService`（`Clipboard`） | `IFileDialogService`（`StorageProvider`）、`IClipboardService`（`Application.Current.Clipboard`） |

#### 启动动作（A-01）

| Action | WinUI 3 触发控件 | Avalonia 触发控件 | 前置条件 / 校验 | Core 调用（契约方法 + DTO 字段） | 成功反馈与刷新 | 失败处理（错误码引用） | 确认 / 快捷键 |
|--------|-----------------|-------------------|----------------|-------------------------------|----------------|----------------------|--------------|
| A-01 | 应用启动（自动，无控件） | 应用启动（自动，无控件） | 无 | `TinyPostCoreFactory.Create(TinyPostCoreOptions{DatabasePath=null})` → `ITinyPostCore.InitializeAsync` → `Settings.GetAsync` → `Environments.EnsureDefaultEnvironmentAsync` → `Collections.ListAsync` → `Collections.ListRequestsAsync(null)` → `History.ListAsync(50)`；DTO：`AppSettings`、`EnvironmentInfo[]`、`CollectionInfo[]`、`SavedRequest[]`、`HistoryEntry[]` | 渲染顶栏（`AppSettings`/激活环境）、集合侧栏、历史侧栏与空态；`IsExecuting=false` | 初始化失败展示 `TinyPostException.Message`（如 `TP_CORE_INIT_FAILED`、`TP_DB_READ_FAILED`、`TP_CORE_NOT_INITIALIZED`）并提示重试/退出 | 无 |

### 5.2 顶栏区块

**字段与控件**

| 字段/控件 | 数据来源（DTO 字段） | WinUI 3 组件 | Avalonia UI 11 组件 | 校验 / 行为 |
|----------|--------------------|-------------|---------------------|-----------|
| 品牌标识 | 静态文案 `TinyPost` + 副标题「本地 · 离线 · 内网可用」 | `Image`/`PathIcon` + `TextBlock` | `Image`/`PathIcon` + `TextBlock` | 无交互 |
| 环境下拉 | `EnvironmentInfo[]`（`Id`、`Name`、`IsActive`、`Status`） | `ComboBox` | `ComboBox` | 显示环境 `Name` 与 `EnvironmentStatus`；选中项 = `IsActive==true` 的环境；变更触发 A-37 |
| 编辑变量 | 当前激活 `EnvironmentInfo` | `Button`（ghost） | `Button`（ghost） | 点击打开 P-02（A-34，编辑当前激活环境） |
| 新建环境 | 无（新建草稿，A-34） | `Button`（ghost） | `Button`（ghost） | 点击打开 P-02（A-34，新建环境草稿） |
| 超时（秒） | `AppSettings.TimeoutMs`（显示为 `TimeoutMs / 1000`） | `NumberBox`（最小 1、最大 300、步长 1） | `NumericUpDown`（Minimum=1、Maximum=300、Increment=1） | 输入非数字忽略；范围外钳制到 1–300 秒；变更即保存（`TimeoutMs = 秒 * 1000`，A-02） |
| 跟随重定向 | `AppSettings.FollowRedirects` | `CheckBox` | `CheckBox` | 切换即保存（A-02） |
| 允许不安全证书 | `AppSettings.Insecure` | `CheckBox` | `CheckBox` | 切换即保存（A-02）；为 true 时显示警示条 |
| 警示条 | `AppSettings.Insecure`（静态文案） | `InfoBar`（Warning）或 `Border`+`TextBlock` | `Border`+`TextBlock` | 文案固定：「已允许不安全证书，TLS 证书校验已关闭——仅建议用于内网自签环境」；TP-BR-08 |

**Action 表（顶栏）**

| Action | WinUI 3 触发控件 | Avalonia 触发控件 | 前置条件 / 校验 | Core 调用（契约方法 + DTO 字段） | 成功反馈与刷新 | 失败处理（错误码引用） | 确认 / 快捷键 |
|--------|-----------------|-------------------|----------------|-------------------------------|----------------|----------------------|--------------|
| A-02 | `NumberBox`（超时）、`CheckBox`（跟随重定向/允许不安全证书） | `NumericUpDown`、`CheckBox` | 超时钳制 1–300 秒；其余布尔直接保存 | `ISettingsService.GetAsync` / `SaveAsync(AppSettings{ TimeoutMs, Insecure, FollowRedirects })` | 控件即时生效并落库；`Insecure=true` 显示警示条 | `TP_SETTINGS_TIMEOUT_INVALID`、`TP_DB_WRITE_FAILED` → 提示 `Message`，输入/开关回退或保留并按提示重试 | 无 / — |
| A-34 | `Button`「编辑变量」/「新建环境」 | `Button`「编辑变量」/「新建环境」 | 编辑：存在激活环境；新建：无 | `IEnvironmentService.GetActiveAsync` / `ListAsync`；DTO `EnvironmentInfo`（`Id/Name/Variables/Tls/Cookies/IsActive/CreatedAt`）；打开 P-02 | 打开 P-02 并载入草稿（编辑为当前环境；新建为默认草稿） | `TP_DB_READ_FAILED` → 提示 `Message` 并可重试 | 无 / — |
| A-37 | `ComboBox` 环境下拉选择变更 | `ComboBox` 选择变更 | 目标环境存在（来自列表）；无进行中发送/运行（忙碌时禁用） | `IEnvironmentService.SetActiveAsync(id)` → `ListAsync`；DTO `EnvironmentInfo.Id/IsActive/Status` | 激活环境及执行上下文整体切换（变量/Cookie/TLS）；刷新顶栏、P-02 后续读取与相关视图 | `TP_ENV_NOT_FOUND`、`TP_DB_WRITE_FAILED` → 提示 `Message` 并恢复原选择 | 无 / — |

### 5.3 集合侧栏区块

**字段与控件**

| 字段/控件 | 数据来源（DTO 字段） | WinUI 3 组件 | Avalonia UI 11 组件 | 校验 / 行为 |
|----------|--------------------|-------------|---------------------|-----------|
| 侧栏 Tab | 本地 UI 状态（集合/历史） | `ToggleButton`/`TabView` | `ToggleButton`/`TabControl` | 切换显示集合列表或历史列表；不持久化 |
| 搜索框 | `CollectionInfo.Name`、`SavedRequest.Name`、`SavedRequest.Url`（客户端过滤） | `TextBox`（placeholder：搜索集合或请求） | `TextBox`（placeholder：搜索集合或请求） | 客户端大小写不敏感过滤（`TextSearch.FindSpans`）；搜索时强制展开集合并禁用拖拽（tooltip：清除搜索后再排序） |
| 工具栏按钮 | 无（动作入口） | `Button`：新建（A-04）、导入（A-45）、备份（A-46）、恢复（A-47） | 同左 | 忙碌/恢复期间禁用相关按钮（见 5.8） |
| 集合行 | `CollectionInfo.Id/Name/CreatedAt`；请求项计数（由 `SavedRequest[]` 按 `CollectionId` 聚合，仅显示计数） | `TreeView`/`ListView` 行：展开箭头 + `Name` + 计数；行操作 `Button`/`MenuFlyout`：运行（A-29）、导出（A-07）、重命名（A-05）、删除（A-06） | `TreeView`/`ListBox` 行：同字段；`Button`/`ContextMenu` 同操作 | 集合按 `ListAsync` 顺序（id DESC）；展开/折叠为本地 UI 状态 |
| 请求项行 | `SavedRequest.Id/CollectionId/Name/Method/Url/SortOrder/Meta.RunEnabled` | 行：拖拽把手 + `Method` 徽标 + `Name` + `Url` 副文本 + 「参与运行」`CheckBox`；行操作 `Button`/`MenuFlyout`：重命名（A-12）、复制（A-13）、删除（A-14） | 行：`ListBox`/`ItemsControl` 行 + `CheckBox`；`ContextMenu`/`Button` 同操作 | 按 `SortOrder`、`Id` 升序显示；点击行触发 A-09；拖拽把手触发 A-15（搜索态禁用）；`CheckBox` 绑定 `Meta.RunEnabled`（RunEnabledFlag）触发 A-16 |
| 空态 | 无数据状态 | `TextBlock` + 引导按钮 | `TextBlock` + 引导按钮 | 集合空：「还没有集合。可新建，或导入 Postman / TinyPost JSON。」；请求项空：「集合里还没有请求。填写请求后点「保存」加入当前集合。」；搜索无匹配：「没有匹配的集合或请求。试试更短的关键字。」 |

**Action 表（集合侧栏）**

| Action | WinUI 3 触发控件 | Avalonia 触发控件 | 前置条件 / 校验 | Core 调用（契约方法 + DTO 字段） | 成功反馈与刷新 | 失败处理（错误码引用） | 确认 / 快捷键 |
|--------|-----------------|-------------------|----------------|-------------------------------|----------------|----------------------|--------------|
| A-03 | 侧栏搜索 `TextBox`；集合/请求项列表（自动加载） | 同左 | 启动或集合数据变化；搜索关键字可为空 | `ICollectionService.ListAsync`；`TextSearch.FindSpans`；DTO `CollectionInfo.Id/Name/CreatedAt`、`SavedRequest.Name/Url/CollectionId` | 列表渲染（搜索时高亮命中并自动展开）；无匹配显示空态 | `TP_DB_READ_FAILED` → 提示 `Message` 并可重试 | 无 / — |
| A-04 | 工具栏 `Button`「新建」→ 输入名称确认控件 | 同左 | `Name.Trim()` 非空 | `ICollectionService.CreateAsync(name)`；DTO `CollectionInfo`（`Id/Name/CreatedAt`） | Toast「集合已创建」；刷新集合列表并展开新集合 | `TP_COLLECTION_NAME_REQUIRED`、`TP_DB_WRITE_FAILED` → 提示 `Message` | 无 / — |
| A-05 | 集合行「重命名」`Button`/`MenuFlyout`（或双击集合名）→ 输入新名 | 集合行「重命名」`Button`/`ContextMenu`（或双击） | 新名 `Trim()` 非空且与原名不同 | `ICollectionService.RenameAsync(id, name)`；DTO `CollectionInfo.Id/Name` | Toast「集合已重命名」；刷新集合列表 | `TP_COLLECTION_NAME_REQUIRED`、`TP_COLLECTION_NOT_FOUND`、`TP_DB_WRITE_FAILED` → 提示 `Message` | 无 / — |
| A-06 | 集合行「删除」`Button`/`MenuFlyout` | 集合行「删除」`Button`/`ContextMenu` | 用户确认（P-05） | `ICollectionService.DeleteAsync(id)`；DTO `CollectionInfo.Id` | 刷新集合/请求项列表；解除被删集合的编辑器绑定；Cascade 删除其请求项（INV-04） | `TP_COLLECTION_NOT_FOUND`、`TP_DB_WRITE_FAILED` → 提示 `Message` | **二次确认（P-05）** / — |
| A-07 | 集合行「导出」`Button`/`MenuFlyout` | 集合行「导出」`Button`/`ContextMenu` | 集合存在；文件对话框取消则中止 | `IImportExportService.ExportCollectionJsonAsync(id)` → `IFileDialogService.SaveFileAsync`（默认 `<集合名>.json`，JSON 过滤）→ `SaveTextFileAsync(path, json)`；DTO `CollectionInfo.Name`、`SavedRequest.*` | Toast「集合已导出」/「已取消导出」 | `TP_COLLECTION_NOT_FOUND`、`TP_DB_READ_FAILED`、`TP_FILE_WRITE_FAILED` → 提示 `Message` | 无 / — |
| A-08 | 集合展开/侧栏加载（自动）；集合行展开箭头 | 同左 | 集合存在或需全量请求项 | `ICollectionService.ListRequestsAsync(collectionId?)`；DTO `SavedRequest`（全部字段：`Id/CollectionId/Name/Method/Url/Headers/Body/Auth/Query/Meta/SortOrder/CreatedAt`） | 请求项树/列表渲染（按 `SortOrder`、`Id` 升序）；空态显示请求项空提示 | `TP_DB_READ_FAILED` → 提示 `Message` 并可重试 | 无 / — |
| A-09 | 请求项行点击（`ListView`/`TreeView` 项） | 请求项行点击（`ListBox`/`TreeView` 项） | 请求项存在 | 无新服务调用：使用已加载 `SavedRequest` DTO 绑定到 `RequestDefinition`（`Method/Url/Headers/Body/Auth/Query/Meta`）；绑定 `{Id, CollectionId, Name}`；清空响应区 | 编辑器显示请求定义；顶部显示 `正在编辑：名称 · 集合`；保存按钮变为「覆盖保存」 | 数据缺失/已被删除 → 提示并刷新列表 | 无 / — |
| A-12 | 请求项行「重命名」`Button`/`MenuFlyout`（或双击行名） | 请求项行「重命名」`Button`/`ContextMenu`（或双击） | 新名 `Trim()` 非空且与原名不同 | `ICollectionService.RenameRequestAsync(id, name)`；DTO `SavedRequest.Id/Name` | Toast「请求已重命名」；刷新请求项列表；若当前编辑该项则更新绑定名 | `TP_REQUEST_ITEM_NAME_REQUIRED`、`TP_REQUEST_ITEM_NOT_FOUND`、`TP_DB_WRITE_FAILED` → 提示 `Message` | 无 / — |
| A-13 | 请求项行「复制」`Button`/`MenuFlyout` | 请求项行「复制」`Button`/`ContextMenu` | 请求项属于集合 | `ICollectionService.SaveRequestAsync(SaveRequestInput{ Id=null, CollectionId, Name=原名+" 副本", Method, Url, Headers, Body, Auth, Query, Meta, InsertAfterId=old.Id })` | Toast「已复制请求」；刷新请求项列表（副本插入原项之后） | `TP_REQUEST_ITEM_NAME_REQUIRED`、`TP_COLLECTION_NOT_FOUND`、`TP_DB_WRITE_FAILED` → 提示 `Message` | 无 / — |
| A-14 | 请求项行「删除」`Button`/`MenuFlyout` | 请求项行「删除」`Button`/`ContextMenu` | 用户确认（P-05） | `ICollectionService.DeleteRequestAsync(id)`；DTO `SavedRequest.Id/Name` | Toast「请求已删除」；刷新请求项列表；若当前编辑该项则解除绑定 | `TP_REQUEST_ITEM_NOT_FOUND`、`TP_DB_WRITE_FAILED` → 提示 `Message` | **二次确认（P-05）** / — |
| A-15 | 请求项行拖拽把手（`DragItemsStarting`/`Drop` 或指针） | 请求项行拖拽把手（`AllowDrop`/`DragDrop.DoDragDrop` 或指针） | 未处于搜索态；`orderedIds` 为集合内全部请求项 id 的新顺序 | `RequestOrder.MoveId`（计算新顺序）→ `ICollectionService.ReorderRequestsAsync(collectionId, orderedIds)`；DTO `SavedRequest.Id/CollectionId/SortOrder` | 乐观更新顺序并持久化；刷新后顺序一致；后续运行按新顺序执行 | `TP_REQUEST_REORDER_MISMATCH`、`TP_DB_WRITE_FAILED` → Toast「排序保存失败」并重新加载回滚 | 无 / —（搜索态禁用，tooltip「清除搜索后再排序」） |
| A-16 | 请求项行「参与运行」`CheckBox`；请求编辑器头部同开关 | 同左（`CheckBox`/`ToggleSwitch`） | 请求项有 `CollectionId` | `ICollectionService.SaveRequestAsync`（以 `SavedRequest.Meta` 复制并修改 `RunEnabled` 后保存整条请求）；DTO `SavedRequest.Id/CollectionId/Name/Method/Url/Headers/Body/Auth/Query/Meta.RunEnabled` | 开关状态即时持久化（运行过滤使用 `RunEnabledFlag`）；成功刷新请求项列表 | `TP_REQUEST_ITEM_NOT_FOUND`、`TP_COLLECTION_NOT_FOUND`、`TP_DB_WRITE_FAILED` → 恢复开关并提示 `Message` | 无 / — |
| A-29 | 集合行「运行」`Button`/`MenuFlyout` | 集合行「运行」`Button`/`ContextMenu` | 有激活环境、集合非空、存在参与运行请求项、无忙碌执行（`IsExecuting=false`）；无活动对话框 | `ICollectionRunService.RunAsync(RunCollectionInput{ CollectionId, TlsPassphrase }, IProgress<RunProgressEvent>, ct)`；DTO `CollectionInfo.Id/Name`、`RunCollectionInput.CollectionId/TlsPassphrase`、`RunProgressEvent`、`CollectionRunResult` | 运行结果面板实时展示步骤；结束 Toast 使用 `CollectionRunResult.Summary`；刷新历史/环境；运行中禁用发送与再次运行 | `TP_ENV_NO_ACTIVE`、`TP_COLLECTION_NOT_FOUND`、`TP_RUN_COLLECTION_EMPTY`、`TP_RUN_NO_REQUESTS`、`TP_RUN_ALREADY_RUNNING`、`TP_DB_READ_FAILED` → 提示 `Message` | 无 / — |
| A-45 | 工具栏 `Button`「导入」 | 同左 | 文件对话框取消中止；若解析为 `ParsedPortableBackup` 须确认（P-05） | `IFileDialogService.OpenFileAsync`（JSON/所有文件）→ `IImportExportService.ParseImportFileAsync(path)` →（备份 JSON 确认）→ `ApplyImportAsync(parsed)`；DTO `ParsedImport` 子类（`Format`）、`ImportApplyResult`（`Format/CollectionId/EnvironmentId/ImportedCollections/ImportedRequests/ImportedEnvironments/AppliedSettings`） | 成功 Toast：集合「已导入 N 个请求」/ 环境「已导入环境「name」」/ 备份合并「已导入备份中的集合和环境」；刷新集合/请求项/环境；`AppliedSettings != null` 刷新设置；展开新集合并切到集合页签 | 解析错误展示 `TinyPostException.Message`（`TP_IMPORT_INVALID_JSON`、`TP_IMPORT_UNRECOGNIZED`、Postman/便携解析错误、`TP_IMPORT_METHOD_UNSUPPORTED`）；应用错误展示 `Message`（数据库/环境/设置错误码）；已导入部分保留 | **备份 JSON 合并二次确认（P-05）** / — |
| A-46 | 工具栏 `Button`「备份」 | 同左 | 文件对话框取消中止 | `IFileDialogService.SaveFileAsync`（建议名 `tinypost-backup-YYYY-MM-DD-HH-MM-SS.db`，filter db）→ `IImportExportService.BackupDatabaseAsync(path)`；字段：目标路径 | Toast「已备份全部数据」/「已取消备份」 | `TP_DB_NOT_INITIALIZED`、`TP_FILE_WRITE_FAILED` → 提示 `Message`（如「备份失败」） | 无 / — |
| A-47 | 工具栏 `Button`「恢复」 | 同左 | 先二次确认（P-05）→ 文件对话框（取消中止）；期间禁用发送/运行/写操作 | `IFileDialogService.OpenFileAsync`（filter db）→ `IImportExportService.RestoreDatabaseAsync(path)` → 全量重载（`Settings.GetAsync`、`Environments.EnsureDefaultEnvironmentAsync`、`Collections.ListAsync`、`ListRequestsAsync(null)`、`History.ListAsync(50)`）；清空 `_tlsPassphrases`、响应区、运行面板、编辑器绑定 | Toast「已从备份恢复」/「已取消恢复」；全量刷新界面；旧库备份自动补列迁移 | `TP_BACKUP_NOT_FOUND`、`TP_BACKUP_INVALID`、`TP_BACKUP_RESTORE_FAILED`（Core 已回滚原库）、`TP_DB_NOT_INITIALIZED` → 提示 `Message` | **二次确认（P-05）** / — |

### 5.4 历史侧栏区块

**字段与控件**

| 字段/控件 | 数据来源（DTO 字段） | WinUI 3 组件 | Avalonia UI 11 组件 | 校验 / 行为 |
|----------|--------------------|-------------|---------------------|-----------|
| 搜索框 | `HistoryEntry.Method`、`HistoryEntry.Url`、`HistoryEntry.Status`（状态派生 `StatusKind`） | `TextBox`（placeholder：搜索历史） | `TextBox`（placeholder：搜索历史） | 客户端大小写不敏感过滤（`TextSearch.FindSpans`） |
| 历史行 | `HistoryEntry.Id/Method/Url/Status/StatusKind/DurationMs/CreatedAt` | `ListView` 行/`Button` 样式化行：`Method` 徽标 + `Url` + 状态徽标（`StatusKind`）+ `DurationMs`（ms）；`CreatedAt` 悬停 tooltip | `ListBox`/`Button` 样式化行：同字段 | 按 `ListAsync` 顺序（id DESC，最近 50 条）；整行点击触发 A-43（回填编辑器+响应快照）；无行内按钮 |
| 工具栏 | 无（动作入口） | `Button`「清空」（A-44） | `Button`「清空」（A-44） | 二次确认后清空 |
| 空态 | 无数据状态 | `TextBlock` | `TextBlock` | 「暂无历史。发送请求后会自动留档。」；搜索无匹配：「没有匹配的历史记录。试试更短的关键字。」 |

**Action 表（历史侧栏）**

| Action | WinUI 3 触发控件 | Avalonia 触发控件 | 前置条件 / 校验 | Core 调用（契约方法 + DTO 字段） | 成功反馈与刷新 | 失败处理（错误码引用） | 确认 / 快捷键 |
|--------|-----------------|-------------------|----------------|-------------------------------|----------------|----------------------|--------------|
| A-42 | 历史页签切换/发送或运行后刷新（自动）；搜索 `TextBox` | 同左 | 无 | `IHistoryService.ListAsync(50)`；`TextSearch.FindSpans`；DTO `HistoryEntry`（`Id/Method/Url/Status/ResponseHeaders/ResponseBody/DurationMs/CreatedAt/Auth/Query/Meta/RequestHeaders/RequestBody`） | 历史列表渲染（最近 50 条，id DESC；状态徽标由 `StatusKind` 派生）；空态提示 | `TP_DB_READ_FAILED` → 提示 `Message` 并可重试 | 无 / — |
| A-43 | 历史行点击 | 历史行点击 | 历史条目存在 | 无新服务调用：将 `HistoryEntry` 字段回填编辑器（`Method/Url/RequestHeaders→Headers/RequestBody→Body/Auth/Query/Meta`）与响应快照（`Status/ResponseHeaders/ResponseBody/DurationMs/SizeBytes` 估算）；解除已保存请求绑定 | 编辑器显示历史请求定义；响应区展示历史响应（`status=null` 显示失败占位，`HistoryStatus.Failed`）；不自动保存集合 | JSON 列已由 Core 解析回退默认；条目已被清空则刷新列表 | 无 / — |
| A-44 | 历史页签工具栏 `Button`「清空」 | 同左 | 用户确认（P-05） | `IHistoryService.ClearAsync()`（`DELETE FROM request_history`，物理删除） | 历史列表置空并显示空态；不影响集合/环境/设置 | `TP_DB_WRITE_FAILED` → 提示 `Message` 并保留列表 | **二次确认（P-05）** / — |

### 5.5 请求编辑器区块

**字段与控件**

| 区块/Tab | 字段/控件 | 数据来源（DTO 字段） | WinUI 3 组件 | Avalonia UI 11 组件 | 校验 / 行为 |
|---------|----------|--------------------|-------------|---------------------|-----------|
| 头部 | 方法 | `RequestDefinition.Method`（`HttpMethod`） | `ComboBox` | `ComboBox` | 7 值；默认 GET；GET/HEAD 时 Body Tab 禁用 |
| 头部 | URL | `RequestDefinition.Url`；`QueryItem[]` 同步 | `TextBox`（placeholder：支持变量，例如 {{baseUrl}}/api/users） | `TextBox`（同 placeholder） | 草稿态允许空；发送前校验（空 → `TP_REQUEST_URL_REQUIRED`，非法 → `TP_REQUEST_URL_INVALID`）；输入与查询参数按 A-17 双向同步 |
| 头部 | 发送 / 取消 | 运行态 `RequestExecutionStatus`；`SendRequestInput { Definition, RequestId="composer", TlsPassphrase }` | `Button`（AccentButtonStyle）「发送」；发送中显示「取消」`Button` | `Button`（Classes="accent"）「发送」；发送中显示「取消」`Button` | 发送中禁用保存/另存等写操作（或仅禁用发送）；`Ctrl+Enter` 发送（A-21）；取消（A-22） |
| 头部 | 保存 / 另存为 | 绑定 `{Id, CollectionId, Name}`；`SaveRequestInput` | `Button`「保存」/「另存为」 | `Button`「保存」/「另存为」 | 已绑定请求项：保存=覆盖（A-10）；未绑定/另存：A-11；`Ctrl+S` 保存（A-10） |
| 头部 | 复制 cURL / 导入 cURL | 当前 `RequestDefinition` + `EnvironmentInfo.Variables` | `Button`「复制 cURL」（A-27）、`Button`「导入 cURL」（打开 P-03） | 同左 | A-27 生成 cURL 至剪贴板；「导入 cURL」打开 P-03（A-28 在其内提交） |
| 头部 | 参与运行 | `RequestDefinition.Meta.RunEnabled`（`RunEnabledFlag`） | `CheckBox`「参与运行」 | `CheckBox`「参与运行」 | 已绑定请求项时触发 A-16；未绑定时可改草稿，保存时随 `Meta.RunEnabled` 写入 |
| 头部 | 绑定提示 | `SavedRequest.Id/Name`、`CollectionInfo.Name` | `TextBlock` | `TextBlock` | 已绑定显示 `正在编辑：名称 · 集合`；快捷键提示 `Ctrl+Enter 发送 · Ctrl+S 保存` |
| Tab 容器 | 五 Tab | 编辑器本地 UI 状态 | `TabView` 或 `TabControl` | `TabControl` | 顺序：Auth / Params / Headers / Body / 提取；默认 Headers；Tab 状态不持久化 |
| Auth Tab | 认证类型 | `AuthConfig.Type`（`AuthType`） | `ComboBox` | `ComboBox` | 4 值；变更时条件显隐对应凭据字段（A-19） |
| Auth Tab | Bearer / Basic / API Key 凭据 | `AuthConfig.BearerToken`、`BasicUsername`、`BasicPassword`、`ApiKeyKey`、`ApiKeyValue` | `TextBox`；密码字段 `PasswordBox`；`ApiKeyKey` placeholder `X-API-Key`；`ApiKeyValue` placeholder `支持 {{token}}` | `TextBox`；密码字段 `TextBox`（`PasswordChar` 掩码）；同 placeholder | 值可为空；含 `{{var}}` 时在发送/复制 cURL 时渲染；`BasicPassword` 不写日志 |
| Params Tab | 查询参数行 | `RequestDefinition.Query[]`：`QueryItem.Key/Value/Enabled` | 行：`TextBox`（Key）、`TextBox`（Value）、`CheckBox`/`ToggleSwitch`（启用）、`Button`（删除行） | 行：`TextBox`、`TextBox`、`CheckBox`/`ToggleSwitch`、`Button` | 末尾自动补空行；启用且有 key 的参数拼入 URL（`{{}}` 占位不编码）；删除/修改即时通过 `QueryBuilder.BuildUrl` 同步 URL（A-17） |
| Headers Tab | 请求头行 | `RequestDefinition.Headers[]`：`HeaderItem.Key/Value/Enabled` | 行：`TextBox`（placeholder Key）、`TextBox`（placeholder `Value，可用 {{var}}`）、`CheckBox`、`Button`（删除） | 同左 | 末尾自动补空行；空 key 行忽略；禁用行保留不发送 |
| Body Tab | 体模式 | `RequestDefinition.Meta.BodyMode`（`BodyMode`） | `ComboBox` | `ComboBox` | raw / form-data / urlencoded；GET/HEAD 时体控件禁用并显示提示「GET/HEAD 请求不发送请求体」 |
| Body Tab | raw 文本 | `RequestDefinition.Body` | 多行 `TextBox`（`AcceptsReturn`、等宽字体） | 多行 `TextBox`（`AcceptsReturn`、`TextWrapping`、等宽字体） | 无语法高亮要求；等宽展示；离线 |
| Body Tab | form-data 字段行 | `RequestDefinition.Meta.FormFields[]`：`FormField.Key/Type/Value/FileName/ContentType/Enabled` | 行：`TextBox`（字段名）、`ComboBox`（`FormFieldType`）、`TextBox`（值，placeholder `值，可用 {{var}}`）或只读 `TextBox`（文件路径）+ `Button`「选择文件」；`TextBox`（placeholder 文件名）、`TextBox`（placeholder Content-Type）、`CheckBox`、删除 `Button` | 同左 | 文件字段点击「选择文件」→ `IFileDialogService.OpenFileAsync`（取消不改草稿），路径写入 `Value`，`FileName` 缺省文件名（A-18）；文件为空在发送前报 `TP_REQUEST_FORM_FILE_REQUIRED` |
| Body Tab | urlencoded 行 | `RequestDefinition.Meta.UrlEncodedFields[]`：`UrlEncodedField.Key/Value/Enabled` | 行：`TextBox`（Key）、`TextBox`（Value，placeholder `Value，可用 {{var}}`）、`CheckBox`、删除 `Button` | 同左 | 末尾自动补空行（A-18）；编码/覆盖 Content-Type 由 Core 发送时处理 |
| 提取 Tab | 提取规则行 | `RequestDefinition.Meta.Extractors[]`：`ExtractRule.Path/Variable/Enabled` | 行：`TextBox`（placeholder `JSONPath，如 $.data.token`）、`TextBox`（placeholder 变量名）、`CheckBox`、删除 `Button` | 同左 | 末尾自动补空行；赋值 `Meta.Extractors` 随 A-10 保存（A-32）；可用 `JsonPathEvaluator.ExtractByRules` 本地试算提示 |

**Action 表（请求编辑器）**

| Action | WinUI 3 触发控件 | Avalonia 触发控件 | 前置条件 / 校验 | Core 调用（契约方法 + DTO 字段） | 成功反馈与刷新 | 失败处理（错误码引用） | 确认 / 快捷键 |
|--------|-----------------|-------------------|----------------|-------------------------------|----------------|----------------------|--------------|
| A-10 | 头部「保存」`Button` | 头部「保存」`Button` | 有绑定请求项（覆盖）或已选集合（首次保存）；`Name` 非空或自动填充默认 `METHOD URL` | `ICollectionService.SaveRequestAsync(SaveRequestInput{ Id?, CollectionId, Name, Method, Url, Headers, Body, Auth, Query, Meta })`；DTO `SavedRequest` | Toast「已覆盖保存」或「已保存到集合」；刷新 `SavedRequest[]`；更新编辑器绑定（`Id/Name/CollectionId`） | `TP_REQUEST_ITEM_NAME_REQUIRED`、`TP_COLLECTION_NOT_FOUND`、`TP_REQUEST_ITEM_NOT_FOUND`、`TP_DB_WRITE_FAILED` → 提示 `Message`；未选集合走 A-11 | 无 / `Ctrl+S` |
| A-11 | 头部「另存为」`Button` | 头部「另存为」`Button` | 无集合时先引导创建（A-04）并选择目标集合与名称 | `ICollectionService.ListAsync`（选择集合）→ `ICollectionService.SaveRequestAsync(SaveRequestInput{ Id=null, CollectionId, Name, Method, Url, Headers, Body, Auth, Query, Meta })` → 返回新 `SavedRequest` | Toast「已保存到集合」；刷新 `SavedRequest[]` 并展开目标集合；绑定新请求项 | `TP_COLLECTION_NAME_REQUIRED`、`TP_COLLECTION_NOT_FOUND`、`TP_DB_WRITE_FAILED` → 提示 `Message` | 无 / — |
| A-17 | 方法 `ComboBox`、URL `TextBox`、Params Tab 行控件 | 同左 | 无（草稿态） | 无持久化调用；`QueryBuilder.SplitUrl/ParseQuery/QueryFromUrl/WithTrailingEmpty/BuildUrl/MergeQueryFromUrl/SerializeQuery`；DTO `RequestDefinition.Method/Url`、`QueryItem.Key/Value/Enabled` | 草稿与 URL 即时同步；方法/查询参数写入 `RequestDefinition` | URL 为空/非法在 A-21 报 `TP_REQUEST_URL_REQUIRED`/`TP_REQUEST_URL_INVALID`；编码失败按 `QueryBuilder` 语义容错（保留原值） | 无 / — |
| A-18 | Body Tab：`ComboBox`（BodyMode）、`TextBox`（raw/urlencoded/字段值）、「选择文件」`Button` | 同左 | 文件对话框取消中止 | 无持久化调用（草稿）；`IFileDialogService.OpenFileAsync`（路径写入 `FormField.Value`）；`MultipartBuilder`/`UrlEncodedBuilder` 可用于预览校验；DTO `RequestDefinition.Body`、`RequestMeta.BodyMode/FormFields/UrlEncodedFields`（`FormField.Key/Type/Value/FileName/ContentType/Enabled`、`UrlEncodedField.Key/Value/Enabled`） | 草稿更新；空行自动补尾行；文件字段显示路径与文件名 | 文件未选在发送 A-21 报 `TP_REQUEST_FORM_FILE_REQUIRED`；对话框取消不改草稿 | 无 / — |
| A-19 | Auth Tab：`ComboBox`（AuthType）+ 凭据 `TextBox`/`PasswordBox` | 同左（`TextBox`+`PasswordChar`） | 无（草稿态） | 无持久化调用（草稿）；`AuthApplier.Apply`（复制 cURL/发送内部）；DTO `AuthConfig.Type/BearerToken/BasicUsername/BasicPassword/ApiKeyKey/ApiKeyValue` | 草稿即时更新；`AuthType` 切换条件显隐凭据字段 | 发送认证失败由 `TP_HTTP_REQUEST_FAILED` 等展示 `Message` | 无 / — |
| A-20 | 编辑器头部/设置入口（展示当前 TLS 与执行选项） | 同左 | 无 | `IEnvironmentService.ListAsync`/`GetActiveAsync`、`ISettingsService.GetAsync`；DTO `TlsConfig.CertPath/KeyPath/CaPath`、`AppSettings.TimeoutMs/Insecure/FollowRedirects`；`SendRequestInput.TlsOverride`（契约保留字段） | 展示激活环境 TLS 与全局超时/重定向/insecure；可跳转打开 P-02（A-40）或顶栏设置（A-02） | 同 A-40/A-02 | 无 / — |
| A-21 | 头部「发送」`Button` | 头部「发送」`Button` | `IsExecuting=false`、无打开模态框、无正在运行集合 | `IRequestExecutionService.SendAsync(SendRequestInput{ Definition, RequestId="composer", TlsPassphrase })`；DTO `RequestDefinition`（`Method/Url/Headers/Body/Auth/Query/Meta`）、`SendRequestResult`（`Response`、`History`、`ExtractionHits`、`UpdatedEnvironment`） | 响应区显示 `Response`；历史/环境刷新；提取提示展示 `ExtractionHits`（成功变量/失败原因）；运行态 `RequestExecutionStatus` Pending→Sending→Completed | `TinyPostException`（主契约 §5.2/§5.3 错误码：`TP_REQUEST_URL_REQUIRED`、`TP_REQUEST_URL_INVALID`、`TP_REQUEST_FORM_FILE_REQUIRED`、`TP_REQUEST_MULTIPART_*`、`TP_TLS_*`、`TP_HTTP_*`、`TP_HISTORY_SAVE_FAILED`、`TP_DB_WRITE_FAILED`）→ 响应区/InfoBar 显示 `Message`；取消（`OperationCanceledException`）显示「已取消」并保留上次响应 | 无 / `Ctrl+Enter` |
| A-22 | 头部「取消」`Button`（发送中显示） | 同左 | 存在在途发送 | 取消 `CancellationTokenSource` + `IHttpService.Cancel("composer")`；`SendAsync` 抛 `OperationCanceledException` | 恢复发送按钮；显示「已取消」；不刷新历史/环境；保留上次响应 | 无在途请求时 `Cancel` 返回 false，忽略 | 无 / — |
| A-27 | 头部「复制 cURL」`Button` | 同左 | 无需已保存 | `IEnvironmentService.GetActiveAsync`（`EnvironmentInfo.Variables`）→ `VariableRenderer.ToMap/Render` → `AuthApplier.Apply` → `CurlBuilder.Build(CurlExportInput{ Method, Url, Headers, Body, BodyMode, FormFields, UrlEncodedFields })` → `IClipboardService.SetTextAsync` | Toast「已复制 cURL」 | 剪贴板异常 → Toast「复制失败」；`TP_DB_READ_FAILED` → 提示 `Message` | 无 / — |
| A-32 | 提取 Tab：规则行 `TextBox`/`CheckBox`/删除 `Button` | 同左 | 无（草稿态） | 草稿；保存随 A-10/A-16（`SaveRequestAsync` 的 `RequestMeta.Extractors`）；`JsonPathEvaluator.ExtractByRules`（试算/校验提示）；DTO `ExtractRule.Path/Variable/Enabled` | 草稿即时更新；保存持久化 `meta.extractors`；试算显示命中/失败原因 | 规则语法问题不阻塞保存；运行时命中错误在 `ExtractionHit.Error` 展示 | 无 / — |

### 5.6 响应区块

**字段与控件**

| 区块 | 字段/控件 | 数据来源（DTO 字段） | WinUI 3 组件 | Avalonia UI 11 组件 | 校验 / 行为 |
|------|----------|--------------------|-------------|---------------------|-----------|
| 概要行 | 状态徽标/状态文本/耗时/大小/最终 URL | `HttpResponsePayload.Status/StatusText/DurationMs/SizeBytes/Url`；`ResponseBodyKind` | `TextBlock` + 状态色语义徽标 + `ToolTipService.ToolTip` | `TextBlock` + 状态色语义徽标 + `ToolTip.Tip` | 耗时 `DurationMs` 显示 ms；大小用 `ByteSizeFormatter.Format(SizeBytes)`；`Url` 超长省略并 tooltip 全文 |
| 工具行 | Pretty/Raw 切换 | 响应文本 `ResponseBodyFormatter.PresentBody` | `ToggleButton` 或两个 `Button` | `ToggleButton` 或两个 `Button` | 默认 Pretty；切换仅影响展示（`BodyPresentation.Text`） |
| 工具行 | 响应搜索 | `PresentBody` 文本；`TextSearch.FindSpans/IndexToPos` | `TextBox`（placeholder：搜索响应）+ `Button` 上一个/下一个 + `TextBlock` 计数 | 同左 | 仅文本响应可用；`Enter` 下一个、`Shift+Enter` 上一个；无匹配显示 `0/0`（A-24） |
| 工具行 | 另存为 | `HttpResponsePayload.Status/Body/Binary/ContentType/SizeBytes` | `Button`「存文件」（文本）/「保存原始响应」（二进制） | 同左 | 点击经 `IFileDialogService.SaveFileAsync`；文本 `ContentTypeHelper.GetBodyKind/ExtensionForContentType` 定扩展名；二进制无缓存返回 false 时提示（A-26） |
| 工具行 | 提取到变量 | 响应体 `HttpResponsePayload.Body` | `Button`「提取到变量」（打开 P-04） | 同左 | 无响应时禁用；提交动作在 P-04（A-25） |
| Tab 容器 | Body / Headers / Redirects / Set-Cookie | 本地 UI 状态；`HttpResponsePayload.Redirects/SetCookies` | `TabView`/`TabControl` | `TabControl` | Redirects Tab 仅当 `Redirects` 非空显示；Set-Cookie Tab 仅当 `SetCookies` 非空显示（FL Set-Cookie 事件查看） |
| Body（文本） | 文本/JSON/XML/HTML 展示 | `HttpResponsePayload.Body/ContentType`；`ContentTypeHelper.GetBodyKind`、`ResponseBodyFormatter.PresentBody`、`XmlFormatter.Format` | 只读多行 `TextBox`（等宽，`IsReadOnly`） | 只读多行 `TextBox`（`IsReadOnly`、等宽） | JSON/XML 尝试格式化，失败回退原文；XML 失败显示 `BodyPresentation.Error`；`ResponseBodyKind` 驱动展示（`text/json/xml/html`） |
| Body（二进制） | 二进制说明卡 | `HttpResponsePayload.Binary/ContentType/SizeBytes` | `Border` + `TextBlock` + `Button`「保存原始响应」 | `Border` + `TextBlock` + `Button` | 文案「二进制响应不会在编辑器中打开，只可保存原始字节。」+ 媒体类型（`ContentTypeHelper.GetMediaType` 或 `application/octet-stream`）+ 大小；不渲染文本、不提供搜索（TP-BR-09） |
| Headers | 响应头列表 | `HttpResponsePayload.Headers`（`IReadOnlyDictionary<string,string>`） | 只读多行 `TextBox`/`ItemsRepeater`（`key: value` 逐行） | 只读多行 `TextBox`/`ItemsControl` | 逐行 `key: value` 等宽展示 |
| Redirects | 重定向链 | `RedirectHop.Status/Url/Location` | `ItemsRepeater` 行文本：`1. 302 url → location` | `ItemsControl` 行文本 | 逐跳展示状态与 Location |
| Set-Cookie | Set-Cookie 事件 | `SetCookieEvent.Url/Line` | `ItemsRepeater` 行文本：`url · line` | `ItemsControl` 行文本 | 展示本次响应写入 Cookie 罐的条目（A-23） |
| 提取提示 | 提取命中/失败 | `SendRequestResult.ExtractionHits[]`：`ExtractionHit.Variable/Path/Ok/Value/Error` | `InfoBar` 或 `Border`+`ItemsRepeater` | `Border`+`ItemsControl` | 成功显示「已写入 变量 = 值」；失败显示 `Error`（如 `TP_JSONPATH_*` 消息 / `没有活动环境`）；A-33 |
| 错误/取消 | 错误条 | `TinyPostException.Message` / 固定文案「已取消」 | `InfoBar`（Error）或 `Border`+`TextBlock` | `Border`+`TextBlock` | 失败时显示 `Message` 并清空响应区；取消显示「已取消」并保留上次响应；不显示堆栈 |
| 空态 | 未发送/无历史响应 | 本地 UI 状态 | `TextBlock` | `TextBlock` | 「发送请求后在这里查看响应。」 |

**Action 表（响应区）**

| Action | WinUI 3 触发控件 | Avalonia 触发控件 | 前置条件 / 校验 | Core 调用（契约方法 + DTO 字段） | 成功反馈与刷新 | 失败处理（错误码引用） | 确认 / 快捷键 |
|--------|-----------------|-------------------|----------------|-------------------------------|----------------|----------------------|--------------|
| A-23 | 响应区 Tab（`TabView`/`TabControl`）与 Body 展示区（自动） | 响应区 Tab（`TabControl`）与 Body 展示区（自动） | 存在响应或历史响应快照 | 无服务调用；工具 `ContentTypeHelper.GetBodyKind/GetMediaType/IsTextContentType`、`ResponseBodyFormatter.PresentBody`、`XmlFormatter.Format`、`ByteSizeFormatter.Format`；DTO `HttpResponsePayload`（`Status/StatusText/Headers/Body/DurationMs/Url/SizeBytes/Redirects/Binary/ContentType/SetCookies`）、`RedirectHop.Status/Url/Location`、`SetCookieEvent.Url/Line` | 文本格式化展示/二进制说明卡；Headers/Redirects/Set-Cookie 逐项渲染；重定向与 Set-Cookie Tab 条件显示 | XML 格式化错误 → `BodyPresentation.Error` 提示（对应 `TP_FORMAT_XML_INVALID`）并回退原文；无对应数据不显示 Tab | 无 / — |
| A-24 | 搜索 `TextBox` + 「上一个」「下一个」`Button` | 同左 | 响应为文本（非二进制）且存在展示文本 | 无服务调用；`TextSearch.FindSpans`/`IndexToPos`；字段：`BodyPresentation.Text`（来自 `HttpResponsePayload.Body`） | 高亮全部匹配并定位当前 `n/total`；无匹配显示 `0/0` | 无错误；二进制/空响应不提供搜索 | 无 / 搜索框内 `Enter` 下一个、`Shift+Enter` 上一个 |
| A-26 | 工具行「存文件」/「保存原始响应」`Button` | 同左 | 存在响应；文件对话框取消中止 | 文本：`ContentTypeHelper.GetBodyKind`/`ExtensionForContentType` → `IFileDialogService.SaveFileAsync`（默认 `tinypost-<status>-<timestamp>.<ext>`）→ `IImportExportService.SaveTextFileAsync(path, Response.Body)`；二进制：`IFileDialogService.SaveFileAsync` → `IHttpService.SaveBinaryResponseAsync("composer", path)`；DTO `HttpResponsePayload.Status/Body/Binary/ContentType/SizeBytes` | Toast「已保存到文件」/「已保存原始响应」/「已取消保存」 | `TP_FILE_WRITE_FAILED`；二进制无缓存返回 false → 提示「无法保存原始响应」；取消对话框非错误 | 无 / — |

### 5.7 运行结果面板区块

**字段与控件**

| 字段/控件 | 数据来源（DTO 字段） | WinUI 3 组件 | Avalonia UI 11 组件 | 校验 / 行为 |
|----------|--------------------|-------------|---------------------|-----------|
| 面板容器 | 运行中/结束后的报告状态（本地 UI 状态） | `Border` + `StackPanel`（主列内嵌卡片） | `Border` + `StackPanel` | 运行开始自动显示；结束后可关闭（仅隐藏面板，不持久化）；无运行时隐藏 |
| 摘要头 | `CollectionRunResult.Summary`、`CollectionRunResult.Status`（`CollectionRunStatus`） | `TextBlock` + 状态徽标 + `Button`「中止运行」/关闭 | `TextBlock` + 状态徽标 + `Button` | 摘要文案由 Core 生成：`正在运行「集合名」`/`已取消「集合名」`/`已停止：请求名（错误或状态码）`/`已跑完「集合名」`；运行中显示忙碌指示（`ProgressRing`/`ProgressBar`）与「中止运行」 |
| 步骤行 | `RunStepResult.SavedId/Name/Method/StepStatus/Status/DurationMs/SizeBytes/Binary/ContentType/Error/Stopped/ExtractionHits` | `ListView`/`ItemsRepeater` 行：`Method` 徽标 + `Name` + `StepStatus` 徽标 + `DurationMs`；二进制附 `ContentType` 与 `SizeBytes`；失败/停止显示 `Error` | `ListBox`/`ItemsControl` 行：同字段 | 按 `Steps` 顺序展示；`StepStatus` 色语义（RunStepStatus）；`Binary=true` 显示媒体类型与大小（不提供另存，见待复核默认） |
| 每步提取结果 | `RunStepResult.ExtractionHits[]`（`ExtractionHit.Variable/Path/Ok/Value/Error`） | 步骤行内展开区域：`ItemsRepeater` 行（`Variable`、`Path`、`Ok`、`Value` 或 `Error`） | `ItemsControl` 行 | 展开/收起为本地 UI 状态；A-33；无命中/未提取时显示「该步骤没有提取结果」 |
| 进度事件绑定 | `RunProgressEvent`（`CollectionId/CollectionName/Status/Step/IsFinal`） | ViewModel 接收 `IProgress<RunProgressEvent>` | 同左 | 按 `Step.SavedId` 定位/追加步骤行并更新状态；`IsFinal=true` 后使用最终 `CollectionRunResult` |
| 空态 | 无运行 | `TextBlock` | `TextBlock` | 首次运行前不显示面板；运行结束后可关闭 |

**Action 表（运行结果面板）**

| Action | WinUI 3 触发控件 | Avalonia 触发控件 | 前置条件 / 校验 | Core 调用（契约方法 + DTO 字段） | 成功反馈与刷新 | 失败处理（错误码引用） | 确认 / 快捷键 |
|--------|-----------------|-------------------|----------------|-------------------------------|----------------|----------------------|--------------|
| A-30 | 面板区（运行开始/进度/结束时自动渲染）；关闭 `Button`（结束后） | 同左 | 存在运行（`RunProgressEvent` 或 `CollectionRunResult`） | 无额外服务调用；绑定 `RunProgressEvent`（`CollectionId/CollectionName/Status/Step/IsFinal`）、`RunStepResult`、`CollectionRunResult`（`CollectionId/CollectionName/Status/Cancelled/Steps/Summary/UpdatedEnvironment`） | 实时更新步骤行状态/耗时/大小/二进制标识/错误；结束显示 `Summary` 并刷新历史/环境 | 无（空态不显示面板） | 无 / — |
| A-31 | 摘要头「中止运行」`Button` | 摘要头「中止运行」`Button` | 运行中 | 取消运行 `CancellationTokenSource`；`RunAsync` 返回 `Status=Cancelled` 的 `CollectionRunResult`（不抛异常）；DTO `CollectionRunResult.Status=Cancelled`、`RunStepResult.StepStatus=Cancelled`、`Summary` | 保留已完成步骤、历史与已回写变量；摘要显示「已取消「集合名」」；恢复空闲态并刷新历史/环境 | 无错误；当前步 `StepStatus=Cancelled` | 无 / — |
| A-33 | 步骤行展开/提取结果查看 `Button`（或响应区提取提示） | 同左 | 存在 `SendRequestResult.ExtractionHits` 或 `RunStepResult.ExtractionHits` | 无服务调用；字段 `ExtractionHit.Variable/Path/Ok/Value/Error` | 成功显示写入变量与值；失败逐条显示 `Error` 原因；无结果时显示「该步骤没有提取结果」 | 无激活环境条目显示 `没有活动环境`；规则错误条目显示对应 JSONPath 错误码消息 | 无 / — |

### 5.8 P-01 状态、确认与快捷键汇总

| 类别 | 内容 |
|------|------|
| 空态 | 集合空：「还没有集合。可新建，或导入 Postman / TinyPost JSON。」；集合内请求项空：「集合里还没有请求。填写请求后点「保存」加入当前集合。」；搜索无匹配：「没有匹配的集合或请求。试试更短的关键字。」/「没有匹配的历史记录。试试更短的关键字。」；历史空：「暂无历史。发送请求后会自动留档。」；响应空：「发送请求后在这里查看响应。」；运行面板未运行不显示 |
| 加载/忙碌 | 发送中：发送按钮变忙碌并可取消（`RequestExecutionStatus.Sending`）；集合运行中：运行结果面板显示 `Running` 与忙碌指示，禁用发送与重复运行；保存/导入/备份/恢复/导出期间禁用重复点击；恢复数据库期间禁用发送/运行/写操作 |
| 错误 | `TinyPostException.Message` 以 InfoBar/Toast 展示；错误条在下次成功操作或关闭时清除；不显示堆栈；不静默失败（UI-R6/ER-04） |
| 取消 | 发送取消显示「已取消」并保留上次响应（不写历史/不改环境）；运行中止保留已完成步骤与已回写变量并显示 `Summary`；对话框取消显示「已取消…」且不改动数据；`IFileDialogService` 返回 null 不是错误 |
| 二次确认 | A-06 删除集合、A-14 删除请求项、A-44 清空历史、A-47 恢复数据库、A-45 便携备份合并（均为 P-05；确认按钮语义见 P-05） |
| 快捷键 | `Ctrl+Enter` 发送（A-21）；`Ctrl+S` 保存请求（A-10）/环境弹窗保存（A-35）/cURL 导入提交（A-28）；`Escape` 关闭模态框；响应搜索框内 `Enter` 下一匹配、`Shift+Enter` 上一匹配；双端一致 |
| 焦点与可达性 | 全部交互控件键盘可达、焦点环可见（2px 强调色焦点视觉）；模态框打开时焦点移入并在关闭后归还触发控件；`Escape` 关闭模态框；系统减少动画时禁用过渡动效 |
| 二进制响应 | 不进入文本渲染管线，仅显示二进制说明卡与「保存原始响应」；历史保存占位文本；搜索禁用（TP-BR-09） |
| insecure 警示条 | `AppSettings.Insecure == true` 时常驻顶栏下方（双端相同文案），任何页面可见（TP-BR-08） |

## 6. 页面 P-02：环境编辑器

### 6.1 页面结构与双端组件映射

| 区域 | 规格 | WinUI 3 组件 | Avalonia UI 11 组件 |
|------|------|-------------|---------------------|
| 模态容器 | 标题：新建环境/编辑环境；可滚动内容区；底部按钮区（保存/删除/导出/关闭） | `ContentDialog`（绑定 `XamlRoot`，`PrimaryButtonText="保存"`、`CloseButtonText="关闭"`） | 模态 `Window.ShowDialog(owner)`（`Grid` 内容 + 底部按钮行）或应用内遮罩层 |
| 名称 | 单行输入（必填、唯一） | `TextBox` | `TextBox` |
| 变量列表 | 行编辑（key/value，可增删；尾行自动补空） | `ItemsRepeater`/`ListView` + `TextBox` 行 + `Button`（删除） | `ItemsControl` + `TextBox` 行 + `Button`（删除） |
| 客户端证书 | cert/key/ca 路径只读输入 + 选择按钮；口令输入（仅内存） | `TextBox`（`IsReadOnly`）+ `Button`「选择…」；`PasswordBox` | `TextBox`（`IsReadOnly`）+ `Button`「选择…」；`TextBox`（`PasswordChar`） |
| Cookie 罐 | `Enabled` 开关 + 条目行编辑（name/value/domain/path/expires/secure/hostOnly）+ 增删 | `CheckBox`/`ToggleSwitch` + `ItemsRepeater` 行（`TextBox`、`CheckBox`）+ 删除 `Button` | `CheckBox`/`ToggleSwitch` + `ItemsControl` 行（`TextBox`、`CheckBox`）+ 删除 `Button` |
| 底部按钮 | 「保存」「删除」「导出环境」「关闭」 | `Button`（保存 Accent；删除 danger；导出；关闭） | `Button`（Classes="accent"/"danger" 等） |
| 提示/错误 | 弹窗内错误条或 Toast | `InfoBar` / `TextBlock` | `Border`+`TextBlock` |

### 6.2 字段与控件

| 区块 | 字段（DTO 字段） | WinUI 3 组件 | Avalonia UI 11 组件 | 校验 / 行为 |
|------|-----------------|-------------|---------------------|-----------|
| 名称 | `SaveEnvironmentInput.Name`（来自 `EnvironmentInfo.Name` 或新建默认「新环境」） | `TextBox`（placeholder：环境名称） | `TextBox`（placeholder：环境名称） | `Trim()` 非空；重名由 Core 报 `TP_ENV_NAME_DUPLICATE` |
| 变量列表 | `VariableItem.Key/Value`（来自 `EnvironmentInfo.Variables` → `SaveEnvironmentInput.Variables`） | 行 `TextBox`（placeholder `key，如 baseUrl`）、`TextBox`（placeholder `value`）+ 删除 `Button`；末行输入后自动补空行 | 同左 | 空 key 不保存；保存时 trim key；可选 `VariableRenderer.ToMap/Render` 预览；A-38 |
| 客户端证书 | `TlsConfig.CertPath`、`KeyPath`、`CaPath`（来自 `EnvironmentInfo.Tls`） | 3 行只读 `TextBox`（placeholder `文件路径`）+ `Button`「选择证书」/「选择私钥」/「选择 CA」 | 同左 | 点击经 `IFileDialogService.OpenFileAsync`（证书过滤器 pem/crt/cer；私钥过滤器 pem/key；取消不改草稿）；路径可暂不存在，发送时校验；A-40 |
| 客户端证书口令 | 内存态 `_tlsPassphrases[envId]`（不落库，不属于 DTO 持久化字段） | `PasswordBox` | `TextBox`（`PasswordChar` 掩码） | 仅本次会话内存；提示文案「证书路径会随环境保存。口令只留在本次运行的内存里，不会写入数据库。」；TP-BR-02 |
| Cookie 罐启用 | `CookieJar.Enabled`（`EnvironmentInfo.Cookies.Enabled`） | `CheckBox`/`ToggleSwitch` | `CheckBox`/`ToggleSwitch` | 关闭后不收集不携带，但条目仍保留；A-39 |
| Cookie 条目行 | `CookieJar.Items[]`：`StoredCookie.Name/Value/Domain/Path/Expires/Secure/HostOnly` | 行：`TextBox`（placeholder `name`）、`TextBox`（placeholder `value`）、`TextBox`（placeholder `domain`）、`TextBox`（placeholder `path`）、`TextBox`（`Expires` 毫秒时间戳或空）、`CheckBox`（`Secure`）、`CheckBox`（`HostOnly`）+ 删除 `Button` | 同左 | 空 name 条目保存时过滤；`HostOnly` 在 domain 为空时按 Core 规范化处理；A-39 |
| 底部按钮 | 动作入口 | `Button`：保存（A-35）、删除（A-36）、导出环境（A-41）、关闭 | 同左 | 保存=`Ctrl+S`；关闭/取消=关闭弹窗不保存（`Escape`）；删除无确认框但受 `TP_ENV_LAST_GUARD` 守卫 |
| 新建环境默认草稿 | 非 DTO 持久化字段（默认初始值） | 无默认值控件 | 无 | `Name="新环境"`；`Variables=[{baseUrl:"http://127.0.0.1:8080"}, {token:""}]` + 空行；`Tls` 空路径；`Cookies` 空罐（`Enabled=true, Items=[]`）；口令空（见 §12 待复核） |

### 6.3 Action 表（P-02）

| Action | WinUI 3 触发控件 | Avalonia 触发控件 | 前置条件 / 校验 | Core 调用（契约方法 + DTO 字段） | 成功反馈与刷新 | 失败处理（错误码引用） | 确认 / 快捷键 |
|--------|-----------------|-------------------|----------------|-------------------------------|----------------|----------------------|--------------|
| A-35 | 底部「保存」`Button` | 底部「保存」`Button` | `Name.Trim()` 非空 | `IEnvironmentService.SaveAsync(SaveEnvironmentInput{ Id?, Name, Variables, Tls, Cookies, MakeActive=true })`；DTO `SaveEnvironmentInput`、`EnvironmentInfo`（`Id/Name/Variables/Tls/Cookies/IsActive`） | Toast「环境已保存」；关闭弹窗；刷新环境列表；若输入口令则写入 `_tlsPassphrases[id]` | `TP_ENV_NAME_REQUIRED`、`TP_ENV_NAME_DUPLICATE`、`TP_ENV_NOT_FOUND`、`TP_DB_WRITE_FAILED` → 弹窗内/Toast 显示 `Message` 并保留输入 | 无 / `Ctrl+S` |
| A-36 | 底部「删除」`Button` | 底部「删除」`Button` | 已有环境（非新建草稿）；环境数 >1 | `IEnvironmentService.DeleteAsync(id)`；DTO `EnvironmentInfo.Id` | Toast「环境已删除」；关闭弹窗；清除 `_tlsPassphrases[id]`；刷新环境列表 | `TP_ENV_LAST_GUARD`（「至少保留一个环境」）、`TP_ENV_NOT_FOUND`、`TP_DB_WRITE_FAILED` → 提示 `Message` | 无（守卫拦截，无确认框） / — |
| A-38 | 变量行 `TextBox` 输入/删除 `Button` | 同左 | 无（草稿态） | 草稿；`VariableRenderer.ToMap/Render`（可选预览）；保存随 A-35；DTO `VariableItem.Key/Value` | 草稿列表即时更新；末行自动补空行 | 空 key 不保存；保存错误见 A-35 | 无 / — |
| A-39 | Cookie 罐 `CheckBox`/条目行 `TextBox`/`CheckBox`/删除 `Button` | 同左 | 环境存在（保存草稿或已保存环境） | `IEnvironmentService.GetCookieJarAsync(id)`（或 `EnvironmentInfo.Cookies`）；`CookieJarCodec.ParseJson/Serialize`；保存：`SaveCookieJarAsync(id, jar)` 或随 A-35 `SaveAsync(Cookies)`；DTO `CookieJar.Enabled/Items[]`、`StoredCookie.Name/Value/Domain/Path/Expires/Secure/HostOnly`、`EnvironmentInfo` | 草稿即时更新；保存后持久化并刷新环境 | `TP_ENV_NOT_FOUND`、`TP_DB_WRITE_FAILED`、`TP_DB_READ_FAILED` → 提示 `Message`；空 name 条目保存时过滤 | 无 / — |
| A-40 | 证书/私钥/CA「选择…」`Button`；口令 `PasswordBox`/`TextBox` | 同左 | 文件对话框取消不改草稿 | `IFileDialogService.OpenFileAsync`（证书/私钥过滤器）→ 写入草稿 `TlsConfig.CertPath/KeyPath/CaPath`；口令写入 `_tlsPassphrases[id]`（仅内存）；保存随 A-35 `SaveAsync(Tls)`；DTO `TlsConfig` | 路径显示于输入框；保存后持久化路径；口令仅会话有效 | 对话框取消不改草稿；文件暂不存在允许保存，发送时校验（`TP_TLS_CERT_NOT_FOUND`、`TP_TLS_KEY_NOT_FOUND`、`TP_TLS_CA_NOT_FOUND`、`TP_TLS_CERT_KEY_REQUIRED`、`TP_TLS_HTTPS_ONLY`、`TP_TLS_LOAD_FAILED`）；保存错误见 A-35 | 无 / — |
| A-41 | 底部「导出环境」`Button` | 同左 | `Name.Trim()` 非空；文件对话框取消中止 | `IImportExportService.ExportEnvironmentJsonAsync(ExportEnvironmentInput{ Name, Variables, Tls, Cookies })` → `IFileDialogService.SaveFileAsync`（默认 `<环境名>.json`，JSON 过滤）→ `SaveTextFileAsync(path, json)`；DTO `ExportEnvironmentInput`（`Name/Variables/Tls/Cookies`） | Toast「环境已导出」/「已取消导出」 | `TP_ENV_NAME_REQUIRED`（提示「请填写环境名称」）、`TP_FILE_WRITE_FAILED` → 提示 `Message` | 无 / — |

### 6.4 P-02 状态、确认与快捷键

- **空态/默认**：新建草稿带默认变量行（见 6.2 默认草稿）；变量列表至少一个空行；Cookie 列表为空时可添加条目；无校验错误时不显示错误条。
- **加载/错误/取消**：`SaveAsync`/`DeleteAsync` 进行中禁用重复点击；失败展示 `TinyPostException.Message` 并保留弹窗与输入；关闭/取消/`Escape` 不保存并丢弃草稿；文件对话框取消不改草稿。
- **确认**：删除环境无确认框，由 Core 守卫 `TP_ENV_LAST_GUARD` 拦截（提示「至少保留一个环境」）；其他操作不涉及危险确认。
- **快捷键**：`Ctrl+S` 保存环境（A-35）；`Escape` 关闭弹窗；双端一致；焦点环可见。

## 7. 页面 P-03：cURL 导入

### 7.1 页面结构与字段

| 项 | 规格 | WinUI 3 组件 | Avalonia UI 11 组件 |
|----|------|-------------|---------------------|
| 模态容器 | 标题「导入 cURL」；单多行输入区；底部按钮「导入」「取消」 | `ContentDialog`（`XamlRoot`，`PrimaryButtonText="导入"`、`CloseButtonText="取消"`） | 模态 `Window.ShowDialog(owner)` 或应用内遮罩层 |
| 命令输入 | 多行文本框，等宽字体；placeholder「粘贴 curl 命令，支持 -X -H -d --data-raw -F 和反斜杠续行」 | 多行 `TextBox`（`AcceptsReturn`、等宽） | 多行 `TextBox`（`AcceptsReturn`、`TextWrapping`、等宽） |
| 错误提示 | 解析错误中文消息（`TinyPostException.Message`） | `InfoBar`（Error）/`TextBlock` | `Border`+`TextBlock` |
| 结果映射 | `ParsedCurl` 字段（`Method/Url/Headers/Body/BodyMode/FormFields/UrlEncodedFields/Insecure/Auth`）回填 P-01 编辑器草稿；保留当前 `Extractors`/`RunEnabled` | 无控件（回填） | 无控件（回填） |

### 7.2 Action 表（P-03）

| Action | WinUI 3 触发控件 | Avalonia 触发控件 | 前置条件 / 校验 | Core 调用（契约方法 + DTO 字段） | 成功反馈与刷新 | 失败处理（错误码引用） | 确认 / 快捷键 |
|--------|-----------------|-------------------|----------------|-------------------------------|----------------|----------------------|--------------|
| A-28 | 底部「导入」`Button` | 底部「导入」`Button` | 命令文本非空（或由解析器报错）；弹窗内无其他模态 | `CurlParser.Parse(command)`；若 `ParsedCurl.Insecure == true` → `ISettingsService.SaveAsync(AppSettings{ TimeoutMs, Insecure=true, FollowRedirects })`；DTO `ParsedCurl`（`Method/Url/Headers/Body/BodyMode/FormFields/UrlEncodedFields/Insecure/Auth`）回填编辑器 `RequestDefinition`（`Method/Url/Headers/Body`、`Auth`、`Meta.BodyMode/FormFields/UrlEncodedFields`），保留当前 `Meta.Extractors/RunEnabled` | 关闭弹窗；Toast「已导入 cURL」；若 insecure 则为「已导入 cURL，并允许不安全证书」并刷新设置/警示条；不自动保存请求项 | 解析错误显示 `Message`（`TP_IMPORT_CURL_EMPTY`、`TP_IMPORT_CURL_NOT_CURL`、`TP_IMPORT_CURL_SYNTAX`、`TP_IMPORT_CURL_UNSUPPORTED_OPTION`、`TP_IMPORT_CURL_OPTION_VALUE_REQUIRED`、`TP_IMPORT_CURL_NO_URL`、`TP_IMPORT_CURL_MULTIPLE_URLS`、`TP_IMPORT_CURL_CONFLICT`、`TP_IMPORT_CURL_UNSUPPORTED_SYNTAX`、`TP_IMPORT_CURL_INVALID_ARG`、`TP_IMPORT_METHOD_UNSUPPORTED`）且保持弹窗与当前编辑器不变；设置保存失败 `TP_SETTINGS_TIMEOUT_INVALID`/`TP_DB_WRITE_FAILED` 提示 `Message` | 无 / `Ctrl+S` |

### 7.3 P-03 状态与交互

- 打开弹窗时输入区为空、无错误；`Escape`/「取消」关闭弹窗不修改编辑器。
- 解析失败：弹窗内显示错误文本（`Message`），保留输入文本与底层编辑器草稿；用户可修改后重试。
- 解析成功：按 `ParsedCurl` 字段回填 P-01 编辑器（含 `Insecure` 时同步开启 `AppSettings.Insecure`），关闭弹窗并切到合适 Tab（`BodyMode` 非 raw 或 `Body` 非空时切到 Body，否则 Headers；该默认见 §12）。
- 加载/重复点击：解析期间禁用「导入」按钮（解析为同步纯函数，通常极短）。

## 8. 页面 P-04：提取到变量

### 8.1 页面结构与字段

| 项 | 规格 | WinUI 3 组件 | Avalonia UI 11 组件 |
|----|------|-------------|---------------------|
| 模态容器 | 标题「提取到变量」；两字段；底部按钮「写入当前环境」「取消」 | `ContentDialog`（`XamlRoot`） | 模态 `Window.ShowDialog(owner)` 或应用内遮罩层 |
| JSONPath | 单行输入；placeholder `$.data.token`；映射 `ExtractRule.Path` | `TextBox` | `TextBox` |
| 变量名 | 单行输入；placeholder `token`；映射 `ExtractRule.Variable` | `TextBox` | `TextBox` |
| 错误/结果 | `ExtractionHit.Error` 或响应区提取通知 | `InfoBar`/`TextBlock` | `Border`+`TextBlock` |

### 8.2 Action 表（P-04）

| Action | WinUI 3 触发控件 | Avalonia 触发控件 | 前置条件 / 校验 | Core 调用（契约方法 + DTO 字段） | 成功反馈与刷新 | 失败处理（错误码引用） | 确认 / 快捷键 |
|--------|-----------------|-------------------|----------------|-------------------------------|----------------|----------------------|--------------|
| A-25 | 底部「写入当前环境」`Button` | 底部「写入当前环境」`Button` | 存在当前响应（`HttpResponsePayload.Body`）；弹窗由响应区「提取到变量」按钮打开 | `IRequestExecutionService.ExtractToActiveEnvironmentAsync(ExtractionInput{ ResponseBody, Rules=[ExtractRule(Path, Variable, Enabled=true)] })`；DTO `ExtractionInput.ResponseBody/Rules`、`ExtractRule.Path/Variable/Enabled`、`ExtractionHit.Variable/Path/Ok/Value/Error` | 命中成功 Toast「已写入 变量名」；刷新环境列表；响应区/弹窗展示所有 hits；关闭弹窗 | 规则错误/非合法 JSON 以 `ExtractionHit.Error` 返回（对应 `TP_JSONPATH_*` 默认消息、变量名为空、JSONPath 为空、没有活动环境），不抛异常；`TP_DB_READ_FAILED`/`TP_DB_WRITE_FAILED` 提示 `Message` | 无 / — |

### 8.3 P-04 状态与交互

- 打开时两字段为空；无响应时响应区「提取到变量」按钮禁用（无法打开）。
- 无激活环境 → `ExtractionHit.Ok=false, Error="没有活动环境"`，展示原因，不写入；成功写入后环境列表刷新。
- 规则错误不关闭弹窗？按基线 `onExtract` 关闭弹窗并显示通知；这里统一为提交后关闭弹窗并在响应区/提取通知展示 `ExtractionHit` 结果（错误原因可见）。`Escape`/「取消」关闭不调用 Core。

## 9. 页面 P-05：确认对话框

### 9.1 结构与双端组件映射

| 项 | 规格 | WinUI 3 组件 | Avalonia UI 11 组件 |
|----|------|-------------|---------------------|
| 模态容器 | 标题/确认文案 + 操作按钮（确认/取消） | `ContentDialog`（绑定 `XamlRoot`；`PrimaryButtonText`=确认按钮文案、`CloseButtonText="取消"`） | 模态 `Window.ShowDialog(owner)` 或应用内遮罩层 |
| 确认按钮 | danger 语义（A-06/A-14/A-44/A-47）；主按钮语义（A-45 合并） | `Button`（`DefaultButton`/danger 样式或自定义） | `Button`（danger/accent 样式） |
| 取消按钮 | 默认焦点（危险操作）；`Escape` 等同取消 | `ContentDialog` 取消按钮 | 模态 Window 取消按钮 |
| 结果 | 返回 bool：true=继续调用方动作；false=中止且不调用 Core | `ContentDialogResult` | 对话框返回值 |

### 9.2 确认矩阵（与 Action 一一对齐）

| 触发 Action | 触发场景/按钮 | 确认文案 | 确认按钮 | 取消按钮 | 确认后行为 |
|------------|--------------|---------|---------|---------|-----------|
| A-06 | 集合行「删除」 | 「删除该集合及其全部请求？」 | 「删除」（danger） | 「取消」 | 调用 `ICollectionService.DeleteAsync(id)`（见 5.3） |
| A-14 | 请求项行「删除」 | 「删除请求「{name}」？」（`{name}` = `SavedRequest.Name`） | 「删除」（danger） | 「取消」 | 调用 `ICollectionService.DeleteRequestAsync(id)`（见 5.3） |
| A-44 | 历史工具栏「清空」 | 「清空全部历史记录？」 | 「清空」（danger） | 「取消」 | 调用 `IHistoryService.ClearAsync()`（见 5.4） |
| A-47 | 工具栏「恢复」 | 「恢复将用备份覆盖当前全部本地数据（集合、环境、历史、设置），且不能撤销。确定继续？」 | 「恢复」（danger） | 「取消」 | 继续文件选择与 `RestoreDatabaseAsync`（见 5.3） |
| A-45 | 导入解析为 `ParsedPortableBackup` | 「将导入备份中的集合和环境，不会删除现有数据。完整数据库请用「恢复」。继续？」 | 「继续」（主按钮，accent） | 「取消」 | 继续 `ApplyImportAsync(parsed)`（见 5.3） |

### 9.3 交互约定

- 取消（点击取消按钮 / `Escape` / 关闭）→ 返回 false，不调用 Core，不改动任何数据与 UI 状态；不显示错误提示（仅按场景保留「已取消…」提示，如恢复取消「已取消恢复」）。
- 打开时焦点默认落在「取消」按钮（危险确认）或首个可操作按钮；关闭后焦点归还触发控件；键盘 `Tab` 可切换按钮、`Enter` 激活焦点按钮。
- 文案严格使用上表固定中文；不添加 emoji/感叹号堆叠。

## 10. 路由与导航定义（FX-122~125 等价）

- **无 URL 路由/页面路由**：双端为单窗口桌面应用（`Window`），无 `router`/URL scheme；导航状态由 `TinyPost.App.Shared` 本地 ViewModel 状态机维护：
  - 侧栏当前 Tab：`集合` / `历史`（默认 `集合`）；
  - 展开的集合集合（`HashSet<long>`，本地 UI 状态）；
  - 请求编辑器当前 Tab：`Auth` / `Params` / `Headers` / `Body` / `提取`（默认 `Headers`）；
  - 响应区当前 Tab：`Body` / `Headers` / `Redirects` / `Set-Cookie`（默认 `Body`；条件 Tab 仅在数据存在时显示）；
  - 模态框状态：`None` / `P-02 环境编辑器`（编辑当前激活环境或新建）/ `P-03 cURL 导入` / `P-04 提取到变量` / `P-05 确认对话框`（同一时刻仅一个模态框；打开期间屏蔽主页面快捷键，保留 `Escape`/`Ctrl+S` 弹窗上下文语义）；
  - 运行面板显示状态：运行中/结束报告（本地 UI 状态，可关闭隐藏）。
- **非持久化**：上述导航/展开/Tab/草稿状态不写库；持久化仅限业务数据（集合/请求项/环境/历史/设置）。
- **入口导航关系**：P-01 → P-02（顶栏 A-34）、P-01 → P-03（编辑器「导入 cURL」按钮）、P-01 → P-04（响应区「提取到变量」按钮）、P-01/P-02/P-01 → P-05（A-05/A-06/A-14/A-44/A-47/A-45）；关闭模态框回到 P-01。
- **双端一致**：导航状态命名与切换顺序一致；平台差异仅窗口装饰与对话框实现载体（`ContentDialog` vs 模态 `Window`）。

## 11. 全局一致性与双端等价（FX-126~137 等价）

| 检查维度 | 结论与证据 |
|---------|-----------|
| Action ↔ Core 契约 | 47/47 Action（A-01~A-47）与 `tinypost-client-ui-contract.md` §4.2 一致；每行均有 Core 方法/工具/平台端口与 DTO 字段来源；无契约外 Action、无未定义通道/方法名；危险/合并确认仅出现在规定 5 个 Action |
| DTO 字段来源 | 全部字段名为 `tinypost-client-api.md` §5.1 DTO/record 现有字段；页面未新增/改名任何 DTO 字段；`ExtractionHit`/`RunStepResult` 等取值路径与契约一致 |
| 字典/枚举 | 页面引用 13 个枚举全部来自 `03-common-enums.md`/`04-business-enum.md`（§3），无内联枚举字面量定义；状态/方法色语义不输出样式十六进制值（引用 `03-ui-conventions.md` 令牌） |
| 确认规则 | 危险操作确认矩阵成立：A-06、A-14、A-44、A-47（danger）与 A-45 备份合并（accent）均由 P-05 确认；取消不调用 Core；删除环境由 `TP_ENV_LAST_GUARD` 守卫 |
| insecure 警示条 | `AppSettings.Insecure == true` 时常驻顶栏下方、双端同文案；A-02 与 A-28（`-k`）可开启 |
| 二进制响应 | 不渲染文本，显示二进制说明卡 + 「保存原始响应」；搜索禁用；历史占位说明（TP-BR-09） |
| 快捷键 | `Ctrl+Enter` 发送；`Ctrl+S` 保存请求/保存环境/cURL 导入提交（按上下文）；`Escape` 关闭模态框；响应搜索 `Enter`/`Shift+Enter`；双端一致 |
| 可达性 | 焦点环可见、Tab 顺序合理、模态焦点管理、`Escape` 关闭、系统减少动效时禁用过渡；双端一致 |
| 主题/视觉 | 明暗主题跟随系统；墨水与纸令牌（身份绿/暖纸底/圆角 6·10·14/方法色/mono+等宽数字）；字体系统栈，禁止 webfont/CDN/WebView；状态色语义表见 §3 不输出样式十六进制值 |
| 双端等价 | 组件映射逐页给出 WinUI 3 与 Avalonia 两列；行为/文案/确认/快捷键/状态逻辑一致；平台差异仅限控件实现、文件对话框 API、窗口装饰、字体回退（TP-BR-03/UI-R8） |
| 无 Web 假设 | 无浏览器/前端框架组件假设；不使用 WebView；编辑器为原生多行等宽文本框（无语法高亮要求）；所有数据经 Core 服务/DTO |
| 文案质量（ER-04） | 用户可见文案直白中文；无 emoji/感叹号堆叠、无空洞夸赞、无系统腔；错误消息原样取 `TinyPostException.Message` |
| 不做边界 | 无云同步/账号/权限/审批/操作日志/多用户；无 GraphQL/gRPC/WebSocket；无代理抓包 |

## 12. 待复核（交互确认默认取值）

> 无人值守下，分册「Step 4 交互确认」7 项与少量交互细节按激活栈 `desktop-specs` 规约取默认；以下为默认取值，需在编码前/复核时确认。

| # | 交互确认项 | 默认取值 | 备选 / 说明 |
|---|-----------|---------|------------|
| 1 | 模块元信息（编码/App/业务类型/页面类型） | 模块编码 `tinypost-client`；App = TinyPost 双端原生桌面客户端（单窗口 1280×840，最小 960×640）；业务类型 = 单机工具（数据资产生命周期 + 工具执行，无审批/MQ）；页面类型 = hybrid + code 交互（侧栏/编辑器 Tab、模态框、拖拽、等宽编辑、响应搜索） | vue3-engine 的 DataListPage/DataCardPage 等组件名不适用；等价映射见 `desktop-specs/01-component-mapping.md` |
| 2 | 查询条件 | 侧栏搜索 `TextBox`：集合/请求项按 `CollectionInfo.Name`、`SavedRequest.Name/Url` 客户端过滤；历史按 `HistoryEntry.Method/Url/Status` 客户端过滤；响应区内搜索 `TextBox`（`TextSearch`）；历史一次取 50 条无分页 | 无服务端查询/分页；无筛选下拉/日期范围（单机小数据量） |
| 3 | 表格列/列表行字段 | 非表格，采用树/列表行；显示字段全部取 DTO：`CollectionInfo.Name` + 请求项计数；`SavedRequest.Method/Name/Url/Meta.RunEnabled/SortOrder/Id`；`HistoryEntry.Method/Url/StatusKind/DurationMs/CreatedAt`；`RunStepResult.Method/Name/StepStatus/Status/DurationMs/SizeBytes/Binary/ContentType/Error`；无序号列、无编码链接列、无金额列、无固定列 | 如需列自定义/固定列，后续迭代再评估 |
| 4 | operList / 权限 key | 无后端 operList、无权限 key（单用户全功能）；按钮显示/禁用由本地状态（空闲/发送中/运行中/已绑定请求项/已选集合/模态上下文）控制；行内与工具栏操作见各页控件表与 Action 表 | 如需权限体系（非本产品范围）另行扩展 |
| 5 | 表单分组/载体与按钮组合 | 请求编辑器：五 Tab（Auth / Params / Headers / Body / 提取），默认 Headers；头部字段（方法/URL）+ 操作按钮（发送/取消/保存/另存为/复制 cURL/导入 cURL/参与运行）；环境编辑器：名称 / 变量 / 客户端证书 / Cookie 罐 四区块，按钮 保存/删除/导出/关闭；cURL 导入：单多行命令输入 + 导入/取消；提取到变量：JSONPath + 变量名 + 写入当前环境/取消 | Tab 名称/顺序、默认 Tab（Headers）、弹窗载体（ContentDialog vs 模态 Window）可按平台与复核调整；表单字段来源见各页字段表 |
| 6 | 详情 Card 划分 | 响应区：概要行 + 工具行 + Tabs（Body / Headers / Redirects / Set-Cookie）；二进制用说明卡；提取提示与错误条独立展示。运行结果面板：摘要头（`Summary`+状态+中止/关闭）+ 步骤列表 + 每步提取结果展开。无审批记录/操作日志 Card（N/A） | Set-Cookie Tab 与 Redirects Tab 仅在对应数组非空时显示；运行面板位于主列响应区上方或下方可按实现微调（双端同布局） |
| 7 | 页面类型覆盖（hybrid/code） | P-01 主页面 hybrid + code（拖拽排序、等宽编辑器、响应搜索高亮）；P-02~P-05 模态框；不新增独立路由页面；导航状态不持久化 | 无独立设置页（顶栏内联）；无右键菜单要求（行操作按钮/菜单均可） |

**继承自上游的待复核口径（与 PRD §13.4 / D1 默认一致）**

| # | 事项 | 默认取值 |
|---|------|---------|
| 8 | 请求级 TLS/选项（A-20） | 界面入口为环境级 TLS 配置（P-02，A-40）与顶栏全局设置（A-02）；`SendRequestInput.TlsOverride` 为契约保留字段，不在页面新增控件 |
| 9 | 历史写入口径 | 仅收到 HTTP 响应（含 4xx/5xx）写入历史；网络失败/超时/取消不写入；`status=null` 仅兼容旧库（PRD §13.4） |
| 10 | 主题 | 仅跟随系统明暗，无独立主题设置项 |
| 11 | 编辑器初始草稿（新建/启动） | `Method=GET`、`Url={{baseUrl}}/api/health`、`Headers=[{Key:"Accept", Value:"application/json", Enabled:true}, 空行]`、`Body=""`、`BodyMode=Raw`、`Auth.Type=None`、`Query` 由 URL 解析（末尾空行）、`Extractors=[空行]`、`RunEnabled=true`（沿用 v0.2.0 `App.tsx` 初始状态） |
| 12 | 新建环境默认草稿 | `Name="新环境"`、变量 `baseUrl=http://127.0.0.1:8080` / `token=""` + 空行、`Tls` 空路径、`Cookies` 空罐（`Enabled=true, Items=[]`）、口令空（沿用 v0.2.0 `openEnvEditor`） |
| 13 | 运行步骤二进制响应 | 运行步骤行显示媒体类型/大小，不提供单独另存入口（需单请求发送后「保存原始响应」）；避免引入契约外 Action |
| 14 | cURL 导入成功后的 Tab | `ParsedCurl.BodyMode != Raw` 或 `ParsedCurl.Body` 非空 → 切到 Body Tab；否则切到 Headers Tab（沿用 v0.2.0 行为） |
| 15 | 响应区 Pretty/Raw 默认与搜索 | 默认 `Pretty=true`；响应搜索仅文本响应可用，二进制不提供 |
| 16 | 行内操作呈现 | 集合行/请求项行操作以可见按钮或 `MenuFlyout`/`ContextMenu`（双端各自原生菜单）；所有操作必须有可见入口与键盘可达；文案一致 |

## 13. 输出校验（FX 质量清单 + 双端等价清单 + 机械自检与逐条核查）

### 13.1 FX 质量清单（按双端桌面栈等价适配）

> 分册 FX-001~141 源自 Web/管理后台形态（DataListPage/DataCardPage、金额/币种/审批/分步表单等）；按激活栈规约做等价映射：不适用项标注 N/A 与原因，适用项逐项核查。

| FX 范围 | 检查主题（原编号） | 适配结果 | 说明 / 证据 |
|---------|------------------|---------|------------|
| FX-001~005 | 模块元信息（编码/App/业务类型/页面类型/设计文档路径） | ✅ 5/5 | §1（编码 `tinypost-client`、App、业务类型、页面类型、信息来源） |
| FX-006~016 | Action 定义（list/detail/save/delete/dict/operList/URL 三段式/外部域代理） | ✅（等价） | §2 47 Action 全量映射 Core 方法/工具/端口；无后端 operList/dict/权限 key/外部域代理（N/A，单机本地工具）；Action 编号与 UI 契约 §4.2 一致，无契约外 Action |
| FX-017~020 | 字典 Key 清单（分组/枚举类/筛选枚举/表单枚举） | ✅（等价） | §3 13 枚举清单与使用处；无后端 dict.batch（N/A）；列表搜索与表单枚举使用均在清单内 |
| FX-021~024 | 列表查询条件/组件/查询方式/匹配 | ✅（等价） | 侧栏搜索与响应搜索见 5.3/5.4/5.6；客户端过滤（无服务端查询方式/组件类型，N/A） |
| FX-025~040 | 表格列规则（序号/编码 link/枚举 dict/状态 colorTag/金额/单价/日期/名称宽度/固定列/列顺序/颜色配置） | ✅（适配）/ N/A | 无数据表格（树/列表行）；无序号/编码链接/金额/单价/币种/固定列（N/A）；状态色语义见 §3；日期 `CreatedAt` 仅历史行 tooltip；字段来源 DTO 无臆造 |
| FX-041~044 | 固定列/复选框列 | N/A | 无表格固定列；行内 `CheckBox` 仅用于 `HeaderItem.Enabled`/`QueryItem.Enabled`/`FormField.Enabled`/`UrlEncodedField.Enabled`/`ExtractRule.Enabled`/`Meta.RunEnabled`/`CookieJar.Enabled`/`StoredCookie.Secure`/`HostOnly` 等字段（与 DTO 对齐） |
| FX-045~050 | 导出/新增/operList/审批按钮/可见条件 | ✅（等价） | 导出按钮 A-07/A-41（契约）；新增集合 A-04；行内操作按本地状态显隐（无 operList/审批按钮，N/A）；无权限 key |
| FX-051 | 权限 key 格式 | N/A | 单用户全功能无权限 key（PRD §3/API §3.3） |
| FX-052~064 | 表单类型/载体/按钮组合/保存-取消行为/dirty/暂存文案 | ✅（等价） | 表单为 Tab/弹窗/内联（A-10/A-35/A-28/A-25）；保存/取消/关闭与危险确认见 5.5/6/7/8/9；无「暂存」文案；取消不提交；无分步表单保存/下一步/提交行为（N/A） |
| FX-065~086 | 分步表单/step_complete_status/generate-id/save-{business} | N/A | 本产品无分步表单、无审批/状态字段 |
| FX-087~104 | 表单字段组件（枚举 select/金额 InputNumber/标志位 switch/长文本 textarea/附件 upload/成组 modalSelect/子数组 Card） | ✅（适配）/ N/A | 枚举→`ComboBox`（AuthType/BodyMode/FormFieldType/HttpMethod）；标志位→`CheckBox`（Insecure/FollowRedirects/RunEnabled/Enabled/Secure/HostOnly/CookieJar.Enabled）；长文本→多行 `TextBox`（Body/cURL 命令）；附件→文件选择按钮 + 路径只读（TLS 证书/私钥/CA、multipart 文件字段）；金额/单价/税率/成组 modalSelect/附件上传 N/A（本产品无金额与关联选择字段） |
| FX-105~112 | 布局/Card 锚点/textarea 独占/条件显隐/dict 获取/外部域 proxy | ✅（适配） | 条件显隐：AuthType 凭据字段、BodyMode 体编辑区、GET/HEAD 禁 Body、Set-Cookie/Redirects Tab 条件显示、Insecure 警示条；无 dict.batch/外部域 proxy（N/A，本地枚举/进程内 Core） |
| FX-113~121 | 详情页（detail Card/排除审计字段/子表 list Card/数据源/审批记录 Card/操作日志 Card/withXxx） | ✅（适配）/ N/A | 响应区与运行面板卡片见 5.6/5.7；数据源 `HttpResponsePayload.*`、`RunStepResult.*`、`ExtractionHit.*`；无审计字段；无审批记录/操作日志 Card（N/A，TP-BR-10）；无 `withXxx` 按需加载（Core 一次返回完整快照） |
| FX-122~125 | 路由定义（路由表/分步路由/组件名 DataCardPage） | ✅（等价） | 桌面单窗口无 URL 路由（§10）；组件映射使用双端原生组件（不做 DataCardPage 强制映射） |
| FX-126~137 | 全局一致性（枚举筛选/表单/operList/字段来源/schema.actions/金额对齐颜色/语义色 hex） | ✅（等价） | §3/§11；无金额列；字段全部取 DTO；无后端 schema.actions；语义色表不输出样式十六进制值（引用设计令牌） |
| FX-138~141 | 文档版本与变更记录（属性表/版本格式/更新记录/初始行） | ✅ 4/4 | 文档头属性表、版本 v1.0、§14 更新记录含 v1.0 初始行 |

**FX 质量清单结果**：所有适用项 ✅；不适用项均已标注 N/A 及产品形态原因；无 ❌。

### 13.2 双端等价检查清单（`desktop-specs/01-component-mapping.md` §4）

| # | 检查项 | 结果 | 证据 |
|---|--------|------|------|
| 1 | 每页都有 WinUI 3 与 Avalonia 两列组件映射 | ✅ | P-01~P-05 各页结构/字段/控件/Action 表均含两列（5.1/5.2/5.3/5.4/5.5/5.6/5.7、6、7、8、9） |
| 2 | 每个 Action 都有双端触发点与 Core 服务方法 | ✅ | 47/47 Action 行含 WinUI 3 触发控件、Avalonia 触发控件、Core 调用（或草稿态/平台端口说明） |
| 3 | 所有危险操作有二次确认 | ✅ | P-05 确认矩阵：A-06、A-14、A-44、A-47（danger）、A-45 合并（accent）；删除环境由守卫拦截（§6.3/§9.2） |
| 4 | 空态/加载/错误/取消态齐全 | ✅ | 5.3/5.4/5.5/5.6/5.7/5.8/6.4/7.3/8.3/9.3 |
| 5 | 键盘焦点可见、Escape 关闭对话框、主要快捷键双端一致 | ✅ | §5.8/6.4/9.3/11（`Ctrl+Enter`、`Ctrl+S`、`Escape`、搜索 `Enter`/`Shift+Enter`） |
| 6 | 主题（明/暗）与设计令牌双端一致 | ✅ | §1/§3/§11（跟随系统、墨水与纸令牌、方法/状态色语义、无 hex 输出） |
| 7 | 页面不出现 Web 技术假设（无 HTML/CSS/React 组件名） | ✅ | 全文仅使用双端原生组件；无浏览器/前端框架假设；原生多行等宽编辑 |

### 13.3 机械自检表（D4 适配）

| # | 自检项 | 通过标准 | 结果 | 证据 |
|---|--------|---------|------|------|
| S1 | 归档路径与命名 | `{ws.interaction}/{usertype}/{module}/{module}.md` = `api-debugger/tinypost-client/tinypost-client.md` | ✅ | 文件实际路径 |
| S2 | 章节结构完整 | 模块元信息 / Action 定义 / 字典清单 / 页面清单 / 逐页 PageSpec（P-01~P-05）/ 路由 / 全局一致性 / 待复核 / 输出校验 / 更新记录齐全 | ✅ | §1~§14 |
| S3 | Action ↔ 契约一一对齐 | 47 个 Action（A-01~A-47）全部出现，无契约外 Action；每行有 Core 调用/字段来源 | ✅ | §2、各页 Action 表；逐条比对 UI 契约 §4.2 |
| S4 | 字段来源无臆造 | 所有 DTO/字段名均来自 `tinypost-client-api.md` §5.1/§5.10；无新增/改名 DTO 字段 | ✅ | 字段表与 Action 表列均标注 DTO 字段 |
| S5 | 枚举引用枚举池 | 13 个枚举全部来自 `03-common-enums.md`/`04-business-enum.md`，页内无内联枚举定义 | ✅ | §3 |
| S6 | 双端组件映射齐全 | 每页/区块/字段/Action 两列组件映射 | ✅ | §5.1~§5.7、§6~§9 |
| S7 | 交互确认默认 | 7 项交互确认 + 上游待复核项在「待复核」小节列明 | ✅ | §12（#1~#16） |
| S8 | 确认规则与快捷键 | 危险操作均有 P-05 确认；快捷键双端一致且集中列明 | ✅ | §9.2、§5.8、§11 |
| S9 | 文案质量（ER-04） | 无 emoji/感叹号堆叠、无空洞夸赞/系统腔；错误取 `TinyPostException.Message` | ✅ | 全文文案审阅 |
| S10 | 无占位符 | 无未替换占位符与空壳按钮（占位符类标记 0 处） | ✅ | 全文扫描 |
| S11 | 版本与变更记录 | 头属性表（版本 v1.0/最后更新/用户类型/模块/来源）与更新记录含 v1.0 行 | ✅ | 文档头、§14 |
| S12 | FX 质量清单与输出校验 | FX 009 组等价核查 + 双端等价 7 项 + 机械自检 12 项全过 | ✅ | §13.1~§13.4 |

### 13.4 逐条核查结论

- **输出校验结果：PASS**。47/47 Action 与 `tinypost-client-ui-contract.md` §4.2 对齐，字段全部来自 `tinypost-client-api.md` v1.0 DTO；13 枚举来自枚举池；WinUI 3 / Avalonia 双端映射齐全；待复核 7 项交互确认默认取值已列明；FX 质量清单适用项全过、不适用项均说明原因；双端等价 7 项全过；无占位符、无契约外 Action。

## 14. 文档版本与变更记录（FX-138~141）

| 版本 | 日期 | 变更 | 评审 |
|------|------|------|------|
| v1.0 | 2026-12-19 | 初始生成（模块 tinypost-client）：基于 `tinypost-client-api.md` v1.0 + `tinypost-client-ui-contract.md` v1.0 与 `prd-tinypost-client.md` v1.0；P-01 主窗口·集合调试页 + P-02 环境编辑器 + P-03 cURL 导入 + P-04 提取到变量 + P-05 确认对话框；47 Action 与契约一一对齐；逐页 WinUI 3 / Avalonia 双端组件映射；交互确认 7 项默认取值与上游待复核项列明于 §12；FX 质量清单（等价适配）与双端等价/输出校验通过 | 无人值守默认（按 desktop-specs 规约） |
