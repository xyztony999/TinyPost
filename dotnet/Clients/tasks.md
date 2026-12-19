# tinypost-client 前端代码生成任务清单（tasks.md）

> 输入：PageSpec `profiles/tinypost/workspace/02-detailed/interaction/api-debugger/tinypost-client/tinypost-client.md` v1.0（P-01~P-05 / A-01~A-47）；
> D3 契约 `profiles/tinypost/workspace/02-detailed/api/tinypost-client-api.md` v1.0、`tinypost-client-ui-contract.md` v1.0；
> 枚举池 `profiles/tinypost/workspace/01-solution/common-spec/04-business-enum.md`、`03-common-enums.md`；
> 规约 `desktop-specs/01-component-mapping.md`、`02-code-templates.md`、`03-ui-conventions.md`；规则 `desktop-frontend-rules.md`、`tinypost-business-rules.md`。
> 代码根：`dotnet/Clients`（解决方案 `TinyPost.Clients.sln`）。

## 任务状态

| 任务 | 状态 | 产物 / 说明 |
|------|------|-------------|
| F01 PageSpec 与契约分析 | [x] | 本文件「页面清单」「Action 映射」「双端对齐核对」；47 Action 与 D3 契约一一对应，无契约外 Action |
| F02 工程骨架 | [x] | `TinyPost.Clients.sln`、`src/TinyPost.App.Shared`（net8.0 MVVM）、`src/TinyPost.WinUI`（WinUI 3 / net8.0-windows10.0.19041.0 / x64）、`src/TinyPost.Avalonia`（Avalonia 11 / net8.0）、`tests/TinyPost.App.Shared.Tests`（xUnit）；sln 默认 `Debug|Any CPU` 映射 WinUI 到 `x64` |
| F03 共享表现层 | [x] | `TinyPost.App.Shared`：`MainViewModel`（partial：核心/集合/编辑器/执行/环境/导入导出）、`RequestEditorViewModel`、`ResponseViewModel`、`RunPanelViewModel`、`EnvEditorViewModel`、`CurlImportViewModel`、`ExtractDialogViewModel`、`ConfirmDialogViewModel`、`PromptDialogViewModel`、行 ViewModel、显示语义 `EnumLabels`/`TonePalette`；只依赖 `TinyPost.Core` 公开接口/DTO/Utilities 与两个平台端口 |
| F04 WinUI 3 客户端 | [x] | `MainWindow.xaml(.cs)`：P-01 主页面 + P-02/P-03/P-04/P-05/输入框 `ContentDialog`；`Controls/HighlightTextView`；`Services/FileDialogService`（FileOpenPicker/FileSavePicker + InitializeWithWindow）；`Services/ClipboardService`；`App.xaml` 墨水与纸令牌/明暗主题；`Theme.cs` 语义色；键盘加速器快捷键；指针拖拽排序；系统主题跟随与最小窗口 |
| F05 Avalonia 客户端 | [x] | `MainWindow.axaml(.cs)`：P-01 主页面 + P-02/P-03/P-04/P-05/输入框应用内遮罩模态；`Controls/HighlightTextView`；`Services/FileDialogService`（StorageProvider）；`Services/ClipboardService`（TopLevel.Clipboard）；`App.axaml` FluentTheme + 墨水与纸令牌 + 明暗主题（RequestedThemeVariant=Default）；快捷键/拖拽/焦点移入/最小窗口 |
| F06 双端功能对齐核对 | [x] | 逐 Action 双端核对表见下；双端共用同一 `MainViewModel`，行为/文案/确认规则/快捷键一致；差异仅限控件实现、对话框载体、文件对话框 API、窗口装饰与字体回退 |
| F07 构建与合规门禁 | [x] | `dotnet build dotnet/Clients/TinyPost.Clients.sln --nologo` 退出码 0（0 警告 0 错误）；`dotnet test dotnet/Clients/tests/TinyPost.App.Shared.Tests/TinyPost.App.Shared.Tests.csproj --nologo` 27/27 通过；`desktop-frontend-rules.md` CRITICAL 自检与 grep 证据见下 |

## 页面清单（双端载体）

