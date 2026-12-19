# 01 — 契约设计规约（D3 `{stack.api_spec}`）

> 📎 全文级参考示例声明（参考实现）：本文中的项目路径、文件名与标识符仅为参考示例，执行以项目实际为准。

## 1. 目的与接口形态

本产品为单机桌面工具，**没有后端服务、没有 HTTP REST 接口面**。应用自身接口面是 **共享 .NET 核心库 `TinyPost.Core` 的公开 C# API**，由 WinUI 3 与 Avalonia 两个客户端进程内引用。

D3 契约文档必须把该接口面写到「AI 可直接编码、无需读全局架构」的粒度：

- 形态：`namespace` + 服务接口（`I*Service`）+ 方法签名（含异步与 `CancellationToken`）+ DTO/record + 枚举 + 错误模型 + 事务/并发语义
- 禁止：把契约写成 HTTP 路径/JSON 包络（`POST /xxx`、`Result<T>` 包络）；那属于 Web 后端栈，不适用于本栈
- 持久化兼容：SQLite 5 表 schema、JSON 列结构与便携备份格式必须与 v0.2.0 Electron 版兼容（见 §4）

## 2. 文档章节模板（适配引擎 D3 模板）

| 章节 | 必填内容 |
|------|---------|
| 1 模块设计概述 | 业务背景（三要素）、边界（做什么/不做什么）、设计决策表、领域对象总览（角色标注）、上下文映射（Core ↔ 双端 UI ↔ 外部目标系统） |
| 2 跨聚合根设计 | 聚合根关系图、跨聚合根不变量（沿用基线 INV-01~05）、跨聚合根编排（单请求发送、集合运行） |
| 3 应用/基础设施层设计 | 3.1 接口规范（命名空间、异步约定、错误模型、取消语义、用户类型标注与单用户豁免）；3.2 依赖与约束（Core 不得引用 UI；双端只经 Core 访问数据与 HTTP）；3.3 权限模型（单机单用户：无角色矩阵，统一标注「单用户全功能，无权限分层」）；3.4 公共规范（枚举引用清单、错误码表、配置项 AppSettings 默认值、默认数据路径） |
| 4 领域对象与数据模型 | 每个聚合根/实体的表结构（SQLite 兼容）、字段与 JSON 列结构、不变量、状态模型（无持久状态机则明示）；子流程 I/O 契约（请求执行、集合运行、导入导出、备份恢复） |
| 5 接口清单（按服务分组） | 每个服务接口逐方法：C# 签名、入参/返回 DTO、行为规则、校验规则、错误码、取消/并发语义、事务边界 |
| 6 变更摘要 | 与基线（v0.2.0 IPC 契约）的对应关系、差异、被取代的接口 |

## 3. 必填契约面（对齐 v0.2.0 全功能，不得遗漏）

D3 必须覆盖以下操作（基线 27 个 IPC 通道 + 渲染层纯函数逻辑），并给出每个操作的 C# 服务方法：

| 域 | 必含操作 |
|----|---------|
| HTTP 传输 | 发送（超时/重定向链/Set-Cookie 事件/insecure/客户端证书/二进制响应识别）、取消（按 requestId/会话）；请求渲染/准备（方法、URL、Query、Headers、体 raw/form-data/urlencoded、Auth Bearer/Basic/API Key） |
| 环境与执行上下文 | 默认环境确保、列表、新增/编辑、激活切换（全局唯一）、删除（至少保留一个环境守卫）、变量读取、TLS 配置、Cookie 罐读写（按环境隔离）、变量渲染 `{{var}}`、提取规则（JSONPath）写回 |
| 集合管理 | 集合增删改名；请求项列表、保存/更新、改名、删除、拖拽排序（`sort_order` 原子重排、连续无重复） |
| 集合运行 | 按 `sort_order` 串行执行参与运行（`meta.runEnabled`）的请求项；任一步非 2xx 或二进制响应即止且不提取；每步提取回写环境供后续使用；中止保留已完成步与已回写变量 |
| 历史记录 | 发送/运行每步完成自动快照（不可变，仅插入）；按时间倒序列表（近 50 条）；清空 |
| 应用设置 | 读取/保存（timeoutMs 默认 60000、insecure 默认 false、followRedirects 默认 true） |
| 导入导出 | Postman Collection v2.1 解析导入、cURL 命令解析、集合/环境导出文本、便携备份单文件导出与恢复（覆盖前确认由 UI 执行） |
| 纯函数工具 | 变量渲染、JSONPath 提取、Cookie 解析/匹配/更新、Content-Type 判定与格式化（JSON/XML/文本/二进制）、curl 解析、Postman 导入解析、multipart 构造、urlencoded 构造、requestMeta 解析、requestOrder 重排、textSearch 过滤 |

