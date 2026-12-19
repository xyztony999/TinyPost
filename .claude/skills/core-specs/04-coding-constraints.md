# 04 — 编码约束

> 📎 全文级参考示例声明（参考实现）：本文中的项目路径、文件名与标识符仅为参考示例，执行以项目实际为准。

## 1. 语言与工程

- `net8.0` / C# 12 / nullable enable / implicit usings enable；文件内 `using` 排序清晰。
- 一个类型一个文件；`record` 用于不可变 DTO（如 `HeaderItem`、`QueryItem`、`AuthConfig`、`RedirectHop`、`HttpResponsePayload`），可变聚合/服务用 `class`。
- 公开 API 提供 XML 文档或清晰中文注释；不写无意义注释。
- 不使用 `dynamic`、`unsafe`、`Thread.Abort`、`.Result`/`.Wait()`。

## 2. 依赖纪律

- 允许依赖：BCL（`System.Net.Http`、`System.Text.Json`、`System.IO`、`System.Security.Cryptography` 等）、`Microsoft.Data.Sqlite`、测试包（xUnit 等）。
- 禁止依赖：任何 UI 框架（WinUI、Avalonia、WPF、WinForms）、Electron 相关、遥测/日志上报 SDK、云服务 SDK。
- 禁止引入不支持 `linux-arm64`/`linux-x64`/`win-x64` 的原生库。

## 3. 安全与红线

- 不实现任何遥测、崩溃上报、云同步、自动更新检查或外发统计；唯一网络请求来自用户显式发起的 HTTP 发送。
- token、密码、Cookie、客户端证书口令不写入日志/错误消息/临时文件；错误消息使用中文可读文案（与旧版一致的语义）。
- TLS insecure 默认 `false`，仅当调用方（UI 用户显式开关）传入 `insecure=true` 时跳过校验。
- 文件读写路径由调用方注入（对话框选择或默认数据路径），不遍历用户目录。

## 4. 行为等价纪律

- 纯函数逻辑逐条对照 `src/shared/*.ts`、`src/renderer/src/lib/*.ts` 与其 vitest 用例移植，不自行改变语义：
  - 变量渲染：`{{var}}` 只替换已定义变量，未定义变量原样保留；作用于 URL/Query/Headers/Body（`src/renderer/src/lib/vars.ts`、`prepareRequest.ts`、`query.ts`、`auth.ts`）
  - JSONPath：`src/shared/jsonpath.ts`
  - Cookie：`src/shared/cookies.ts`（按 URL 匹配、domain/path/过期、按环境隔离）
  - 导入导出：`src/shared/curl.ts`、`src/renderer/src/lib/postmanImport.ts`、`importFile.ts`、`src/shared/portable.ts`
  - 体编码与 Content-Type：`multipart.ts`、`urlencoded.ts`、`contentType.ts`、`xml.ts`
  - 请求元数据与排序：`requestMeta.ts`、`requestOrder.ts`
  - 集合运行语义：`src/renderer/src/lib/collectionRun.ts`（串行、非 2xx/二进制即止、提取写回）
- 涉及日期的行为（`created_at` 默认 `datetime('now','localtime')`）保持本地时间字符串格式 `YYYY-MM-DD HH:MM:SS`。
- ID 生成：沿用以 SQLite 自增主键为主；若有请求 ID（UUID 字符串）按原格式生成。

## 5. 错误处理

- 业务错误统一抛出 `TinyPostException(code, message)`（或 D3 契约定义的类型），`message` 为中文用户可读；内部异常（如 SQLite 错误）包装后保留内层信息供调试但不进入用户文案。
- 校验失败尽早失败（空 URL、空 multipart 字段名、文件不存在、证书不匹配等），错误消息与旧实现语义一致。
- 取消抛 `OperationCanceledException`（或契约定义），UI 侧可区分取消与失败。