| 页面 | 类型 | WinUI 3 | Avalonia UI 11 | 实现位置 |
|------|------|---------|----------------|----------|
| P-01 主窗口·集合调试页 | 主页面（hybrid + code 交互） | `Window` + `Grid` 两栏（顶栏/警示条/侧栏 `TabView` + 右侧编辑器 `TabView`/运行面板/响应 `TabView`） | `Window` + `Grid` 两栏（顶栏/警示条/侧栏 `TabControl` + 右侧编辑器 `TabControl`/运行面板/响应 `TabControl`） | `MainWindow.xaml` / `MainWindow.axaml`（共用 `MainViewModel`） |
| P-02 环境编辑器 | 模态表单页 | `ContentDialog`（`EnvEditorDialog`，绑定 `XamlRoot`） | 应用内遮罩模态（`EnvPanel`） | 同上 + `EnvEditorViewModel` |
| P-03 cURL 导入 | 模态表单页 | `ContentDialog`（`CurlImportDialog`） | 应用内遮罩模态（`CurlPanel`） | 同上 + `CurlImportViewModel` |
| P-04 提取到变量 | 模态表单页 | `ContentDialog`（`ExtractDialog`） | 应用内遮罩模态（`ExtractPanel`） | 同上 + `ExtractDialogViewModel` |
| P-05 确认对话框 | 通用模态 | `ContentDialog`（`ConfirmDialog`，危险/主按钮样式按 `IsDanger` 切换） | 应用内遮罩模态（`ConfirmPanel`，确认按钮背景按 `ConfirmTone` 渲染） | 同上 + `ConfirmDialogViewModel` |
| 通用文本/选择输入（A-04/05/11/12 的「输入名称/选择集合」控件） | 通用模态 | `ContentDialog`（`PromptDialog`） | 应用内遮罩模态（`PromptPanel`） | 同上 + `PromptDialogViewModel`（PageSpec 允许的输入名称确认控件实现细节，非契约外 Action） |

## Action 映射（PageSpec A-01~A-47 ↔ Core ↔ 双端触发/组件）