## 4. 数据兼容强制项

- **SQLite 文件与默认路径**：文件名 `tinypost.db`；Windows 默认 `%APPDATA%/tinypost/tinypost.db`，Linux 默认 `~/.config/tinypost/tinypost.db`（遵循 `XDG_CONFIG_HOME`）；新客户端必须能直接打开旧 Electron 库。
- **5 张表**（列名/类型/默认值以仓内 `src/main/db.ts` 为准，D3 需逐列列出并与之一致）：
  - `request_history`：id, method, url, request_headers, request_body, status, response_headers, response_body, duration_ms, created_at, auth, query, meta
  - `environments`：id, name (UNIQUE), variables, is_active, created_at, tls, cookies
  - `collections`：id, name, created_at
  - `saved_requests`：id, collection_id, name, method, url, headers, body, auth, query, created_at, meta, sort_order
  - `settings`：key (PK), value
- **JSON 列格式**：camelCase，与 `src/shared/types.ts` 一致（`headers:[{key,value,enabled}]`、`auth:{type,...}`、`query:[...]`、`meta:{runEnabled,extractors,formFields,urlencodedFields,bodyMode}`、`variables:[{key,value}]`、`tls:{certPath,keyPath,caPath}`、`cookies:{enabled,items:[...]}`）；序列化省略值为 null 的可选字段，解析时缺省值与原实现一致。
- **便携备份**：`PORTABLE_VERSION = 1`；`kind` 枚举 `tinypost.collection` / `tinypost.environment` / `tinypost.backup`；结构与校验规则以 `src/shared/portable.ts` 为准；恢复覆盖式写库并保留兼容。
- **写操作事务**：环境激活互斥、集合删除级联、排序重排、备份恢复、环境增改等均为事务，失败回滚。

## 5. 错误模型与命名约定

- 错误码：`TP_<AREA>_<CODE>`（如 `TP_HTTP_TIMEOUT`、`TP_DB_CASCADE`），逐条列出用户可读中文 message；用户可见文案说清原因与出路，不暴露堆栈。
- 异常策略：服务接口以 `TinyPostException`（含 `Code`、`Message`）或契约声明的具体异常类型表达业务错误；取消抛 `OperationCanceledException`；对话框取消不是错误。
- 命名空间：`TinyPost.Core.Models` / `TinyPost.Core.Abstractions` / `TinyPost.Core.Services` / `TinyPost.Core.Http` / `TinyPost.Core.Storage` / `TinyPost.Core.ImportExport` / `TinyPost.Core.Utilities`（可在 D3 中细化，但需保持分层清晰）。

## 6. D3 机械自检表（M1~M5 适配）

| # | 自检项 | 通过标准 |
|---|--------|---------|
| M1 | 每张表/每个字段都有中文注释与类型 | 无空缺 |
| M2 | 每个接口方法有入参、返回、错误码、事务/取消语义 | 无空缺 |
| M3 | 枚举均引用枚举池（不内联重定义） | 引用清单完整 |
| M4 | D4 PageSpec 的每个 Action 都能映射到至少一个 Core 服务方法 | 双向可追溯 |
| M5 | 数据兼容项（5 表、JSON 列、便携备份、默认路径）逐项写明 | 与 `src/main/db.ts`、`src/shared/portable.ts` 一致 |

## 7. 变更摘要（第 6 章）要求

写明与 v0.2.0 Electron IPC 契约（`api-tinypost.md`）的映射与差异：原 27 通道 → 新服务接口；被取代/移除的 IPC 形态；新增的核心能力（例如共享 Core 的服务化）与兼容保证。
