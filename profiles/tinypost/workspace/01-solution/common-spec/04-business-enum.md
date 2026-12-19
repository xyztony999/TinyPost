# 业务枚举池（Enum Pool）

> 业务模块引用/新增枚举统一登记于此，D3 API 设计从本池取用，防重复定义。

| 枚举 | 值 | 定义模块 | 备注 |
|------|-----|---------|------|
| EnvironmentStatus | 未激活 / 激活 | 环境与执行上下文 | 列表徽标展示，is_active 派生 |
| ResponseBodyKind | text / json / xml / html / binary | 请求构建与发送 | 按 Content-Type 推断，binary 走另存为 |
| RunEnabledFlag | 参与 / 不参与 | 集合运行 | 存于请求 meta.runEnabled，运行时过滤；缺省视为参与 |
| HistoryStatus | 成功(2xx/3xx) / 客户端错误(4xx) / 服务端错误(5xx) / 失败(网络异常) | 历史记录 | status 列派生，null=网络失败 |
| BackupAction | backup / restore | 导入导出 | 备份/恢复操作语义标注 |
| ImportFormat | postman-v2.1 / postman-environment / curl / portable | 导入导出 | 导入解析器路由；portable 含集合/环境/备份三种 kind |
| RequestExecutionStatus | pending(待发送) / sending(发送中) / completed(已完成) / failed(失败) / cancelled(已取消) | 请求构建与发送 | 运行态，不持久化；completed=收到 HTTP 响应（任意状态码）；failed/cancelled 不写历史 |
| CollectionRunStatus | pending(待运行) / running(运行中) / completed(已跑完) / stopped(已停止) / cancelled(已取消) | 集合运行 | 运行态，不持久化；stopped=某步失败/非 2xx/二进制/准备错误；中止保留已完成步与已回写变量 |
| RunStepStatus | pending(待执行) / sending(发送中) / succeeded(成功) / stopped(已停止) / failed(失败) / cancelled(已取消) | 集合运行 | 逐步运行态；succeeded=2xx 且非二进制；stopped=非 2xx 或二进制响应；failed=未取得响应 |