| Action | 页面/区块 | Core 服务 / 工具 / 端口 | WinUI 3 触发 / 组件 | Avalonia UI 11 触发 / 组件 | 核对 |
|--------|----------|------------------------|--------------------|---------------------------|------|
| A-01 | P-01 启动 | `TinyPostCoreFactory.Create` → `InitializeAsync` → `Settings.GetAsync` → `Environments.EnsureDefaultEnvironmentAsync` → `Collections.ListAsync` → `ListRequestsAsync(null)` → `History.ListAsync(50)` | 启动自动（`MainWindow.OnRootLoaded`）；启动遮罩「正在加载本地数据…」/错误「重试/退出」 | 启动自动（`MainWindow.OnOpened`）；启动遮罩同文案 | ✅ |
| A-02 | 顶栏设置 | `ISettingsService.GetAsync` / `SaveAsync` | `NumberBox` + 两个 `CheckBox`（内联即改即存；超时 1–300 钳制） | `NumericUpDown` + 两个 `CheckBox`（同行为/文案） | ✅ |
| A-03 | 集合侧栏 | `ICollectionService.ListAsync` + `TextSearch.FindSpans` | 搜索 `TextBox` + `ItemsControl` + `HighlightTextView` 高亮 | 搜索 `TextBox` + `ItemsControl` + `HighlightTextView` 高亮 | ✅ |
| A-04 | 集合侧栏 | `ICollectionService.CreateAsync` | 工具栏「新建」→ `PromptDialog`（输入集合名称） | 工具栏「新建」→ `PromptPanel`（同文案） | ✅ |
| A-05 | 集合侧栏 | `ICollectionService.RenameAsync` | 集合行「重命名」→ `PromptDialog` | 集合行「重命名」→ `PromptPanel` | ✅ |
| A-06 | 集合侧栏 | `ICollectionService.DeleteAsync` | 集合行「删除」→ `ConfirmDialog`（「删除该集合及其全部请求？」/删除 danger/取消） | 集合行「删除」→ `ConfirmPanel`（同文案/同语义） | ✅ |
| A-07 | 集合侧栏 | `IImportExportService.ExportCollectionJsonAsync` + `IFileDialogService.SaveFileAsync` + `SaveTextFileAsync` | 集合行「导出」→ `FileSavePicker`（`<集合名>.json`，JSON 过滤器） | 集合行「导出」→ `StorageProvider.SaveFilePickerAsync`（同过滤器/默认名） | ✅ |
| A-08 | 集合侧栏 | `ICollectionService.ListRequestsAsync` | 请求项 `ItemsControl`（SortOrder/Id 升序） | 请求项 `ItemsControl`（同序） | ✅ |
| A-09 | 侧栏→编辑器 | 已加载 `SavedRequest` DTO 绑定（无新服务调用） | 请求项行主按钮 `OpenCommand` → 编辑器五 Tab/绑定提示/响应清空 | 同左 | ✅ |
| A-10 | 编辑器 | `ICollectionService.SaveRequestAsync`（更新/覆盖） | 头部「保存/覆盖保存」按钮 + `Ctrl+S` | 同左 | ✅ |
| A-11 | 编辑器 | `ICollectionService.ListAsync` + `SaveRequestAsync`（Id=null） | 头部「另存为」→ 无集合先引导创建 → 选择集合与请求名称 | 同左 | ✅ |
| A-12 | 集合侧栏 | `ICollectionService.RenameRequestAsync` | 请求项行「重命名」→ `PromptDialog` | 请求项行「重命名」→ `PromptPanel` | ✅ |
| A-13 | 集合侧栏 | `ICollectionService.SaveRequestAsync`（`InsertAfterId`） | 请求项行「复制」→ 副本插入原项之后 | 同左 | ✅ |
| A-14 | 集合侧栏 | `ICollectionService.DeleteRequestAsync` | 请求项行「删除」→ `ConfirmDialog`（「删除请求「{name}」？」/删除 danger） | 同左 | ✅ |
| A-15 | 集合侧栏 | `RequestOrder.MoveId` + `ICollectionService.ReorderRequestsAsync` | 拖拽把手（`PointerPressed/Moved/Released` + 命中行 `DataContext` 定位）→ 乐观更新/失败回滚；搜索态禁用（tooltip「清除搜索后再排序」） | 同左（Avalonia 指针捕获 + `InputHitTest`） | ✅ |
| A-16 | 请求项行/编辑器 | `ICollectionService.SaveRequestAsync`（`Meta.RunEnabled`） | 行内 `CheckBox` + 编辑器头部 `CheckBox`（双向同步） | 同左 | ✅ |
| A-17 | 编辑器 | 草稿；`QueryBuilder.*` | 方法 `ComboBox`、URL `TextBox`、Params Tab 行编辑（双向同步 URL） | 同左 | ✅ |
| A-18 | 编辑器 Body Tab | 草稿；`IFileDialogService.OpenFileAsync`；`MultipartBuilder`/`UrlEncodedBuilder`（发送由 Core） | BodyMode `ComboBox`、raw 多行 `TextBox`、form-data 行（类型 `ComboBox`/值/文件选择/文件名/Content-Type）、urlencoded 行 | 同左（`Watermark` 等 Avalonia 对应控件） | ✅ |
| A-19 | 编辑器 Auth Tab | 草稿；`AuthConfig`（发送/复制 cURL 时由 Core `AuthApplier`） | AuthType `ComboBox` + 条件凭据（`PasswordBox` 密码） | 同左（`TextBox PasswordChar`） | ✅ |
| A-20 | 编辑器头部 | `Environments.ListAsync`/`GetActiveAsync`、`Settings.GetAsync`（展示）；`TlsOverride` 契约保留 | 「编辑环境 TLS」按钮 + `ActiveTlsSummary`（激活环境 TLS/超时/重定向/insecure） | 同左 | ✅ |
| A-21 | 编辑器 | `IRequestExecutionService.SendAsync`（`RequestId="composer"` + 会话口令） | 「发送」按钮 + `Ctrl+Enter`；响应区/错误条/提取提示 | 同左 | ✅ |
| A-22 | 编辑器 | 取消 CTS + `IHttpService.Cancel("composer")` | 发送中显示「取消」按钮 | 同左 | ✅ |
| A-23 | 响应区 | `ContentTypeHelper.*`、`ResponseBodyFormatter.PresentBody`、`XmlFormatter.Format`、`ByteSizeFormatter.Format` | 响应概要行 + Body/Headers/Redirects/Set-Cookie `TabView`（条件 Tab）+ 二进制说明卡 | 同左（`TabControl`） | ✅ |
| A-24 | 响应区 | `TextSearch.FindSpans`/`IndexToPos` | 搜索 `TextBox` + 上一个/下一个 + `n/total` + 行列位置 + `HighlightTextView` 高亮；`Enter`/`Shift+Enter` | 同左 | ✅ |
| A-25 | P-04 提取到变量 | `IRequestExecutionService.ExtractToActiveEnvironmentAsync` | 响应区「提取到变量」→ `ExtractDialog`（JSONPath/变量名/写入当前环境） | 同左（`ExtractPanel`） | ✅ |
| A-26 | 响应区 | 文本：`SaveFileAsync` + `SaveTextFileAsync`；二进制：`SaveFileAsync` + `IHttpService.SaveBinaryResponseAsync("composer", path)` | 「存文件」/「保存原始响应」按钮 → 原生保存对话框 | 同左 | ✅ |
| A-27 | 编辑器 | `Environments.GetActiveAsync`、`VariableRenderer.*`、`AuthApplier.Apply`、`CurlBuilder.Build`、`IClipboardService.SetTextAsync` | 「复制 cURL」按钮 → 剪贴板（成功/失败 Toast） | 同左 | ✅ |
| A-28 | P-03 cURL 导入 | `CurlParser.Parse`；`Insecure` 时 `ISettingsService.SaveAsync` | 编辑器「导入 cURL」→ `CurlImportDialog`；`Ctrl+S` 导入/`Esc` 取消；回填并切换 Tab | 同左（`CurlPanel`） | ✅ |
| A-29 | 集合侧栏 | `ICollectionRunService.RunAsync`（`IProgress<RunProgressEvent>`） | 集合行「运行」→ 运行面板实时步骤；运行中禁用发送/重复运行 | 同左 | ✅ |
| A-30 | 运行面板 | `RunProgressEvent`/`RunStepResult`/`CollectionRunResult` | 步骤行（方法徽标/名称/状态/状态码/耗时/二进制信息/错误）+ 摘要头 + 关闭 | 同左 | ✅ |
| A-31 | 运行面板 | 取消运行 CTS（`Status=Cancelled` 结果） | 「中止运行」danger 按钮（运行中可见） | 同左 | ✅ |
| A-32 | 编辑器 提取 Tab | 草稿；`JsonPathEvaluator.ExtractByRules`（提取试算） | 规则行（路径/变量/启用/删除，尾行自动补）+ 提取试算卡 | 同左 | ✅ |
| A-33 | 运行面板/响应区 | `ExtractionHit`（`SendRequestResult.ExtractionHits` / `RunStepResult.ExtractionHits`） | 步骤行「提取结果/收起提取」展开 + 空态「该步骤没有提取结果」；响应区 hits 列表 | 同左 | ✅ |
| A-34 | P-02 环境编辑器 | `IEnvironmentService.GetActiveAsync`（编辑）/ 新建默认草稿 | 顶栏「编辑变量」/「新建环境」→ `EnvEditorDialog` | 同左（`EnvPanel`） | ✅ |
| A-35 | P-02 | `IEnvironmentService.SaveAsync`（`MakeActive=true`）；口令写内存字典 | 「保存」/`Ctrl+S`（`PrimaryButtonText="保存"`） | 「保存」/`Ctrl+S` | ✅ |
| A-36 | P-02 | `IEnvironmentService.DeleteAsync`（`TP_ENV_LAST_GUARD` 守卫） | 「删除环境」danger 按钮（无确认框；错误内联显示） | 同左 | ✅ |
| A-37 | 顶栏 | `IEnvironmentService.SetActiveAsync` → `ListAsync` | 环境下拉 `ComboBox`（忙碌禁用，失败回退选择） | 同左 | ✅ |
| A-38 | P-02 | 草稿；`VariableRenderer.ToMap/Render`（随保存/复制 cURL） | 变量行（key/value/删除，尾行自动补空行） | 同左 | ✅ |
| A-39 | P-02 | `IEnvironmentService.GetCookieJarAsync` / `SaveEnvironmentInput.Cookies`（随保存） | Cookie 启用 `CheckBox` + 条目行（name/value/domain/path/expires/Secure/HostOnly/删除） | 同左 | ✅ |
| A-40 | P-02 | `IFileDialogService.OpenFileAsync`（证书/私钥/CA 过滤器）；`SaveAsync(Tls)`；口令仅内存 | 只读路径框 + 选择按钮 + `PasswordBox` 口令 | 只读路径框 + 选择按钮 + `TextBox PasswordChar` | ✅ |
| A-41 | P-02 | `ExportEnvironmentJsonAsync` + `SaveFileAsync` + `SaveTextFileAsync` | 「导出环境」按钮 → `<环境名>.json`；结果内联 + Toast | 同左 | ✅ |
| A-42 | 历史侧栏 | `IHistoryService.ListAsync(50)` + `TextSearch.FindSpans` | 历史 Tab：搜索 + 列表（method/url/状态徽标/耗时；CreatedAt tooltip）；切换 Tab/发送/运行刷新 | 同左 | ✅ |
| A-43 | 历史侧栏→编辑器 | 已加载 `HistoryEntry` DTO 绑定（无新服务调用） | 历史行按钮 → 回填请求定义与响应快照，解除已保存绑定 | 同左 | ✅ |
| A-44 | 历史侧栏 | `IHistoryService.ClearAsync` | 「清空」→ `ConfirmDialog`（「清空全部历史记录？」/清空 danger） | 同左（`ConfirmPanel`） | ✅ |
| A-45 | 侧栏工具栏 | `OpenFileAsync` → `ParseImportFileAsync` →（`ParsedPortableBackup` 确认）→ `ApplyImportAsync`；刷新设置 | 「导入」→ `ConfirmDialog`（备份合并 accent）→ 刷新/展开/切集合 Tab/成功 Toast | 同左（`ConfirmPanel`） | ✅ |
| A-46 | 侧栏工具栏 | `SaveFileAsync`（`tinypost-backup-YYYY-MM-DD-HH-MM-SS.db`，db 过滤器）→ `BackupDatabaseAsync` | 「备份」按钮 | 同左 | ✅ |
| A-47 | 侧栏工具栏 | `Confirm` → `OpenFileAsync`（db 过滤器）→ `RestoreDatabaseAsync` → 全量重载/清空口令/清空响应与运行面板/Editor 草稿 | 「恢复」→ `ConfirmDialog`（固定危险文案）→ 文件选择 → 全量刷新 | 同左（`ConfirmPanel`） | ✅ |

