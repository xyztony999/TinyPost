# 业务概念与模块清单

> 来源：README「MVP 能力」、git 提交历史、src/ 代码结构逆向整理。状态：已确认（与 v0.2.0 代码一致）。
> 注：表中「代码载体」为 v0.2.0 Electron 基线（已退役，只读参考）；tinypost-client 的新实现载体为 `TinyPost.Core`（D3 契约定稿）。

## 业务术语表

| 术语 | 定义 | 代码载体 |
|------|------|---------|
| 请求 | 一次完整的 HTTP 调用定义：方法 + URL + Headers + Body + Auth + Query + TLS/提取规则 | `SavedRequestRow` / `HttpRequestPayload` |
| 集合 | 一组有序请求的容器，用于组织接口（如「登录链路」「用户模块」） | `CollectionRow` |
| 请求项 | 集合内的单个请求及其排序（可拖拽排序、可标记不参与运行） | `SavedRequestRow.sort_order`、meta.runEnabled |
| 环境 | 一套命名变量 + TLS 客户端证书 + Cookie 罐的具名组合（如 dev/prod），同一时刻仅一个激活 | `EnvironmentRow` |
| 执行上下文 | 激活环境在执行时刻提供的变量取值、Cookie 罐与 TLS 证书组合，随激活整体切换 | `EnvironmentRow`（variables/tls/cookies 列） |
| 变量 | `{{key}}` 形式的模板变量，来自激活环境，渲染进 URL/Header/Body | `VariableItem`、lib/vars.ts |
| 历史 | 每次收到 HTTP 响应的请求/响应快照（含失败占位兼容旧库），本地持久化，可回放 | `HistoryRow`、request_history 表 |
| 提取规则 | 从响应中按 JSONPath 抽值写入环境变量的规则（token 提取） | `ExtractRule`、shared/jsonpath.ts |
| Cookie 罐 | 环境内共享的 Set-Cookie 存储，跨请求自动携带，形成会话 | `CookieJar`、shared/cookies.ts |
| 集合运行 | 按集合内顺序依次执行「参与运行」的请求，并把提取结果传给后续请求；任一步非 2xx 或二进制响应即停止推进且不做提取 | lib/collectionRun.ts |
| 请求执行 | 单次请求的渲染、发送、响应检视与后处理（历史留档、Cookie/变量写回）过程 | lib/prepareRequest.ts、main/http.ts |
| 便携备份 | 整库 `.db` 单文件备份/恢复，以及便携 JSON（集合/环境/备份，`PORTABLE_VERSION=1`）导出/导入，便于跨机器迁移与跨端互通 | shared/portable.ts |
| 请求元数据 | 请求的扩展配置（body 模式、表单字段、提取规则、参与运行标记等），JSON 存于 meta 列 | `meta` 列、shared/requestMeta.ts |
| 认证配置 | Bearer / Basic / API Key / 无认证的认证设置（不可变值对象） | `AuthConfig`、lib/auth.ts |
| TLS 配置 | 环境级客户端证书 cert/私钥 key/CA 路径（口令仅会话内存，不落库） | `TlsConfig`、environments.tls |
| 应用设置 | 全局执行选项：请求超时、跳过 TLS 校验（insecure）、跟随重定向；主题跟随系统 | `AppSettings`、settings 表 |

## 领域对象清单（与 02-detailed/prd/domain-model.md 对齐）

| 对象 | 分类 | 说明 |
|------|------|------|
| Collection 集合 | 聚合根 | 请求项有序容器（collections 表）；删除级联请求项 |
| SavedRequest 请求项 | 域内对象（实体） | 持久化请求定义 + collection_id + sort_order + meta（saved_requests 表）；G1 分区实体 |
| AuthConfig 认证配置 | 值对象 | 内嵌请求项/历史；AuthType（none/bearer/basic/apikey） |
| HeaderItem / QueryItem / FormField / UrlEncodedField 请求要素 | 值对象 | 请求头、查询参数、form-data 字段（FormFieldType）、urlencoded 字段 |
| ExtractRule 提取规则 | 值对象 | 嵌入请求项 meta.extractors；JSONPath→变量 |
| Environment 环境 | 聚合根 | variables + tls + cookies + is_active（environments 表）；全局唯一激活 |
| VariableItem 变量 | 值对象 | `{{key}}` 键值对，N:1 环境 |
| CookieJar Cookie罐 | 域内对象（实体） | 1:1 环境；enabled + items[]；按环境隔离 |
| StoredCookie Cookie条目 | 值对象 | Cookie 罐内条目（name/value/domain/path/expires/secure/hostOnly） |
| TlsConfig TLS 配置 | 值对象 | 1:1 环境；certPath/keyPath/caPath |
| HistoryEntry 历史条目 | 聚合根 | 请求/响应完整快照，不可变仅插入（request_history 表） |
| AppSettings 应用设置 | 域内对象（实体，全局单例） | timeoutMs/insecure/followRedirects（settings 表 KV） |
| CollectionRun 集合运行 | 子流程 | 编排集合请求项串行执行，输出回写环境变量/Cookie、历史留档；不持久化 |
| RequestExecution 请求执行 | 子流程 | 单请求渲染/发送/检视/后处理；不持久化 |

## 模块清单（L3 粒度，供 D1 使用）

| 模块 | 需求描述 |
|------|---------|
| 请求构建与发送 | 编辑方法/URL/Headers/Query/Body（raw、form-data、urlencoded）/Auth（Bearer/Basic/API Key），经核心库发出并展示响应（状态/头/体/耗时/重定向链/二进制保存） |
| 历史记录 | 自动保存每次发送的完整快照，按时间倒序浏览、一键回填到编辑器、清空 |
| 集合管理 | 集合的增删改名；集合内请求项的保存、改名、删除、拖拽排序 |
| 集合运行 | 按序执行集合内参与运行的请求（可逐项关闭），任一步失败即中止；用于内网登录链路编排与离线回放 |
| 环境与执行上下文 | 环境的增删改查与激活切换；`{{var}}` 渲染；提取规则把响应值写回环境（token 链）；每环境独立 Cookie 罐，自动收集 Set-Cookie 并在后续请求携带；TLS 客户端证书配置（原「环境与变量」+「会话保持」，2026-11-11 领域重划分合并，S-03 废弃） |
| 导入导出 | Postman Collection v2.1 与 Postman Environment 导入、cURL 导入/复制 cURL、便携集合/环境 JSON 导出导入、便携备份文件（整库 `.db` 备份/恢复） |
| 应用设置 | 超时、跳过 TLS 校验开关、跟随重定向；跟随系统的明暗主题 |

## 用户类型

单一本地用户（API 调试者/内网开发人员），无多角色与权限体系。
