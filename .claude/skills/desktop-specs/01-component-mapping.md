# 01 — 交互组件映射（D4 `{stack.specs}`）

> 📎 全文级参考示例声明（参考实现）：本文中的项目路径、控件名与标识符仅为参考示例，执行以项目实际与 PageSpec 为准。

## 1. 产品形态与双端要求

TinyPost 客户端是单窗口本地桌面工具（默认 1280×840，最小 960×640；单用户全功能）。一套 PageSpec 同时服务两个平台实现：

- **Windows 客户端**：WinUI 3（Windows App SDK，C#/.NET 8，x64）
- **Linux 客户端**：Avalonia UI 11（C#/.NET 8，麒麟 V10 SP3 arm64 / 通用 Linux x64）

PageSpec 文档中的每个页面/区块/字段/Action 必须给出 **WinUI 3 组件** 与 **Avalonia 组件** 的映射列；行为、文案、快捷键、确认规则双端一致；平台差异只允许出现在组件实现层（如文件选择器 API）。

## 2. 通用组件映射表

| 交互概念 | WinUI 3（Windows） | Avalonia UI（Linux） |
|---------|-------------------|---------------------|
| 应用窗口 | `Window`（`ExtendsContentIntoTitleBar` / 自定义标题栏可选） | `Window`（SystemDecorations / 自定义标题栏可选） |
| 顶栏 | `Grid` + `StackPanel`（品牌、环境 `ComboBox`、按钮） | `Grid` + `StackPanel`（同布局） |
| 侧栏 Tab（集合/历史） | `NavigationView`/`TabView` 或自绘 `Grid` + 切换按钮 | `TabControl` 或 `Grid` + `ToggleButton` 切换 |
| 集合/请求项树 | `TreeView` 或分组 `ListView` + `ItemsRepeater` | `TreeView` 或 `ListBox` + `ItemsControl` |
| 列表行/可点击项 | `ListView`/`Button` 样式化行 | `ListBox`/`Button` 样式化行 |
| 拖拽排序 | `ListView` 的拖拽事件（`DragItemsStarting`/`Drop`）或指针事件 | `ListBox` + `AllowDrop`/`DragDrop.DoDragDrop` 或指针事件 |
| 文本输入（单行/多行） | `TextBox`（`AcceptsReturn` 多行时） | `TextBox`（`AcceptsReturn`/`TextWrapping`） |
| 代码/原始体编辑器 | `TextBox` 多行 + mono 字体 + 等宽渲染（不做语法高亮可接受；如实现需离线） | `TextBox` 多行 + mono 字体（或可选 AvaloniaEdit，仅离线包） |
| 下拉选择 | `ComboBox` | `ComboBox` |
| 复选框/开关 | `CheckBox` / `ToggleSwitch` | `CheckBox` / `ToggleSwitch` |
| 数字输入（超时） | `NumberBox` 或 `TextBox`+校验 | `NumericUpDown` 或 `TextBox`+校验 |
| 主/次/危险按钮 | `Button`（`AccentButtonStyle`/自定义） | `Button`（`Classes="accent|danger"`/自定义） |
| Tab 切换（编辑器五 Tab） | `TabView` 或自绘 `TabControl` 风格 | `TabControl` |
| 响应区/结果面板 | `ScrollViewer` + `TextBlock`/`ItemsRepeater` + 等宽字体 | `ScrollViewer` + `TextBlock`/`ItemsControl` + 等宽字体 |
| 提示/错误条（InfoBar） | `InfoBar` 或自绘 `Border`+`TextBlock` | 自绘 `Border`+`TextBlock` |
| 模态对话框（环境编辑/cURL 导入/提取到变量） | `ContentDialog`（绑定 `XamlRoot`） | 自定义模态 `Window.ShowDialog(owner)` 或应用内遮罩层 |
| 确认框（删除/清空/恢复） | `ContentDialog`（主/危险按钮） | 模态 `Window`（同按钮布局） |
| 右键/更多菜单 | `MenuFlyout` | `ContextMenu` / `MenuFlyout` |
| 文件选择（打开） | `Windows.Storage.Pickers.FileOpenPicker`（`InitializeWithWindow` 绑定主窗口 HWND） | `TopLevel.StorageProvider.OpenFilePickerAsync` |
| 文件保存（另存响应/导出/备份） | `FileSavePicker`（同上）或 `SaveFileDialog` 替代方案 | `StorageProvider.SaveFilePickerAsync` |
| 通知/Toast | `InfoBar`（页内）或应用内通知条（不依赖系统 Toast） | 应用内通知条 |
| 图标 | `FontIcon`/`PathIcon`（系统 `Segoe Fluent Icons` 或内嵌 `Path`） | 内嵌 `PathIcon`/`Path` 矢量几何 |
| Tooltip | `ToolTipService.ToolTip` | `ToolTip.Tip` |
| 进度/忙碌指示 | `ProgressRing` | `ProgressBar IsIndeterminate` |

> 说明：不使用 WebView、不引入 CDN/远程字体；编辑器不要求 CodeMirror 等价语法高亮，但必须支持 raw 文本/多行编辑、monospace 展示、Tab 缩进与等宽换行策略清晰。

## 3. 页面结构与状态表达

PageSpec 按 design skill D4 模板输出，同时细化以下双端约定：

1. **模块元信息**：窗口标题 `TinyPost`、默认/最小尺寸、两栏布局（侧栏 + 主列）或 PageSpec 定义的自适应布局；明暗主题跟随系统。
2. **Action 表**：每个 Action 标注：触发控件（双端）、调用的 Core 服务方法（来自 D3 契约）、前置校验、成功/失败反馈、确认规则（危险操作二次确认）、快捷键。
3. **字段与控件**：每个字段给 label、类型、校验、控件（双端）、空态/错误态文案。
4. **空态/加载/错误**：
   - 空态：说明现在能做什么（如「还没有集合。可新建，或导入 Postman / TinyPost JSON。」）
   - 加载：列表/请求进行中可见忙碌态，可取消（发送/集合运行）
   - 错误：中文可读原因 + 下一步；错误条/内联提示不得静默失败
5. **快捷键**：`Ctrl+Enter` 发送、`Ctrl+S` 保存/导入/保存环境（按上下文）、`Escape` 关闭对话框；双端一致。
6. **insecure 警示条**：顶栏勾选「允许不安全证书」时显示常驻警示条（TP-BR-08），双端相同。
7. **二进制响应**：不走文本渲染，显示类型/大小与「保存原始响应」操作（TP-BR-09）。

## 4. 双端等价检查清单（D4 自检 / Gate 1 等价项）

- [ ] 每页都有 WinUI 3 与 Avalonia 两列组件映射
- [ ] 每个 Action 都有双端触发点与 Core 服务方法
- [ ] 所有危险操作有二次确认（清空历史、删除集合/请求项、恢复备份等）
- [ ] 空态/加载/错误/取消态齐全
- [ ] 键盘焦点可见、Escape 关闭对话框、主要快捷键双端一致
- [ ] 主题（明/暗）与设计令牌双端一致（见 03-ui-conventions）
- [ ] 页面不出现 Web 技术假设（无 HTML/CSS/React 组件名）
