# 核心服务池

> 跨模块可复用的共享核心库（TinyPost.Core）能力域清单。v0.2.0 Electron IPC 通道（`http:` / `db:` / `dialog:`）随基线退役，仅作行为对照（见 `02-detailed/api/api-tinypost.md`）；tinypost-client 的精确契约（服务接口 / 方法签名 / DTO / 错误码）由 D3 按 `{stack.api_spec}` 定稿。

## 核心服务域（TinyPost.Core，D3 契约落位）

| 域 | 语义 | 消费模块 |
|----|------|---------|
| HTTP 传输 | 发送（超时/重定向链/Set-Cookie 事件/insecure/客户端证书/二进制响应识别）、按 requestId 取消、请求渲染与准备（方法/URL/Query/Headers/Body raw·form-data·urlencoded/Auth） | 请求构建与发送、集合运行 |
| 环境与执行上下文 | 默认环境确保、列表、新增/编辑、激活切换（全局唯一）、删除（至少保留一个环境守卫）、变量读取、TLS 配置、Cookie 罐读写（按环境隔离）、`{{var}}` 渲染、提取规则（JSONPath）写回 | 环境与执行上下文、请求构建与发送、集合运行 |
| 集合管理 | 集合增删改名；请求项列表、保存/更新、改名、删除、拖拽排序（`sort_order` 原子重排、连续无重复） | 集合管理、集合运行、导入导出 |
| 集合运行 | 按 `sort_order` 串行执行参与运行（`meta.runEnabled`）的请求项；任一步非 2xx/二进制即止且不提取；每步提取回写环境；中止保留已完成步与已回写变量 | 集合运行 |
| 历史记录 | 发送/运行每步完成自动快照（不可变，仅插入）；时间倒序列表（近 50 条）；清空 | 历史记录 |
| 应用设置 | 读取/保存（timeoutMs 默认 60000、insecure 默认 false、followRedirects 默认 true） | 应用设置、请求构建与发送 |
| 导入导出 | Postman Collection v2.1 解析导入、cURL 命令解析、集合/环境导出文本、便携备份单文件导出与恢复（覆盖前确认由 UI 执行） | 导入导出 |
| 纯函数工具 | 变量渲染、JSONPath、Cookie 解析/匹配/更新、Content-Type 判定与格式化、curl 解析、Postman 导入解析、multipart/urlencoded 构造、requestMeta 解析、requestOrder 重排、textSearch 过滤 | 全部业务模块 |

## 平台服务（双端壳实现并注入，不属 Core）

| 能力 | 语义 | 消费模块 |
|------|------|---------|
| 文件对话框（IFileDialogService） | 打开/保存文件：响应另存为、multipart 文件字段选择、导入选择、备份/恢复选择；Core 只接受路径或流 | 请求构建与发送、导入导出 |
| 主题 / 剪贴板 | 明暗主题跟随系统、复制文本 | 全部页面 |
