# TinyPost 客户端领域模型（D2-2 领域建模）

| 属性 | 值 |
|------|-----|
| 版本 | v1.0 |
| 状态 | 稳定 |
| 最后更新 | 2026-12-19 |
| 输入 | [prd-tinypost-client.md](prd-tinypost-client.md) v1.0 |
| 覆盖模块 | tinypost-client |

## Step 0：PRD 范围判定

PRD 标注模块 `tinypost-client`（单机工具全产品）→ **范围明确**。按 d2 分册流程，范围明确时可跳过 Step 1~3 战略划分、直接进入战术设计；本产品为单机单用户工具，仍按产品形态给出战略设计等价映射（单业务上下文、AA 四层映射、外部系统通过防腐层对接），不强行拆分微上下文。

## 本域信息

| 项目 | 内容 |
|------|------|
| 本域名称 | tinypost-client（本地 API 调试域） |
| 领域分层 | 单一业务上下文（支撑域）；核心业务域两项能力（请求构建与发送、集合运行）以子流程建模、不持久化；基础数据域（应用设置）为全局单例实体；平台支撑域为纯技术设施、不入领域模型 |
| 聚合根 | 集合 Collection、环境 Environment、历史条目 HistoryEntry |

## 战略设计（等价映射）

### 业务域判定（B1-B4 等价说明）

| 候选概念 | B1 术语 | B2 流程 | B3 规则 | B4 引用 | 结论 |
|---------|---------|---------|---------|---------|------|
| 本地 API 调试（请求/集合/环境/历史） | 全产品统一术语（请求、集合、请求项、环境、执行上下文、变量、历史、提取规则、Cookie 罐、集合运行、便携备份、请求元数据） | 构建请求→渲染→发送→检视→沉淀资产的同一主链 | TP-BR-04~10 同一套规则 | 全部功能域引用同一模型 | 归入单一业务上下文 |
| 导入导出（Postman/cURL/便携备份） | 外部格式术语不属于领域语言 | 无独立业务流程，仅解析/序列化为请求定义/环境 | 映射规则由本域定义 | 被集合/环境/导入导出引用 | 不单独建域，作为本域 ACL 输入输出（过程数据） |
| 目标 HTTP 系统 | 外部协议术语 | 无 | 无 | 仅作为 HTTP 传输终点 | 外部系统，经防腐层（ACL）单向出站，不建引用模型 |

### 业务域清单

| 上下文 | 领域分层 | 聚合根 | 核心职责 | 关联上下文 |
|--------|---------|--------|---------|-----------|
| 本地 API 调试域 | 支撑域 | 集合 Collection、环境 Environment、历史条目 HistoryEntry | 本地离线 API 请求构建与单次执行、集合链路回放、调试资产（集合/环境/历史）维护、导入导出与便携备份恢复 | 无 |

### 领域分层与 AA 应用域映射

| AA 应用域（功能模块） | 领域建模处理 |
|----------------------|-------------|
| 核心业务域：请求构建与发送（C-01）、集合运行（C-02） | 运行态主链，无持久化聚合根；以子流程 `RequestExecution`、`CollectionRun` 建模（I/O 契约见下） |
| 支撑业务域：集合管理（S-01）、环境与执行上下文（S-02）、历史记录（S-04） | 承载 3 个聚合根与域内实体/值对象（Collection、Environment、HistoryEntry） |
| 支撑业务域：导入导出（S-05） | 外部格式解析/序列化（过程数据 P5），落库经集合/环境聚合；便携备份/恢复经数据库与聚合服务编排 |
| 基础数据域：应用设置（D-01） | 域内对象 AppSettings（实体，全局单例、独立持久化、不隶属聚合的边界情形） |
| 平台支撑域：P-01~P-06（存储/HTTP/对话框/应用外壳/共享核心库/共享表现层） | 纯技术设施，非领域模型对象；为聚合与子流程提供持久化、传输与表现载体 |

### 业务域关系映射