## F06 双端功能对齐核对（UI-R2）

| 检查项 | 结果 | 证据 |
|--------|------|------|
| P-01~P-05 每页双端实现 | ✅ | WinUI `MainWindow.xaml`（5 个 `ContentDialog` + 主页面）；Avalonia `MainWindow.axaml`（主页面 + 5 个模态面板 + 遮罩层） |
| 47/47 Action 双端有触发点 | ✅ | 上表双端列均为实际 XAML 控件/命令绑定（`Command="{Binding ...}"` / 行 ViewModel 命令）；双端绑定同一 `MainViewModel` 命令 |
| 危险操作二次确认与按钮语义 | ✅ | `ConfirmDialogViewModel.IsDanger` → WinUI `DangerButtonStyle` / Avalonia `ConfirmTone` 背景；A-06/A-14/A-44/A-47 danger；A-45 主按钮；A-36 由 Core 守卫 `TP_ENV_LAST_GUARD` 拦截（无确认框） |
| 空态/加载/错误/取消态 | ✅ | 集合/请求项/搜索无匹配/历史/响应/运行面板空态文案；启动遮罩；发送中/运行中忙碌指示；错误条 `TinyPostException.Message`；取消「已取消」与返回 `Status=Cancelled` 结果 |
| 快捷键双端一致 | ✅ | WinUI `KeyboardAccelerator`（RootGrid + 对话框）+ `KeyDown` 搜索框；Avalonia Window Tunneling `KeyDown` + 搜索框 `KeyDown`；均转交 `MainViewModel.HandleCtrlEnterCommand`/`HandleCtrlSCommand`/`HandleEscapeCommand` 与 `SearchNext/PreviousCommand` |
| 焦点可见 / 减少动效 | ✅ | WinUI 主题字典重写 `FocusVisualPrimaryBrush`（2px accent）与默认 FocusVisual；Avalonia FluentTheme 焦点视觉；双端未定义过渡动画 |
| 主题与设计令牌 | ✅ | WinUI `App.xaml` Light/Dark `ThemeDictionaries` + `UISettings` 跟随系统 + `RootGrid.RequestedTheme`；Avalonia `RequestedThemeVariant="Default"` + `ThemeDictionaries` + `DynamicResource`；`TonePalette` 双端同色值（身份绿/暖纸底/圆角 6·10·14/方法色/状态语义/mono 字体栈） |
| insecure 警示条 | ✅ | `MainViewModel.IsInsecureWarningVisible`/`InsecureWarningText`；双端顶栏下方常驻条，文案「已允许不安全证书，TLS 证书校验已关闭——仅建议用于内网自签环境」 |
| 二进制响应（TP-BR-09） | ✅ | `ResponseViewModel.IsBinary` 分支：不渲染文本、显示类型/大小/「保存原始响应」、搜索/提取禁用；测试 `SaveResponse_TextAndBinaryResponses` 覆盖字节另存 |
| 平台隔离（UI-R8） | ✅ | `grep -rnE "Avalonia" dotnet/Clients/src/TinyPost.WinUI` 无命中；`grep -rnE "Microsoft\.UI\.Xaml|Windows\.UI" dotnet/Clients/src/TinyPost.Avalonia` 无命中；WinUI/Avalonia 互不引用 |

