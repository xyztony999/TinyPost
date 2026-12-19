# TinyPost.Core 代码生成任务追踪

> 输入：`profiles/tinypost/workspace/02-detailed/api/tinypost-client-api.md` v1.0（D3）、`prd/` D2、`01-solution/common-spec/04-business-enum.md`；行为 oracle：`src/shared/*.ts`、`src/renderer/src/lib/*.ts`、`src/main/db.ts`、`src/main/http.ts`。

| 任务 | 状态 | 产物 / 说明 |
|------|------|-------------|
| B01 契约与 oracle 分析 | 完成 | 服务 8 组 + 纯函数工具 17 组 + DTO/枚举/错误码映射；行为 oracle 逐文件核对 |
| B02 工程骨架 | 完成 | `TinyPost.Core.sln`、`src/TinyPost.Core/TinyPost.Core.csproj`（net8.0 + Microsoft.Data.Sqlite）、`tests/TinyPost.Core.Tests`（xUnit） |
| B03 数据层与兼容 | 完成 | `Storage/Database.cs`：5 表 DDL + `ensureColumn` 等价迁移 + `sort_order` 回填；`AppPaths` 默认路径；JSON 列 camelCase |
| B04 纯逻辑移植 | 完成 | `Utilities/`：VariableRenderer/VariablesCodec、JsonPathEvaluator、CookieJarCodec、ContentTypeHelper、ResponseBodyFormatter、XmlFormatter、TextSearch、ByteSizeFormatter、CurlParser/CurlBuilder、PostmanParser、MultipartBuilder、UrlEncodedBuilder、RequestMetaCodec、RequestOrder、QueryBuilder、AuthApplier |
| B05 HTTP 传输 | 完成 | `Http/HttpService.cs`：总 deadline、手动重定向链（最多 10 跳）、insecure、客户端证书/CA、按 requestId 取消、Set-Cookie 事件、二进制缓存与另存 |
| B06 服务契约实现 | 完成 | `Services/`：Environment/Collection/CollectionRun/RequestExecution/History/Settings/ImportExport；事务与不变量 INV-01~07 |
| B07 门禁与合规 | 完成 | 构建+测试门禁全绿（xUnit 111 用例）；backend-rules CRITICAL 自检通过；INDEX.md backend 置 complete |