| 关系 | 说明 | 集成模式 |
|------|------|---------|
| 域内子流程 ↔ 聚合 | RequestExecution / CollectionRun 读取集合请求项与环境上下文，输出历史条目、环境变量、Cookie 罐 | 进程内共享内核（TinyPost.Core 服务接口），无消息中间件 |
| 本域 ↔ 外部目标 HTTP 系统 | 单向出站请求/响应载荷为过程数据（P4），外部协议模型不进入领域模型 | 防腐层（ACL：TinyPost.Core.Http 传输引擎） |
| 本域 ↔ 外部格式（Postman/cURL/便携 JSON/SQLite 备份） | 入站解析翻译为请求定义/环境，出站反向序列化；格式不进入持久化模型 | 防腐层（ACL：TinyPost.Core.ImportExport） |
| 本域 ↔ 系统文件对话框 | Core 只接受路径或流，平台对话框结果（P6）不进入领域模型 | 端口/适配器（双端壳实现注入） |

## 聚合根识别（A1-A4 测试）

| 候选 | A1 一致性边界 | A2 全局引用 | A3 生命周期入口 | A4 规则驱动 | 结论 |
|------|--------------|------------|----------------|------------|------|
| 集合 Collection | ✅ 请求项归属与排序整体一致（删除级联、重排原子） | ✅ 集合运行/导入/导出以集合 id 引用 | ✅ 请求项经集合创建/保存/复制 | ✅ 顺序驱动链路执行 | 聚合根（4/4） |
| 环境 Environment | ✅ 变量/TLS/Cookie 罐随环境整体切换 | ✅ 请求执行/提取回写以环境 id 引用 | ✅ 变量、Cookie、TLS 经环境写入 | ✅ 激活互斥规则（TP-BR-04） | 聚合根（4/4） |
| 历史条目 HistoryEntry | ✅ 快照不可变（仅插入） | ⚠️ 仅回填只读引用 | ✅ 仅由收到 HTTP 响应的发送完成事件创建 | ❌ 无后续状态变化 | 聚合根（2/4，A1 通过 → 聚合根） |
| 请求项 SavedRequest | ❌ 独立改动不破坏集合外一致性（但归属集合） | ✅ 集合运行以 id 读取 | ❌ 经集合入口创建/保存 | ❌ | **域内实体**（G1 分区实体：状态由集合聚合托管） |
| Cookie 罐 CookieJar | ✅（环境内条目集合整体保存） | ✅ 环境读写/导出 | ⚠️ 响应事件写入、环境编辑器编辑 | ❌ | **域内实体**（1:1 归属 Environment，条目级增删） |
| 应用设置 AppSettings | ❌ | ❌ | — | ❌ | 域内对象（实体；全局单例、独立持久化，五类体系边界情形，不建聚合） |

## 领域对象清单（业务域内）