## F07 构建与合规门禁证据（2026-12-19）

| 检查 | 命令 | 结果 |
|------|------|------|
| UI-R1 构建门禁 | `dotnet build dotnet/Clients/TinyPost.Clients.sln --nologo`（仓根） | 退出码 0；`已成功生成。 0 个警告 0 个错误`；TinyPost.WinUI 与 TinyPost.Avalonia 均编译通过 |
| 单元测试 | `dotnet test dotnet/Clients/tests/TinyPost.App.Shared.Tests/TinyPost.App.Shared.Tests.csproj --nologo` | 27/27 通过（真实 Core + 临时 SQLite + 本地 HttpListener；覆盖 A-01~A-47 行为、确认文案、错误消息、导入导出备份恢复、二进制另存、取消/中止、Set-Cookie、提取回写） |
| UI-R3 核心边界 | `grep -rnE "SqliteConnection\|new HttpClient\|HttpClient\(" dotnet/Clients/src --exclude-dir=bin --exclude-dir=obj` | 无命中；ViewModel 仅调用 `TinyPost.Core` 公开服务/DTO/Utilities |
| UI-R4 离线与红线 | `grep -rniE "WebView\|cdn\.\|telemetry\|sentry\|analytics" dotnet/Clients/src --exclude-dir=bin --exclude-dir=obj`；远程 URL 复核 | 无命中（仅默认环境 `baseUrl=http://127.0.0.1:8080` 按 PageSpec 待复核 #12 为本地回环地址与 XAML xmlns） |
| UI-R6 无占位符 | `grep -rnE "TODO\|lorem\|NotImplementedException\|NotSupportedException\(\"待" dotnet/Clients/src --exclude-dir=bin --exclude-dir=obj` | 无命中 |
| UI-R8 平台隔离 | 见上「双端对齐核对」 | 无命中 |
| UI-R9 数据路径 | `TinyPostApp.CreateDefaultViewModel` 使用 `TinyPostCoreFactory.Create(new TinyPostCoreOptions { DatabasePath = null })` | 默认路径由 Core `AppPaths` 定位（Windows `%APPDATA%/tinypost`、Linux `~/.config/tinypost`） |

## 说明 / 偏差

- 共享表现层与两端 UI 不复制核心业务逻辑；变量渲染、JSONPath、Cookie、cURL/Postman/便携解析、执行编排全部调用 `TinyPost.Core`。
- WinUI 3 包版本为 `Microsoft.WindowsAppSDK 1.8.260921001` + `Microsoft.Windows.SDK.BuildTools 10.0.26100.4654`（本机 NuGet 缓存可还原稳定版；1.6 的 MrtCore.PriGen 目标依赖未安装的 VS AppxPackage 任务）；Avalonia 11.2.7；CommunityToolkit.Mvvm 8.4.2；xUnit 2.9.3 / Microsoft.NET.Test.Sdk 17.12.0 / xunit.runner.visualstudio 2.8.2（全部本机缓存，无需新依赖安装）。
- Avalonia 使用应用内遮罩模态（PageSpec 允许「模态 Window.ShowDialog 或应用内遮罩层」）；WinUI 使用 `ContentDialog`。
- 未运行 GUI 窗口手工走查（本环境未启动桌面会话）；双端运行时绑定路径按 ViewModel 属性逐项静态核对，建议集成阶段启动两端窗口做一次 UI 走查。
