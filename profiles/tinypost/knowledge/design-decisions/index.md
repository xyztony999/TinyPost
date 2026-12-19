# 设计决策

> 每条决策含：决策点 / 选择 / 理由。来源：README、提交历史与 D0 澄清（2026-12-19 tinypost-client 拆分）复核。
> 2026-12-19 变更管理：v0.2.0 Electron 基线决策 D-01~D-04、D-06、D-07 已被新决策取代（见文末「已取代」）；业务语义决策 D-05、D-08~D-12 沿用。

## 当前架构决策（tinypost-client）

| # | 决策点 | 选择 | 理由 |
|---|--------|------|------|
| D-13 | Windows 客户端框架 | WinUI 3（Windows App SDK 1.6，C#/.NET 8，win-x64，非打包自包含） | 用户确认双端原生拆分；Windows 平台原生 UI 与系统集成；非打包自包含免 MSIX 签名与商店依赖 |
| D-14 | Linux 客户端框架 | Avalonia UI 11（C#/.NET 8，麒麟 V10 SP3 arm64 / 通用 Linux x64，Skia 渲染 + X11 后端） | 与 WinUI 3 同用 C#/.NET，可共享核心库与单元测试；不依赖麒麟缺失的 WebKitGTK 4.1 |
| D-15 | 核心逻辑共享 | 共享 .NET 类库 TinyPost.Core（net8.0，Models/Abstractions/Services/Storage/Http/ImportExport/Utilities） | 变量渲染、JSONPath、Cookie、导入导出、便携备份、SQLite 访问与 HTTP 传输契约单一实现，双端进程内引用，保证三平台行为等价（TP-BR-03） |
| D-16 | 表现层共享 | TinyPost.App.Shared（net8.0，MVVM）双端共用；平台壳只负责窗口/文件对话框/主题/剪贴板 | 页面交互、确认规则、快捷键与文案双端一致；平台差异收敛在壳层（UI-R8 平台隔离） |
| D-17 | SQLite 绑定 | Microsoft.Data.Sqlite（SQLitePCLRaw bundle 含 win-x64 / linux-arm64 / linux-x64 资产） | TP-BR-03 解除原生依赖禁令后可用原生绑定；直读 v0.2.0 SQLite 5 表 schema 与便携备份 JSON，旧库无需迁移 |
| D-18 | HTTP 传输 | TinyPost.Core.Http：HttpClient/SocketsHttpHandler，手动重定向链（≤10 跳）、总 deadline 超时、insecure 开关、客户端证书、按 requestId 取消 | 绕开 CORS；传输语义与 v0.2.0 主进程实现等价；集中实现便于三平台一致与单测 |
| D-19 | 打包与发布 | Windows：`dotnet publish -r win-x64 --self-contained` 非打包目录/压缩包；Linux：自包含发布 + `.deb` / `tar.gz` | 三平台自包含运行时不依赖目标机预装 .NET；Linux 不选 AppImage 以避开 FUSE 依赖（待复核默认值，见 AA 附录） |
| D-20 | 前端接口形态 | 无 Electron IPC；双端只经 TinyPost.Core 公开 C# 服务接口（`I*Service`）+ DTO 访问数据与 HTTP | 单机进程内调用；UI 不直接读写 SQLite/发 HTTP/复制核心逻辑（UI-R3）；D3 契约见 `{stack.api_spec}` |
| D-21 | 三平台与原生依赖 | Windows x64 + 银河麒麟桌面 V10 SP3 arm64 + 通用 Linux x64；允许平台原生依赖，须三平台均可运行（TP-BR-03 2026-12-19 调整） | 三平台功能与行为等价；解除 Electron/sql.js 时代的 WASM/纯 JS 限制 |

## 沿用的业务语义决策（v0.2.0 基线）

| # | 决策点 | 选择 | 理由 |
|---|--------|------|------|
| D-05 | 数据归属 | 全部本机 SQLite，零遥测零云同步 | 产品定义：内网/信创可用，敏感 token/cookie 不出本机 |
| D-08 | 变量与提取 | `{{var}}` 模板渲染 + JSONPath 提取写回环境 | 用最小机制覆盖「登录拿 token → 后续请求带 token」的链路需求 |
| D-09 | Cookie 隔离 | Cookie 罐挂在环境上而非全局 | 不同环境（dev/prod、不同账号）会话互不污染 |
| D-10 | 集合运行语义 | 按可视顺序串行执行，请求项可拖拽排序、可标记不参与运行；任一步非 2xx 或二进制响应即中止 | 把「登录链」表达为数据（顺序+参与运行开关），可离线回放；失败即止避免用脏状态续链 |
| D-11 | 响应二进制 | 识别二进制响应体，走「另存为」落盘而非文本渲染 | 下载文件场景（内网附件）不损坏数据 |
| D-12 | 视觉语言 | 「墨水与纸」令牌系统：暖纸底+邮局松绿身份色、圆角 6/10/14 刻度、弃用全大写标签、机器数据（URL/方法/耗时）一律 mono+tabular-nums、方法色借用状态语义色（GET=绿/POST=蓝/PUT=琥珀/PATCH=紫/DELETE=红）、全局焦点可见、系统减少动画时禁用过渡动效；双端以 XAML/Styles 资源复刻 | 离线-first 禁止 webfont，字体纪律在系统栈内解决；键盘焦点与动效降级是可达性地板 |

## 已取代的 Electron 基线决策（历史参考，2026-12-19 退役）

| # | 决策点 | 选择 | 理由 | 取代者 |
|---|--------|------|------|--------|
| D-01 | 桌面框架 | Electron 32（弃 Tauri 2） | 麒麟桌面 V10 SP3 无 WebKitGTK 4.1，Tauri 不可用；Electron 自带 Chromium 保证双平台一致 | D-13 / D-14 |
| D-02 | SQLite 绑定 | sql.js（WASM） | 无原生模块 → x86 CI 可直接打 arm64 包；换取的写入性能对单机调试工具可接受 | D-17（原生依赖已解禁） |
| D-03 | 打包链 | Vite 5 + `@rollup/wasm-node` override | 麒麟 glibc 2.31 可本机 `npm run dev`，不依赖 Rollup 原生二进制 | D-19 |
| D-04 | HTTP 发起点 | 主进程 Node http/https（非渲染进程 fetch） | 绕开 CORS；可控超时/重定向/自签证书/insecure 开关；可挂客户端证书 | D-18 |
| D-06 | 进程通信 | contextBridge 暴露白名单 IPC，通道按 `http:` `db:` `dialog:` 前缀分组 | 最小暴露面；语义分组便于审计与设计映射 | D-20（改为 Core 公开 C# 服务接口） |
| D-07 | 麒麟启动 | 启动器默认 `--no-sandbox` + Wayland hint；AppImage 外用 pack-deb.sh 打 .deb | 绕开跨架构 fpm 与麒麟沙箱限制 | D-14 / D-19 |