| 对象名 | 分类 | 所属域 | 与上级关系 | 核心业务字段 | 关键枚举字段 | 备注 |
|--------|------|--------|-----------|------------|------------|------|
| Collection 集合 | 聚合根 | 本地 API 调试域 | — | id, name, created_at | — | collections 表 |
| SavedRequest 请求项 | 域内对象（实体） | 本地 API 调试域 | 隶属 Collection 集合（N:1，删除级联） | id, collection_id, name, method, url, headers, body, auth, query, meta, sort_order, created_at | HttpMethod、AuthType、BodyMode、RunEnabledFlag（meta.runEnabled） | saved_requests 表；G1 分区实体；请求定义持久化归档 |
| AuthConfig 认证配置 | 值对象 | 本地 API 调试域 | 嵌入 SavedRequest 请求项 / HistoryEntry 历史条目 | type, bearerToken?, basicUsername?, basicPassword?, apiKeyKey?, apiKeyValue? | AuthType | 不可变，整体替换；凭据不写日志（TP-BR-02） |
| HeaderItem / QueryItem / FormField / UrlEncodedField 请求要素 | 值对象 | 本地 API 调试域 | 嵌入 SavedRequest 请求项 / HistoryEntry 历史条目 | key, value, enabled?；FormField 另含 type, fileName?, contentType? | FormFieldType | headers/query 存 JSON 列；formFields/urlencodedFields 存 meta |
| ExtractRule 提取规则 | 值对象 | 本地 API 调试域 | 嵌入 SavedRequest 请求项（meta.extractors） | path, variable, enabled? | — | 集合运行/提取回写输入 |
| Environment 环境 | 聚合根 | 本地 API 调试域 | — | id, name（UNIQUE）, variables, tls, cookies, is_active, created_at | EnvironmentStatus（is_active 派生） | environments 表；全局唯一激活（TP-BR-04） |
| VariableItem 变量 | 值对象 | 本地 API 调试域 | 嵌入 Environment 环境（variables 列，1:N） | key, value | — | 值相等即等价；`{{key}}` 渲染取值来源 |
| CookieJar Cookie罐 | 域内对象（实体） | 本地 API 调试域 | 隶属 Environment 环境（1:1，cookies 列） | enabled, items: StoredCookie[] | — | 环境内会话载体；按环境隔离（TP-BR-05） |
| StoredCookie Cookie条目 | 值对象 | 本地 API 调试域 | 嵌入 CookieJar Cookie罐（items[]） | name, value, domain, path, expires(ms\|null), secure, hostOnly | — | 按 name+hostOnly/domain/path 身份覆盖；过期清理 |
| TlsConfig TLS 配置 | 值对象 | 本地 API 调试域 | 嵌入 Environment 环境（tls 列，1:1） | certPath, keyPath, caPath | — | 整体替换；口令仅会话内存不落库 |
| HistoryEntry 历史条目 | 聚合根 | 本地 API 调试域 | — | id, method, url, request_headers, request_body, auth, query, meta, status, response_headers, response_body, duration_ms, created_at | HistoryStatus（status 派生） | request_history 表；不可变，仅插入；收到 HTTP 响应时创建 |
| AppSettings 应用设置 | 域内对象（实体，全局单例） | 本地 API 调试域 | 独立（全局单例、独立持久化；无宿主聚合） | timeoutMs, insecure, followRedirects | — | settings 表（KV）；默认 60000 / false / true |

存储映射（无前缀）；Collection 集合→collections；Environment 环境→environments；HistoryEntry 历史条目→request_history；SavedRequest 请求项→saved_requests；AppSettings 应用设置→settings

> 说明：`TlsRequestConfig`（certPath/keyPath/caPath/passphrase）为请求执行载荷级的 TLS 覆盖字段，属过程数据 P4，不作为持久化领域对象。
> 说明：知识库 `knowledge/business-concepts/index.md`「领域对象清单」与本表保持同步（含本次补充的 StoredCookie Cookie条目、AppSettings 应用设置、AuthConfig 认证配置、TlsConfig TLS 配置、RequestExecution 请求执行术语）。

## 子流程 I/O 契约

| 子流程 | 触发条件 | 输入（来源） | 输出（去向） | 输出写入哪个对象 |
|--------|---------|------------------|------------------|---------------|
| 集合运行 CollectionRun | 用户对某集合点击运行（存在激活环境与参与运行请求项） | Collection（按 `sort_order` 排序的 SavedRequest 清单及 `meta.runEnabled`/`meta.extractors`）、Environment（variables / CookieJar / TlsConfig + 会话口令）、AppSettings（timeoutMs / insecure / followRedirects） | 每步执行结果与 RunReport（UI 呈现，不持久化）、每步历史快照、提取命中值、Set-Cookie 合并结果 | HistoryEntry（每步新建）、Environment.variables（提取回写）、Environment.cookies（Set-Cookie 合并） |
| 请求执行 RequestExecution | 用户点击发送，或集合运行某一步触发 | 请求定义要素（编辑器态请求或 SavedRequest 的 method/url/headers/body/auth/meta）、Environment（激活环境 variables / CookieJar / TlsConfig + 会话口令）、AppSettings 执行选项、requestId / 取消信号 | HttpResponsePayload（UI 展示与落盘）、历史快照（收到响应时）、Set-Cookie 合并结果、2xx 非二进制时提取命中值 | HistoryEntry（新建）、Environment.cookies（Set-Cookie 合并）、Environment.variables（提取回写；手动提取由用户显式触发） |

