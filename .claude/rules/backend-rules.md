# 共享核心栈 — 后端规则（backend-rules）

> 📎 全文级参考示例声明（参考实现）：本文中的路径/名称仅为示例，执行以项目实际为准。
> **层级**：L2 技术栈 profile 规则，随栈激活挂载生效。Gate 2 等价规则集。

## 🔴 CRITICAL（阻断）

| # | 规则 | 检查方法 |
|---|------|---------|
| CORE-R1 | 构建与测试门禁全绿：`dotnet build dotnet/Core/TinyPost.Core.sln --nologo && dotnet test dotnet/Core/TinyPost.Core.sln --nologo --no-build` 退出码 0，无失败/跳过的关键用例 | 运行命令并记录退出码与测试汇总 |
| CORE-R2 | 数据兼容：SQLite 5 表（request_history / environments / collections / saved_requests / settings）表名与列名、列默认值、JSON 列 camelCase 结构、`tinypost.db` 默认数据路径（Windows `%APPDATA%/tinypost`、Linux `~/.config/tinypost`）与 v0.2.0 兼容；旧库可直接打开 | 对照 `src/main/db.ts`、`src/shared/types.ts` 逐列核对；运行旧 schema 兼容测试 |
| CORE-R3 | 便携备份兼容：`PORTABLE_VERSION=1`、`kind` 三值与字段结构、校验错误消息语义与 `src/shared/portable.ts` 一致；导出→导入往返一致；旧备份可恢复 | 对照源码 + 运行往返/旧备份测试 |
| CORE-R4 | 行为等价：变量渲染、JSONPath、Cookie、curl 解析、Postman 导入、multipart、urlencoded、xml、contentType、requestMeta、requestOrder、collectionRun 语义均有对应 C# 实现与移植自原 vitest 的用例且通过 | 逐项核对 `src/shared/*.test.ts`、`src/renderer/src/lib/*.test.ts` → `tests/TinyPost.Core.Tests` 覆盖映射 |
| CORE-R5 | 红线：无遥测/崩溃上报/云同步/外发统计；不把 token/密码/Cookie/证书口令写入日志或错误文案；`insecure` 默认 `false` | `grep -rniE "telemetry|sentry|analytics|appcenter|update.*check" dotnet/Core/src` 无命中；审查错误消息与日志语句 |
| CORE-R6 | 分层边界：`TinyPost.Core` 不引用任何 UI/平台专用框架（WinUI/Avalonia/WPF/Electron）；只依赖 Microsoft.Data.Sqlite、System.Text.Json 与 BCL | `grep -rnE "WinUI|Avalonia|System\.Windows|Electron" dotnet/Core/src` 无命中；`dotnet list dotnet/Core/src/TinyPost.Core package` 核对 |
| CORE-R7 | 三平台可运行：依赖包支持 `win-x64`、`linux-arm64`、`linux-x64`，无仅 Windows/仅 x64 的原生依赖 | 核对 csproj PackageReference 与 RID 资产；检查 SQLite bundle 是否含三平台 |
| CORE-R8 | HTTP 语义完整：超时总 deadline、重定向链捕获（最多 10 跳与 method 规则）、insecure 开关、客户端证书、按 requestId 取消、Set-Cookie 事件、二进制响应识别与原始字节保留 | 对照 `src/main/http.ts` 与 C# 实现逐项核对；运行传输相关测试（本地回环或 stub handler） |
| CORE-R9 | 写操作事务与不变量：环境激活全局唯一（事务先清后置）、集合删除级联请求项、请求排序 `sort_order` 连续无重复、备份恢复覆盖事务、至少保留一个环境守卫、历史条目不可变（仅插入） | 对照 D3 契约与实现；运行对应存储测试 |
| CORE-R10 | 取消与并发：同 requestId 再次发送取消旧请求；取消抛 `OperationCanceledException`/契约定义；Core 不阻塞在 `.Result`/`.Wait()` | `grep -rnE "\.Result\b|\.Wait\(" dotnet/Core/src` 无命中；审查取消实现 |

## 🟡 WARNING（建议项）

| # | 规则 | 检查方法 |
|---|------|---------|
| CORE-W1 | 测试覆盖：每个移植模块有对应测试类；关键服务（存储/HTTP/导入导出/备份）有正常+异常路径用例 | 统计测试类与用例数并对照映射清单 |
| CORE-W2 | 用户可见错误消息为中文、说清原因与出路，不直接暴露 .NET 堆栈或系统术语（engine-rules ER-04） | 抽查异常消息与 `TinyPostException` 构造处 |
| CORE-W3 | 公开类型/方法有 XML 注释或清晰中文说明；无 TODO/占位实现 | `grep -rnE "TODO|NotImplementedException|throw new NotSupportedException\(\"待" dotnet/Core/src` 无命中 |

## 自检命令（G2 可复现证据）

```bash
dotnet build dotnet/Core/TinyPost.Core.sln --nologo
dotnet test dotnet/Core/TinyPost.Core.sln --nologo --no-build
grep -rniE "telemetry|sentry|analytics|appcenter" dotnet/Core/src || true
grep -rnE "WinUI|Avalonia|System\.Windows|Electron" dotnet/Core/src || true
grep -rnE "\.Result\b|\.Wait\(" dotnet/Core/src || true
```