> **偏差声明（沿用基线）**：两个子流程均为跨聚合编排（输入来自多个聚合或未保存的临时请求），无单一父聚合根；RequestExecution 的输出之一是新建 HistoryEntry 聚合根——工具型应用编排无持久化宿主。两子流程均不持久化过程数据（运行进度/逐步结果面板为 UI 态 P3），内部逻辑由 `TinyPost.Core` 服务承载（D3 契约）。

## 关联领域对象（只列边界说明，不展开内部模型）

| 关联领域对象 | 所属业务域 | 当前域关联字段 | 需获取的信息 | 触发关系 | 映射模式 |
|------------|-------------|-------------|----------|---------|---------|
| （无） | — | — | — | — | — |

> 说明：TinyPost 为单机工具，单一业务上下文，无跨业务域聚合引用。外部目标系统仅为 HTTP 传输终点（载荷归过程数据 P4），外部工具格式（Postman/cURL/便携 JSON）仅为导入导出载荷（P5），均经防腐层处理，不建关联领域对象。

## 过程数据分类表

| 数据项 | 类别 | 处理方式 |
|--------|------|---------|
| 历史列表 limit（默认 50）/ 侧栏搜索关键字 / 响应搜索关键字 | P1 查询条件 | 不持久化 |
| 响应格式化视图（JSON/XML 缩进/文本）、提取结果提示、环境状态徽标（EnvironmentStatus 派生）、运行摘要文案 | P2 展示数据 | 派生值，随响应/运行缓存于内存 |
| 运行进度/逐步结果面板、编辑器未保存态、对话框开关与当前选中 Tab、拖拽临时顺序 | P3 UI 交互状态 | 运行/窗口结束即弃 |
| HttpRequestPayload / HttpResponsePayload、RedirectHop、SetCookieEvent、TlsRequestConfig（请求级 TLS 覆盖） | P4 请求/响应结构 | 传输载体；快照落历史时序列化（二进制体以占位文本） |
| cURL / Postman Collection v2.1 / Postman Environment / 便携集合 / 便携环境 / 便携备份 解析与序列化中间结构（PortableDocument） | P5 集成载荷 | 解析后即转请求定义/环境/设置；不落库为独立对象 |
| 系统文件对话框选择结果（路径/取消）、系统主题（跟随系统） | P6 平台托管 | 由平台外壳提供，不落库 |
| 响应二进制缓冲（requestId→bytes）、multipart 构造体与 boundary、客户端证书口令内存映射 | P7 计算中间值 | 仅供当次另存/发送使用，不落库（口令仅内存） |

## 跨业务域集成

- **单一业务上下文**：无跨业务域集成、无 MQ / 领域事件；跨聚合一致性由串行 UI 操作 + 事务化 SQL 保证（集合级联删除、环境激活互斥、排序重排、备份恢复）。
- **对外集成边界**：
  - 与外部目标系统：ACL（`TinyPost.Core.Http` 传输引擎），单向出站；
  - 与外部工具格式：ACL（`TinyPost.Core.ImportExport` 解析/序列化器），入站翻译/出站还原；
  - 与平台能力：端口/适配器（双端壳实现文件对话框等接口并注入）。
- **引擎契约**：本域实现文本（变量渲染/JSONPath/Cookie/curl/Postman/便携备份/集合运行）由共享核心库 `TinyPost.Core` 单一实现，双端进程内引用（D3 契约细化）。

## 领域视图同步

本文件写入后按 d2 分册要求运行 `node {engine.cli} doccenter --root <项目根>` 再生成 `profiles/tinypost/doc-center.json`（domain-model.md 为 doccenter 富态领域视图数据源；如命令 WARN 跳过，记录即可）。

## 更新记录

| 版本 | 日期 | 更新说明 |
|------|------|---------|
| v1.0 | 2026-12-19 | 初始生成（模块 tinypost-client）：单一业务上下文 + 3 聚合根（Collection/Environment/HistoryEntry）+ 2 子流程（CollectionRun/RequestExecution）+ 域内实体/值对象清单（补充 StoredCookie Cookie条目）；战略设计等价映射与跨域集成说明；对象清单同步回写 knowledge/business-concepts |
