# TinyPost 客户端产品需求文档（PRD）— tinypost-client

| 属性 | 值 |
|------|-----|
| 版本 | v1.0 |
| 状态 | 稳定 |
| 最后更新 | 2026-12-19 |
| 覆盖模块 | tinypost-client（Windows WinUI 3 客户端 + Linux Avalonia UI 客户端 + 共享 .NET 核心库） |
| 输入基线 | [D0 澄清报告](../../00-architecture/D0-clarification-tinypost-client.md)、D1 BA/AA/FL v3.0、tinypost v0.2.0 基线 PRD/领域模型、业务规则 `tinypost-business-rules.md` |
| 领域模型 | [domain-model.md](domain-model.md) |
| 枚举池 | `01-solution/common-spec/04-business-enum.md`、`01-solution/common-spec/03-common-enums.md` |

> 范围说明：本 PRD 覆盖模块 `tinypost-client`。业务语义与领域对象沿用 `tinypost` v0.2.0 基线；实现形态按 D0/D1 拆分为双端原生客户端（WinUI 3 / Avalonia UI 11）与共享 .NET 核心库 `TinyPost.Core`；业务规则 TP-BR-01~10 沿用（TP-BR-03 调整为三平台等价并解除原生依赖禁令）。

## 1. 业务目标（G1）

**解决什么问题**

- 内网/信创环境（银河麒麟桌面 V10 SP3 arm64、通用 Linux x64）与 Windows 环境缺少可离线使用、数据不出本机的 API 调试工具：云客户端不可离线使用，浏览器受 CORS 与证书策略限制，登录链路（登录取 token → 后续请求携带）无法整链回放。
- 现有 Electron 单体客户端（v0.2.0）需要替换为双端原生客户端：Windows 使用 WinUI 3、Linux 使用 Avalonia UI，双端共享同一 .NET 核心库与同一套业务语义，在 Windows x64、银河麒麟桌面 V10 SP3 arm64、通用 Linux x64 三平台行为一致。
- 必须保持与 v0.2.0 数据的双向兼容：直读旧 SQLite 库（5 表 schema），便携备份/恢复双端互通且旧版可恢复新备份，用户升级无需重新录入数据。

**为谁**

- 单一用户类型：**API 调试者**（内网/信创环境的开发、联调人员；本地单机、无多角色与权限体系）。

**业务价值**

- 把「构建请求 → 发送 → 检视 → 沉淀可复用资产 → 整链回放」的调试工作流收进本地原生桌面应用；数据全部存本机 SQLite，敏感信息不出本机（TP-BR-01/02）。
- 双端共享 `TinyPost.Core`（变量渲染、JSONPath、Cookie、导入导出、便携备份、SQLite 访问、HTTP 传输契约）与 `TinyPost.App.Shared`（表现层），保证三平台功能与行为等价（TP-BR-03）。
- 全功能对齐 v0.2.0 七大模块，不因客户端重写丢失能力。

## 2. 功能范围（G2）

### 2.1 做什么

| 功能模块 | 功能范围 |
|---------|---------|
| 请求构建与发送（C-01） | 编辑方法/URL/查询参数/请求头/请求体（raw、form-data 含文件、urlencoded）/认证（Bearer/Basic/API Key）/提取规则/参与运行标记；按激活环境渲染 `{{变量}}` 后发送（超时、跟随重定向、跳过证书校验、客户端证书、取消）；响应完整检视（状态/头/体/耗时/大小/重定向链/Set-Cookie 事件/响应搜索/文本格式化/手动提取到变量）；响应体（文本/二进制）另存为；复制 cURL |
| 集合运行（C-02） | 集合内请求项按 `sort_order` 串行执行；`meta.runEnabled` 过滤参与项；提取规则（JSONPath）回写环境变量；逐步结果呈现；任一步非 2xx 或二进制响应即停止推进且不提取；中止保留已完成步骤与已回写变量 |
| 集合管理（S-01） | 集合新建/改名/删除（级联删除请求项）；请求项保存/覆盖保存/另存/改名/复制/删除/加载；拖拽排序持久化；侧栏搜索 |
| 环境与执行上下文（S-02） | 环境新建/编辑/删除（至少保留一个环境守卫、默认环境自动创建）；全局唯一激活切换；`{{key}}` 变量维护与渲染；环境级 TLS 证书路径与会话口令；环境级 Cookie 罐（自动收集 Set-Cookie、按 URL 匹配携带、环境间隔离、可查看编辑） |
| 历史记录（S-04） | 每次收到 HTTP 响应自动留档完整请求/响应快照；时间倒序最近 50 条浏览；一键回填到编辑器（含响应查看）；清空 |
| 导入导出（S-05） | Postman Collection v2.1 导入、Postman Environment 导入；cURL 命令解析导入与复制 cURL；集合/环境便携 JSON 导出与导入（`PORTABLE_VERSION=1`）；整库 `.db` 单文件备份与恢复（覆盖前确认、失败回滚） |
| 应用设置（D-01） | 请求超时（1–300 秒，默认 60 秒）、跳过 TLS 校验开关（默认关闭，开启态常驻可见）、跟随重定向（默认开启）、明暗主题跟随系统 |
| 平台与共享能力（AA 平台支撑域） | 双端客户端（Windows x64 WinUI 3 非打包自包含；Linux Avalonia UI 11 自包含发布 + .deb/tar.gz）；共享核心库 TinyPost.Core；共享表现层 TinyPost.App.Shared；系统文件对话框抽象；数据兼容 v0.2.0 SQLite 5 表 schema 与便携备份格式 |

### 2.2 不做什么

- 不做云同步、团队协作、账号体系、遥测/崩溃上报、在线更新检查、外发统计请求（TP-BR-01）。
- 不做接口自动化测试断言引擎、性能压测、Mock Server。
- 不做 GraphQL/gRPC/WebSocket 调试（第一期仅 REST；方法限 HttpMethod 七值）。
- 不做代理抓包、请求拦截改写。
- 不做多用户、角色与权限体系（单机单用户全功能）。
- 不支持 macOS、Windows arm64、Linux x86/loongarch 等未列入三平台基线的目标；不承诺 v0.2.0 SQLite schema 之外的新表结构（仅允许兼容的增量补列）。
- 不引入 WebView、远程 CDN、远程 webfont、Electron/Chromium 依赖（离线优先与原生双端约束）。
- 不改变 v0.2.0 业务语义、数据格式与便携备份格式；不重命名既有表/列/JSON 字段。

### 2.3 双端客户端与数据兼容要求

- **双端等价**：Windows 客户端（WinUI 3）与 Linux 客户端（Avalonia UI 11）的页面结构、功能点、菜单、确认规则、文案、快捷键、空态/错误态呈现逻辑一致；仅允许控件原生外观、文件对话框 API、窗口装饰与系统字体回退差异（TP-BR-03）。
- **共享核心**：双端只经 `TinyPost.Core` 公开服务接口与 DTO 访问数据与 HTTP；不直接读写 SQLite、不自行发 HTTP、不复制核心业务逻辑。
- **数据直读**：默认数据库文件 `tinypost.db`；Windows `%APPDATA%\tinypost\tinypost.db`，Linux `~/.config/tinypost/tinypost.db`（`XDG_CONFIG_HOME` 优先）。可直接打开 v0.2.0 Electron 库；库已存在时增量补列迁移（等价旧 `ensureColumn`），不破坏既有数据。
- **5 张表兼容**：`request_history`、`environments`、`collections`、`saved_requests`、`settings`；列名、类型、默认值、JSON 列 camelCase 结构与 v0.2.0 一致（详见 D3 契约与 `src/main/db.ts`）。
- **便携备份互通**：`PORTABLE_VERSION = 1`；`kind` 为 `tinypost.collection` / `tinypost.environment` / `tinypost.backup`；双端导出/导入互通，旧 Electron 版可恢复新客户端导出的备份/便携 JSON。
- **发布形态**：Windows x64 非打包自包含目录（压缩包分发）；麒麟 V10 SP3 arm64 / 通用 Linux x64 自包含发布 + `.deb` / `tar.gz`（D1 AA 附录默认值，待复核项见 AA v3.0）。

## 3. 角色定义（G3）

| 角色 | 职责 | 权限 |
|------|------|------|
| API 调试者 | 全部功能的操作者：构建并发送请求、运行集合链路、管理集合/环境/历史、导入导出与备份恢复、调整应用设置 | 全功能（无权限分层，本地单用户） |

**目标平台**：Windows x64（WinUI 3）、银河麒麟桌面 V10 SP3 arm64（Avalonia UI 11）、通用 Linux x64（Avalonia UI 11）。三平台行为等价（TP-BR-03）。

## 4. 领域对象与关系（G4/G5）

### 4.1 领域对象总览

| 对象 | 说明 | 关系 |
|------|------|------|
| 集合 Collection | 请求项的有序容器（collections 表） | 聚合根；1:N 请求项，删除级联 |
| 请求项 SavedRequest | 持久化的请求定义 + 集合归属 + 顺序 `sort_order` + `meta`（bodyMode/formFields/urlencodedFields/extractors/runEnabled）（saved_requests 表） | 域内实体，N:1 集合（G1 分区实体） |
| 请求定义要素（值对象群） | AuthConfig 认证配置；HeaderItem/QueryItem/FormField/UrlEncodedField 请求要素；ExtractRule 提取规则 | 值对象，内嵌于请求项/历史/请求元数据 |
| 环境 Environment | 变量列表 + TLS 配置 + Cookie 罐 + 激活态（environments 表） | 聚合根；全局唯一激活（TP-BR-04） |
| 变量 VariableItem | 键值对（key/value） | 值对象，N:1 环境 |
| Cookie 罐 CookieJar | 环境内 Cookie 条目集合（enabled + items[]） | 域内实体，1:1 环境；StoredCookie 为罐内值对象条目 |
| TLS 配置 TlsConfig | certPath / keyPath / caPath（口令仅会话内存） | 值对象，1:1 环境 |
| 历史条目 HistoryEntry | 一次收到 HTTP 响应的完整快照（含 request meta/auth/query 与 response 状态/头/体），创建后不可变（request_history 表） | 聚合根，独立 |
| 应用设置 AppSettings | timeoutMs / insecure / followRedirects（settings 表 KV） | 域内对象（实体，全局单例，边界情形不建聚合） |
| 集合运行 CollectionRun | 一次链路回放过程 | 子流程，不持久化；编排集合内请求项，输出回写环境 |
| 请求执行 RequestExecution | 一次单请求发送过程 | 子流程，不持久化；创建历史条目、更新环境 Cookie/变量 |

> 详细分类、核心字段、聚合根判定与子流程 I/O 契约见 [domain-model.md](domain-model.md)。

### 4.2 对象关系与业务字段（T1）

**集合 Collection**：`id`（自增主键）、`name`（非空，trim 后唯一性不强制）、`created_at`（默认本地时间 `YYYY-MM-DD HH:MM:SS`）。

**请求项 SavedRequest**：`id`、`collection_id`、`name`、`method`（HttpMethod 七值）、`url`、`headers`（JSON：`[{key,value,enabled}]`）、`body`（raw 文本）、`auth`（JSON AuthConfig）、`query`（JSON：`[{key,value,enabled}]`）、`meta`（JSON RequestMeta：`{bodyMode, formFields, urlencodedFields, extractors, runEnabled}`）、`sort_order`（集合内 0 起连续整数）、`created_at`。

**请求要素（值对象）**：

- `HeaderItem { key, value, enabled? }`（缺省 enabled=true，空 key 忽略）
- `QueryItem { key, value, enabled? }`（缺省 enabled=true）
- `FormField { key, type: FormFieldType(text|file), value, fileName?, contentType?, enabled? }`
- `UrlEncodedField { key, value, enabled? }`
- `AuthConfig { type: AuthType(none|bearer|basic|apikey), bearerToken?, basicUsername?, basicPassword?, apiKeyKey?, apiKeyValue? }`
- `ExtractRule { path, variable, enabled? }`
- `TlsRequestConfig { certPath?, keyPath?, caPath?, passphrase? }`（请求执行载荷级覆盖，P4；用户界面呈现为环境级 TLS 配置）

**环境 Environment**：`id`、`name`（UNIQUE）、`variables`（JSON：`[{key,value}]`）、`is_active`（0/1，派生 EnvironmentStatus）、`created_at`、`tls`（JSON TlsConfig）、`cookies`（JSON CookieJar）。

**变量/ Cookie/ TLS 值对象**：`VariableItem { key, value }`；`StoredCookie { name, value, domain, path, expires(ms|null), secure, hostOnly }`；`CookieJar { enabled, items: StoredCookie[] }`；`TlsConfig { certPath, keyPath, caPath }`。

**历史条目 HistoryEntry**：`id`、`method`、`url`、`request_headers`（JSON）、`request_body`、`auth`（JSON）、`query`（JSON）、`meta`（JSON）、`status`（int 可空）、`response_headers`（JSON）、`response_body`（文本；二进制为占位说明）、`duration_ms`、`created_at`；状态派生 HistoryStatus。

**应用设置 AppSettings**：`timeoutMs`（默认 60000，最小 1000）、`insecure`（默认 false）、`followRedirects`（默认 true）；`settings` 表 KV：`timeoutMs` / `insecure`（"1"/"0"）/ `followRedirects`（"0" 为 false，其余 true）。

### 4.3 被引用关系（T1a）

| 对象 | 被谁引用 | 引用方式 |
|------|---------|---------|
| 请求项 SavedRequest | 集合运行（按 `sort_order` + `meta.runEnabled` 读取）；历史回填/复制/导出 | 以 `id` / `collection_id` 引用；导出序列化为便携 JSON |
| 环境 Environment | 请求执行（变量渲染、Cookie 罐、TLS 证书）；集合运行（每步复用）；导入导出/备份 | 以 `id` 引用；激活环境全局唯一 |
| 历史条目 HistoryEntry | 历史回填（编辑器复现） | 以 `id` 引用（只读） |
| 应用设置 AppSettings | 请求执行、集合运行（timeout/insecure/followRedirects） | 全局单例读取 |
| 集合 Collection | 集合运行、集合/环境导出 | 以 `id` 引用；请求项经集合创建/删除级联 |

### 4.4 枚举引用清单

| 枚举 | 来源池 | 使用位置 |
|------|--------|---------|
| HttpMethod（GET/POST/PUT/PATCH/DELETE/HEAD/OPTIONS） | `03-common-enums.md` | 请求编辑、历史、导入、cURL 解析 |
| AuthType（none/bearer/basic/apikey） | `03-common-enums.md` | 请求编辑、认证应用、导入 |
| BodyMode（raw/form-data/urlencoded） | `03-common-enums.md` | 请求编辑、请求准备、便携导出 |
| FormFieldType（text/file） | `03-common-enums.md` | form-data 字段编辑、发送 |
| EnvironmentStatus（未激活/激活） | `04-business-enum.md` | 环境列表与选择器、§6.3 |
| ResponseBodyKind（text/json/xml/html/binary） | `04-business-enum.md` | 响应检视、另存为 |
| RunEnabledFlag（参与/不参与） | `04-business-enum.md` | 请求项 meta.runEnabled、运行编排 |
| HistoryStatus（成功/客户端错误/服务端错误/失败） | `04-business-enum.md` | 历史列表与派生状态 |
| BackupAction（backup/restore） | `04-business-enum.md` | 整库备份/恢复动作 |
| ImportFormat（postman-v2.1/postman-environment/curl/portable） | `04-business-enum.md` | 导入解析器路由 |
| RequestExecutionStatus（pending/sending/completed/failed/cancelled） | `04-business-enum.md` | 请求执行运行态、§6.1 |
| CollectionRunStatus（pending/running/completed/stopped/cancelled） | `04-business-enum.md` | 集合运行态、§6.2 |
| RunStepStatus（pending/sending/succeeded/stopped/failed/cancelled） | `04-business-enum.md` | 集合运行逐步状态、§6.2 |

## 5. 功能需求（按功能域）

> 以下每个功能点按「输入 / 处理 / 输出 / 异常路径」描述，覆盖 AA/FL 的全部 21 个功能子模块与应用设置模块。业务规则编号（TP-BR-xx）见 §9。

### 5.1 请求构建与发送（C-01）

#### 5.1.1 请求编辑

**输入**

- 请求定义编辑态：方法（HttpMethod）、URL、查询参数行（QueryItem[]）、请求头行（HeaderItem[]）、请求体模式（BodyMode）与内容（raw 文本 / form-data `FormField[]` / urlencoded `UrlEncodedField[]`）、认证配置（AuthType + 凭据字段）、提取规则（ExtractRule[]）、参与运行标记（RunEnabledFlag）。
- 来源：新建空请求、加载已保存请求项、历史回填、Postman/cURL 导入结果。
- 辅助动作：复制当前请求为 cURL、保存到集合（新建/覆盖/另存）。

**处理**

- 查询参数与 URL 同步：从 URL 解析 query 生成参数行（末尾保留空行）；编辑参数行时按 `encodeURIComponent` 重组 URL，含 `{{`/`}}` 的占位片段不编码；`enabled=false` 的参数不拼入 URL；空 key 过滤。
- 请求头行过滤空 key；`enabled` 缺省视为 true；发送前由认证配置与 Cookie 规则追加/覆盖头。
- 请求体按 `meta.bodyMode` 切换：`raw` 保存原文；`form-data` 维护字段行（key/type/value/fileName/contentType/enabled），文件字段经系统文件选择器取路径；`urlencoded` 维护键值对行；保存时压缩空行。
- 保存：写入 `SavedRequest`（新保存分配 `sort_order`，更新覆盖保持原顺序）；`query` 序列化过滤有效项；`meta` 序列化为 camelCase 并省略空行；未选集合时引导先创建或选择集合。
- 打开旧库或损坏 JSON 列时按默认值回退（headers=`[]`、auth=`{type:none}`、query=`[]`、meta 默认 `{bodyMode:raw, formFields:[], urlencodedFields:[], extractors:[], runEnabled:true}`）。

**输出**

- 编辑器请求定义状态（内存态）；已保存的请求项记录；Toast 反馈（已保存 / 已覆盖保存 / 已保存到集合 / 已复制 cURL）。
- 可触发的后续动作：发送（5.1.2）、保存（5.3.2）、复制 cURL（5.6.2）。

**异常路径**

- 保存时集合序号无效 → Toast「无效的集合序号」；未建集合 → 先引导创建集合；请求名称缺省 → 以 `METHOD URL` 作为默认名；空名称不写入。
- 读取/加载损坏 JSON 列 → 回退默认结构，不崩溃、不丢其他字段。
- 文件字段未选择或路径失效在发送阶段校验（见 5.1.2），编辑态允许为空。

#### 5.1.2 请求执行

**输入**

- 请求定义（编辑器态或 SavedRequest）：method/url/headers/body/meta/auth。
- 激活环境：变量映射、CookieJar、TlsConfig（含会话口令 passphrase）；应用设置：timeoutMs/insecure/followRedirects。
- requestId（单请求发送使用固定 composer id；集合运行使用运行固定 id），取消信号，`CancellationToken`。

**处理**

1. **变量渲染（TP-BR-07）**：`{{ key }}` 正则允许内部空白；仅替换激活环境已定义（key trim 匹配）的变量，未定义变量原样保留；作用于 URL、查询参数、请求头 key/value、请求体（raw 文本、urlencoded 字段值、form-data 字段 key/value/fileName/contentType）、认证字段。
2. **前置校验**：URL trim 后非空（否则「请填写请求 URL」）；URL 可被解析（否则「URL 无效」）；请求方法大写归一（缺省 GET）；GET/HEAD 不发送请求体；form-data 文件字段 `value` 渲染后为空 → 「请为「字段名」选择文件」；multipart 字段名非空；文件路径存在（否则「文件不存在：路径」）。
3. **认证应用**：`bearer` 且 token 渲染后非空 → 覆盖设置 `Authorization: Bearer <token>`；`basic` → 覆盖设置 `Authorization: Basic base64(username:password)`；`apikey` → key 缺省 `X-API-Key`，value 非空时覆盖设置该头；`none` 不添加；同名头按大小写不敏感替换。
4. **Cookie 携带**：若 `CookieJar.enabled` 且请求头中不存在 `Cookie`（大小写不敏感），按渲染后的 URL 匹配罐中未过期条目（`secure` 仅 https、`hostOnly` 精确 host 否则域名后缀匹配、path 前缀匹配；按 path 长度降序、name 升序），拼接 `Cookie: name=value; ...`；请求中手写 Cookie 头优先，不再自动追加（TP-BR-05）。
5. **请求体编码**：
   - `raw`：渲染后的文本；
   - `urlencoded`：启用且 key/value 非空的行渲染后编码（`encodeURIComponent`，空格转为 `+`），并覆盖设置 `Content-Type: application/x-www-form-urlencoded`；
   - `form-data`：渲染后构造 multipart（随机 boundary `TinyPost<24位hex>`，若与内容冲突重试最多 4 次，仍冲突则报「multipart boundary 与内容冲突」），文件字段读取原始字节，文本字段按 UTF-8，覆盖设置 `Content-Type: multipart/form-data; boundary=...`；空字段列表不构造 multipart。
6. **HTTP 发送**：按 method/url/headers/body 发出；自动补 `Content-Length`（剔除重复）；每个请求独立请求对象；支持 HTTP/HTTPS；用户显式发起的目标请求是唯一允许的网络访问（TP-BR-01）。
7. **超时与重定向**：总 deadline = `timeoutMs`（最小 1000ms）覆盖整条重定向链；重定向仅在 `followRedirects=true` 时跟随：状态 301/302/303/307/308 且存在 Location 且已跳次数 < 10；`new URL(location, current)` 解析失败 →「重定向 Location 无效」；303 转 GET，301/302 的非 GET/HEAD 转 GET；转 GET 时丢弃请求体；记录每跳 `RedirectHop{status, url, location}`；达到 10 跳后把最后的 3xx 作为最终响应返回；`followRedirects=false` 直接返回 3xx 响应。
8. **TLS 与证书**：`insecure=true` 时跳过 TLS 证书校验（默认 `false`，用户显式开启，开启态须在 UI 可见，TP-BR-08）；环境配置了客户端证书/口令时：必须为 https（否则「客户端证书仅适用于 https」）、必须同时提供 certPath 与 keyPath（否则「客户端证书需要同时选择 cert 与 key」）、文件存在校验（「证书文件不存在：…」「私钥文件不存在：…」「CA 文件不存在：…」）；证书与私钥挂载到连接，口令仅本次会话内存使用、不写入数据库；请求级 TLS 覆盖字段（如存在）优先于环境级配置。
9. **取消与并发**：按 requestId 维护进行中请求；同一 requestId 再次发送先取消上一次（返回「已取消」）；用户取消请求中止当前请求并返回「已取消」；同一时刻仅允许一个活动执行（单请求发送与集合运行互斥，运行中禁用发送）。
10. **响应处理**：读取完整响应字节；整理响应头（`set-cookie` 多行合并为 `\n` 分隔字符串）；按 Content-Type 判定文本/二进制（空、`text/*`、`application/json` 或 `+json`、`application/xml`/`application/xhtml+xml` 或 `+xml`、`application/javascript`/`application/x-javascript`、`application/x-www-form-urlencoded`、`application/graphql`/`application/graphql-response+json` 为文本，其余为二进制）；文本响应按 UTF-8 解码为 `body`；二进制响应不生成文本，原始字节按 requestId 缓存在内存供另存（TP-BR-09）；记录 `durationMs`（整链耗时）、`sizeBytes`、最终 `url`、`statusText`。
11. **后处理（单次发送）**：收到任意 HTTP 响应（任意状态码）→ 写入历史快照（5.5.1；二进制响应以占位说明写入 history body，不写 `setCookies`）；若 CookieJar.enabled 且存在 Set-Cookie 事件 → 合并写入激活环境 Cookie 罐并持久化；若响应为 2xx 且非二进制 → 按 `meta.extractors` 执行提取写回（5.2.3）并展示提取结果；非 2xx 或二进制不提取；无激活环境时跳过 Cookie/变量写回，提取提示「没有活动环境」。

**输出**

- `HttpResponsePayload`：`status`、`statusText`、`headers`、`body`、`durationMs`、`error=null`、`url`、`sizeBytes`、`redirects[]`、`binary`、`contentType`、`setCookies[]`。
- 副作用：新增历史条目；激活环境 Cookie 罐/变量更新并持久化；响应区更新；运行态按 §6.1 流转。

**异常路径**

- 校验/准备类（状态 `RequestExecutionStatus.failed`，不写历史，错误中文提示）：请填写请求 URL、URL 无效、请为「x」选择文件、multipart 字段名为空、文件不存在：path、multipart boundary 与内容冲突、重定向 Location 无效、客户端证书仅适用于 https、客户端证书需要同时选择 cert 与 key、证书文件不存在：path、私钥文件不存在：path、CA 文件不存在：path。
- 传输类（状态 `failed`，不写历史）：请求超时、请求失败: <原因>（网络/证书/连接错误）、已取消（状态 `cancelled`）。
- 同一 requestId 的旧请求被取消时旧调用收到「已取消」。
- 收到非 2xx（4xx/5xx）或 3xx（未跟随）响应不是执行失败：正常展示与留档，状态 `completed`，仅集合运行据此停止推进。

#### 5.1.3 响应检视

**输入**

- `HttpResponsePayload`（单次发送）或某运行步骤的响应；历史回填时的响应快照（status/headers/body/durationMs/sizeBytes）。
- 响应搜索关键字；手动提取的 JSONPath 与变量名。

**处理**

- 展示状态码与状态文本（按响应状态着色语义）、耗时、大小、最终 URL、响应头、重定向链（逐跳 status/url/location）、Set-Cookie 事件（本次响应写入 Cookie 罐的 url + line）。
- 响应体按 `ResponseBodyKind` 展示：JSON 尝试缩进格式化，XML 尝试缩进格式化，HTML/text 原样；格式化失败回退原始文本；一律等宽字体只读展示（TP-BR-09）。
- 响应搜索：对响应文本大小写不敏感查找全部匹配位置并高亮，展示匹配计数并可在匹配项间定位。
- 二进制响应：展示 contentType 与 `sizeBytes`，不进入文本渲染管线，仅提供「保存原始响应」（5.1.4）。
- 手动提取到变量：输入 JSONPath 与变量名 → 解析响应 JSON → 按 JSONPath 取值 → 转为字符串 → 写入激活环境（同名覆盖，不存在追加）→ Toast「已写入 变量名」；不依赖 2xx 条件（用户显式操作）。

**输出**

- 响应视图（状态/头/体/耗时/大小/重定向链/Set-Cookie 事件/搜索高亮）；提取结果提示；手动提取写入后的环境变量并持久化。

**异常路径**

- 响应为空或为二进制：展示空态/二进制信息卡，不尝试文本格式化。
- JSON/XML 格式化失败：回退原文并提示，不中断查看。
- 历史回填的响应无重定向链/Set-Cookie 事件（快照未存这些字段），仅展示已有快照内容。
- 手动提取错误（中文提示且不写变量）：响应不是合法 JSON、JSONPath 必须以 `$` 开头、不支持递归下降 `..`、不支持通配符 `*`、不支持过滤表达式、属性不存在：key、路径作用在非对象值上、下标作用在非数组值上、数组下标越界：[n]、不支持多个下标/切片/负数下标、变量名为空、JSONPath 为空、没有活动环境。
- 无激活环境 → 提取结果标记失败「没有活动环境」。

#### 5.1.4 响应落盘

**输入**

- 当前响应（文本或二进制）、`contentType`、`status`、requestId（二进制缓冲键）、经系统保存文件对话框选择的目标路径。

**处理**

- 文本响应：按内容外观选择扩展名（JSON→`.json`、XML→`.xml`、否则 `.txt`），默认文件名 `tinypost-<status>-<timestamp>.<ext>`，以 UTF-8 写入。
- 二进制响应：按 Content-Type 推断扩展名（`application/pdf`→pdf、zip、gz、bin、png、jpg、gif、webp、svg、xls、xlsx、doc、docx，`image/*`→子类型，其余→bin），默认文件名同上规则，从 requestId 对应原始字节缓冲写入。
- 用户取消保存对话框 → 返回 false，Toast「已取消保存」。

**输出**

- 本机目标文件写入成功并 Toast「已保存到文件」/「已保存原始响应」；或取消提示。

**异常路径**

- 无响应可保存时按钮禁用。
- 二进制缓冲不存在（已被新请求覆盖或页面重启）→ 不写文件，提示无法保存原始响应。
- 写入失败（权限/路径/磁盘）→ 中文错误提示，保留响应区数据与原始缓冲。
- 文件对话框取消不算错误。

### 5.2 集合运行（C-02）

#### 5.2.1 运行编排

**输入**

- 目标集合及其请求项列表（`sort_order`、`id`、`meta.runEnabled`）；激活环境；应用设置。

**处理**

- 读取集合内请求项，按 `sort_order` 升序、`id` 升序排列。
- 按 `RunEnabledFlag` 过滤：`meta.runEnabled=false` 不参与，缺省视为参与；参与项组成串行执行序列。
- 运行入口校验：存在激活环境、集合非空、存在参与运行的请求项、当前无进行中执行（发送/运行互斥）。
- 运行编排入口同时提供「参与运行」开关（落在请求项 meta.runEnabled，立即持久化）与拖拽排序（5.3.3）作为编排手段。

**输出**

- 有序参与运行请求项序列；UI 运行入口可用态；校验失败提示。

**异常路径**

- 无激活环境 → 提示「没有活动环境」。
- 集合为空 → 提示「集合里没有请求」。
- 全部请求项不参与运行 → 提示「没有参与运行的请求」。
- 已有运行/发送进行中 → 运行入口禁用或忽略本次触发。

#### 5.2.2 链路执行

**输入**

- 有序参与运行的请求项列表；激活环境（variables / CookieJar / TlsConfig / 会话口令）；应用设置；用户中止信号。

**处理**

1. 顺序串行执行：对每个请求项用**当前**环境变量渲染并准备请求（同 5.1.2 准备步骤），requestId 固定为运行请求 id。
2. 准备失败（缺 URL、缺文件、证书校验失败、multipart 错误等）→ 该步记为失败并停止推进（`RunStepStatus.failed`，错误写入步骤结果）。
3. 发送请求；收到任意 HTTP 响应（任意状态码）→ 写入历史快照（5.5.1，含二进制占位规则）。
4. 合并响应 Set-Cookie 到环境 Cookie 罐（若 `CookieJar.enabled` 且存在事件）；若响应为 2xx 且非二进制 → 按该请求 `meta.extractors` 提取并回写环境（5.2.3），后续步骤立即使用更新后的变量；若响应非 2xx 或为二进制 → **不提取**（TP-BR-06）。
5. 每步发布运行结果：`RunStep { savedId, name, method, status, durationMs, error, stopped, binary, contentType, sizeBytes }` 与 `RunStepStatus`；`proceed = status ∈ [200,300) 且非二进制`，`proceed=false` 时停止推进。
6. 中止：用户点击中止/取消 → 终止当前在途请求并停止后续步骤；已完成的步骤、已写入的历史、已回写的变量与 Cookie 保留。
7. 运行过程中同步刷新历史列表与环境列表；运行结束输出摘要：运行中「正在运行「集合名」」；已取消「已取消「集合名」」；因某步停止「已停止：请求名（错误或状态码）」；全部完成「已跑完「集合名」」。
8. 运行状态 `CollectionRunStatus` 与每步 `RunStepStatus` 按 §6.2 流转，均为运行态、不持久化。

**输出**

- `RunReport { collectionId, collectionName, running, cancelled, steps[] }`，显示于运行结果面板。
- 副作用：每步成功/停止/失败前收到响应均产生历史条目；环境 `cookies` / `variables` 更新并持久化；摘要 Toast。

**异常路径**

- 准备失败 → 该步 `failed`，链路 `stopped`（不再执行后续步骤）。
- 网络错误/超时 → 该步 `failed`，链路 `stopped`，错误信息展示在步骤结果。
- 非 2xx 或二进制响应 → 该步 `stopped`，链路 `stopped`，不提取。
- 用户中止 → 当前步 `cancelled`，链路 `cancelled`，保留已完成步骤与已回写变量。
- 历史写入/环境持久化失败 → 错误提示可见，非静默丢弃；已发送结果仍呈现在步骤中。
- 运行中禁止再次发送请求（互斥）。

#### 5.2.3 提取回写

**输入**

- 请求项 `meta.extractors`（ExtractRule[]：`path`、`variable`、`enabled`）；响应体文本；响应状态码；是否二进制；激活环境变量列表。

**处理**

- 仅当响应为 2xx 且非二进制时执行（集合运行每步与单次发送一致；手动提取见 5.1.3 不受此限）。
- 过滤启用规则（`enabled !== false` 且 path 或 variable 非空）；解析响应 JSON（失败 → 所有规则 `ok=false`，错误「响应不是合法 JSON」）。
- 逐条按 JSONPath 取值（支持 `$`、`.property`、`['property']`/`["property"]`、`[index]`；不支持 `..`、`*`、过滤表达式、切片、多下标、负数下标、转义引号键）；值转换：string 原样、number/boolean 转字符串、null → `"null"`、对象/数组 → JSON 字符串。
- 每条成功命中（`ok=true` 且有值）写入变量：激活环境存在同名 key → 覆盖 value；不存在 → 追加；其余变量保持原顺序。
- 仅当 Cookie 变化或提取命中时持久化环境；提取失败不写入变量、不改变环境。
- 返回 `ExtractionHit[] { variable, path, ok, value?, error? }` 供 UI 展示每条命中/失败原因。

**输出**

- 提取结果列表；更新后的环境变量（`environments.variables` 持久化）；UI 提取提示（成功变量名与失败原因）。

**异常路径**

- 无激活环境 → 全部命中规则标记失败「没有活动环境」，不写入。
- 响应不是合法 JSON → 所有规则失败「响应不是合法 JSON」。
- JSONPath 错误（必须以 `$` 开头 / 不支持递归下降 `..` / 不支持通配符 `*` / 不支持过滤表达式 / 属性不存在：key / 路径作用在非对象值上 / 下标作用在非数组值上 / 数组下标越界：[n] / 不支持多个下标、切片、负数下标 / JSONPath 缺少 ] / 下标为空 / 引号键错误等）→ 对应规则 `ok=false`，其余规则继续。
- 变量名为空 →「变量名为空」；JSONPath 为空 →「JSONPath 为空」。
- 规则未命中不阻断链路；提取失败不影响该步骤已收到的响应、历史与后续停止判定（2xx 且非二进制仍 `succeeded`）。

### 5.3 集合管理（S-01）

#### 5.3.1 集合维护

**输入**

- 集合名称（新建/改名，字符串）、集合 id（改名/删除）、侧栏搜索关键字（可选）。

**处理**

- 集合列表按 `id` 降序展示（id/name/created_at）。
- 新建：名称 `trim` 后非空 → 插入 `collections`；改名：名称 trim 非空且目标集合存在 → 更新名称；删除：二次确认后事务内先 `DELETE saved_requests WHERE collection_id=?` 再 `DELETE collections WHERE id=?`（级联，TP-BR-10）。
- 侧栏搜索在集合名与请求项名/URL 上做大小写不敏感子串过滤（textSearch 语义）。
- 导出集合（便携 JSON）、导入后建立集合见 5.6.3 / 5.6.1。

**输出**

- 最新集合列表与侧栏刷新；Toast（集合已创建/已重命名）；删除后关联请求项从列表消失，编辑器解绑当前集合。

**异常路径**

- 空名称 → 错误「集合名称不能为空」。
- 改名目标不存在 → 错误「目标集合不存在」。
- 用户取消删除确认 → 无操作。
- 数据库写入失败 → 中文错误提示且事务回滚，列表保持原状。

#### 5.3.2 请求项维护

**输入**

- 请求定义（method/url/headers/body/auth/query/meta）、`collectionId`、名称、可选 `id`（更新覆盖）、可选 `insertAfterId`（复制插入位置）、重命名名称、删除 `id`、加载请求项 `id`。

**处理**

- 保存新请求项：计算同集合 `sort_order = MAX(sort_order)+1`（无记录为 0）；`headers`/`auth`/`query`/`meta` 序列化为 JSON（缺省 auth=`{type:"none"}`、query=`[]`、meta=`{}`）；事务内插入；若给定 `insertAfterId`，把新 id 插入该 id 之后并重写同集合全部请求项 `sort_order` 为 0..n-1 连续值（afterId 不存在则追加到末尾）。
- 更新保存（覆盖）：按 id 更新 `collection_id/name/method/url/headers/body/auth/query/meta`，不改 `sort_order`。
- 改名：更新 `name`（空名或与原名相同不改）。
- 复制：以「原名 副本」+ 原请求定义插入原项之后（`insertAfterId` 路径）。
- 删除：物理删除该请求项（TP-BR-10）。
- 加载：按 JSON 列解析为编辑器状态（损坏列回退默认）；列表按 `sort_order ASC, id ASC` 查询。
- 只读「参与运行」开关修改：更新 `meta.runEnabled` 并持久化（失败回滚内存态）。

**输出**

- 更新后的请求项列表与顺序；编辑器绑定状态（id/名称/集合）；Toast（已覆盖保存 / 已保存到集合 / 已复制请求 / 已重命名）；删除后编辑器解除绑定。

**异常路径**

- 未选择集合保存 → 引导创建/选择集合；集合序号非法 →「无效的集合序号」。
- 目标集合/请求项不存在 → 报错或不做修改。
- JSON 列损坏 → 回退默认；数据库失败 → 错误提示并重新加载列表回滚乐观更新。
- 名称为空 → 不保存或使用默认名 `METHOD URL`。

#### 5.3.3 请求项排序

**输入**

- `collectionId`、`orderedIds`（该集合全部请求项 id 的完整新顺序，由拖拽产生）、拖拽交互事件。

**处理**

- 校验 `orderedIds` 与该集合现有请求项数量一致且成员完全一致，否则拒绝。
- 事务内按顺序将 `sort_order` 写为 0..n-1（连续无重复）。
- 拖拽结束前先乐观更新界面顺序；持久化失败时重新加载列表回滚。
- 侧栏搜索激活时禁用拖拽，并提示「清除搜索后再排序」。
- 排序结果即集合运行顺序（TP-BR-06）。

**输出**

- 持久化后的请求项顺序，列表刷新后保持一致；后续集合运行按新顺序执行。

**异常路径**

- 列表不一致 → 错误「orderedIds 与集合内请求项不一致」。
- 空列表 → 无操作返回。
- 事务失败 → 回滚并 Toast「排序保存失败」。

### 5.4 环境与执行上下文（S-02）

#### 5.4.1 环境维护

**输入**

- 环境 id、名称、变量列表（VariableItem[]）、TLS 配置（TlsConfig）、CookieJar、`makeActive` 标记；删除环境 id；启动/刷新请求。

**处理**

- 启动或环境列表为空时自动创建默认环境：名称「本地」，`is_active=1`，默认变量 `baseUrl=http://127.0.0.1:8080`、`token=""`；环境列表按 `id` 升序。
- 新建/编辑：名称 trim 必填；变量只保留 key 非空并 trim；TLS 配置默认 `{certPath:"",keyPath:"",caPath:""}`；`cookies` 传入则保存，不传则保留原值（更新时）；保存环境后默认使其激活（`makeActive=true` + 再次激活）。
- 删除：若当前环境数 ≤ 1 → 拒绝；否则删除；若删除后无激活环境 → 自动激活剩余第一个环境；清理解除该环境的内存 TLS 口令。
- 环境名称 `UNIQUE` 约束；导入遇到重名时（5.6.1/5.6.3）自动追加时间戳后缀重试保存。
- 环境编辑器同时承载变量清单、TLS 路径选择、Cookie 罐条目编辑与导出环境 JSON（只读/编辑并保存）。

**输出**

- 环境列表（含 is_active/variables/tls/cookies）与激活环境刷新；Toast（环境已保存/已删除）；导入结果。

**异常路径**

- 名称为空 →「请填写环境名称」。
- 名称重复 → 保存失败提示（导入路径自动改名重试，如 `name <timestamp>`）。
- 删除最后一个环境 →「至少保留一个环境」。
- 删除/更新不存在环境 → 提示/无操作。
- TLS 路径可暂不存在（保存不校验，发送时校验并报文件不存在）；JSON 列损坏回退默认。

#### 5.4.2 环境激活

**输入**

- 目标环境 id（顶部环境选择器切换、保存环境时自动激活、导入备份的 `isActive`、恢复数据库后重载）。

**处理**

- 事务内执行：`UPDATE environments SET is_active=0`（全部）→ `UPDATE environments SET is_active=1 WHERE id=?`，保证全局唯一激活（TP-BR-04）。
- 激活即整体切换执行上下文：变量取值、Cookie 罐、TLS 证书路径与内存口令均取自激活环境；切换后所有新请求/运行立即使用新上下文。
- 状态派生 `EnvironmentStatus`（激活/未激活）用于选择器与列表徽标。

**输出**

- 当前激活环境更新；后续请求/运行使用新上下文；UI 选择器与徽标刷新。

**异常路径**

- 目标环境不存在/已删除 → 提示并刷新环境列表。
- 事务失败 → 回滚保持原激活环境不变。
- 无激活环境（异常数据）→ 发送/运行前提示「没有活动环境」，引导选择或新建环境。

#### 5.4.3 变量定义

**输入**

- 环境的变量列表（VariableItem[]）、待渲染字符串（URL/query/header/body/auth/字段元信息）、提取写回或手动写入的键值对。

**处理**

- 解析 `variables` JSON：支持 `[{key,value}]` 数组或对象映射；损坏或非数组回退空列表；变量 key trim，空 key 忽略。
- 计算变量映射（key → value，重复 key 后者覆盖）。
- 渲染 `{{ key }}`（允许内部空白；key trim 后查找）：命中替换为 value（可为空字符串），未命中原样保留 `{{key}}`（TP-BR-07）。
- 写回：同名 key 覆盖 value，不存在追加；写回后持久化环境。
- 编辑器维护键值对增删改，末行输入后自动补空行。

**输出**

- 渲染后的字符串用于请求准备；更新后的 `environments.variables`；编辑器变量列表刷新。

**异常路径**

- JSON 损坏 → 空变量表（渲染时保留 `{{...}}`），不崩溃。
- 无激活环境 → 用空变量表渲染，未定义占位保留；写回失败提示「没有活动环境」。
- 变量值为空字符串视为已定义（替换为空串），仅 key 不存在才保留原样。

#### 5.4.4 Cookie 收集与携带

**输入**

- 环境 CookieJar（`{enabled, items: StoredCookie[]}`，缺省 `enabled=true`、`items=[]`）；响应各跳 Set-Cookie 行（`SetCookieEvent{url,line}`）；请求 URL；当前时间。

**处理**

- **收集**：响应每跳收集 Set-Cookie 行与对应 URL 事件；单次发送/集合运行步骤完成后，若 `jar.enabled` 且存在事件 → 逐条解析并合并入激活环境 Cookie 罐，随后清理已过期条目并持久化。
- **Set-Cookie 解析**：首段 `name=value`（name 非空且不含空白/`;`/`,`）；默认 `domain=请求 host`、`path=默认路径`（请求路径最后 `/` 之前，根为 `/`）、`hostOnly=true`、`secure=false`、`expires=null`；`Path`（以 `/` 开头）覆盖路径；`Domain`（去前导 `.`、小写）须与请求 host 匹配（精确或后缀），否则丢弃该条，匹配则 `hostOnly=false`；`Max-Age` 优先于 `Expires`：数值合法时 `expires=now+seconds*1000`，`<=0` 表示删除该 cookie；`Expires` 合法且 `<=now` 删除、否则作为过期时间；按 `name + hostOnly/domain/path` 身份覆盖旧条目。
- **携带**：若 `jar.enabled` 且请求头无 `Cookie` 头 → 按渲染后 URL 过滤（未过期、`secure` 仅 https、`hostOnly` 时 host 精确匹配否则域名后缀匹配、path 前缀匹配），按 path 长度降序、name 升序拼接 `name=value; ...` 放入 `Cookie` 请求头。
- **隔离**：Cookie 罐为环境字段，按环境隔离，不同环境互不污染（TP-BR-05）；环境编辑器可查看/编辑条目（name/value/domain/path 等）与 `enabled` 开关，随环境保存、导出与备份。

**输出**

- 更新后的 Cookie 罐（持久化到 `environments.cookies`）；携带 Cookie 的请求头；响应检视中的 Set-Cookie 事件列表。

**异常路径**

- Set-Cookie 行非法（无有效 name、Domain 不匹配、URL 无效）→ 忽略该条不报错。
- `jar.enabled=false` → 不收集不携带，既有 items 保留。
- Cookie 罐 JSON 损坏 → 回退空罐。
- 无激活环境 → 不收集（响应仍正常展示 Set-Cookie 事件）。

#### 5.4.5 TLS 客户端证书配置

**输入**

- 环境 TLS 配置 `{certPath, keyPath, caPath}`（默认空）、会话口令 passphrase（仅内存，按环境 id 记录）、请求级 TLS 覆盖（契约字段，P4）、请求 URL、全局 `insecure` 开关。

**处理**

- 环境编辑器通过系统文件选择器选取 cert（pem/crt/cer）、key（pem/key）、ca（可选）；路径随环境保存到 `environments.tls`。
- 口令仅在当前运行内存中按环境 id 保存，不写入数据库、不写入日志/错误消息（TP-BR-02）。
- 发送时若存在任一 TLS 字段或口令：
  - URL 必须为 `https:`，否则「客户端证书仅适用于 https」；
  - 必须同时提供 `certPath` 与 `keyPath`，否则「客户端证书需要同时选择 cert 与 key」；
  - 校验文件存在（「证书文件不存在：path」「私钥文件不存在：path」「CA 文件不存在：path」）；
  - 读取证书/私钥/CA 并挂载到 HTTPS 连接；口令用于解密私钥；请求级 TLS 覆盖（若契约传入）优先于环境级字段。
- `insecure=true`（默认 false，用户显式开启）跳过服务器证书校验；开启时 UI 显示常驻警示条（TP-BR-08）。

**输出**

- 带客户端证书的 HTTPS 请求正常发出；TLS 配置保存后持久化；UI 证书路径展示与警示条。

**异常路径**

- 缺少 cert 或 key、文件不存在、非 https 使用 TLS 配置 → 校验错误，不发送，历史不写入。
- 口令错误/证书格式错误/握手失败 → 请求失败中文错误（不含口令）；状态 `failed`。
- 环境 TLS 字段全空且无口令 → 不加载 TLS（普通请求）。
- 证书路径/口令不进入日志、错误文案与便携导出之外的任何位置。

### 5.5 历史记录（S-04）

#### 5.5.1 历史捕获

**输入**

- 请求快照（method、url、headers、body、auth、query、meta）+ 响应快照（status、response_headers、response_body、duration_ms）；创建时间（数据库默认本地时间 `YYYY-MM-DD HH:MM:SS`）。

**处理**

- 单次发送与集合运行每步**收到 HTTP 响应（任意状态码）**后自动 `INSERT INTO request_history`（不可变，仅插入，TP-BR-10）。
- 二进制响应：历史 `response_body` 写入占位文本 `[二进制响应 <type>，<N> 字节]`，不写 `setCookies`/`redirects`；响应头照常写入。
- `status` 由 HTTP 响应提供（非空）；网络失败/超时/取消/准备失败不产生历史条目（无响应可快照）。
- 历史列表按 `id` 降序读取最近 50 条（主键倒序即时间倒序）；状态由 `HistoryStatus` 派生（2xx/3xx 成功、4xx 客户端错误、5xx 服务端错误、null 失败——后者仅兼容旧库/导入数据）。
- 历史条目与列表搜索（侧栏）支持按文本子串（方法/URL 等）过滤显示。

**输出**

- 新增历史记录；历史列表刷新（方法/URL/状态/耗时/创建时间）；无活跃设置修改。

**异常路径**

- 数据库写入失败 → Toast 错误提示，已展示的响应结果不清空。
- 旧库存在 `status=null` 的历史记录 → 正常列出并派生「失败」状态，回填时响应区显示失败占位。
- 二进制响应历史体占位而非原始字节（原始字节仅用于当次另存）。

#### 5.5.2 历史回填

**输入**

- 历史条目（用户点击历史列表项）。

**处理**

- 解析快照字段并回填编辑器：method、url、headers、body、auth（损坏回退 `none`）、query（无则从 URL 解析并补空行）、meta（bodyMode/formFields/urlencodedFields/extractors/runEnabled，损坏回退默认）。
- 同时回填响应区供查看：status（null 显示 0）、response_headers、response_body、duration_ms、sizeBytes（按响应体文本字节数估算）。
- 回填后解除当前已保存请求项绑定（不修改集合内已保存请求）；不写数据库；用户可继续编辑后发送/保存/手动提取。

**输出**

- 编辑器状态与响应区还原为历史快照；后续操作基于该请求定义。

**异常路径**

- JSON 列损坏 → 回退默认/空结构，不崩溃。
- 历史被清空或条目已不存在 → 不执行回填并刷新列表。
- 历史快照不含重定向链/Set-Cookie 事件（只能展示已有字段）。

#### 5.5.3 历史清理

**输入**

- 用户点击「清空历史」并确认（取消则不执行）。

**处理**

- 二次确认后执行 `DELETE FROM request_history`（物理删除全部历史，TP-BR-10）；清空后刷新历史列表为空态，提示当前可做什么（发送请求后自动留档）。

**输出**

- 空历史列表与空态提示（发送请求后会自动留档）。

**异常路径**

- 用户取消确认 → 无操作。
- 数据库删除失败 → 错误提示，列表保留。
- 清空历史不影响集合、环境、设置与备份文件。

### 5.6 导入导出（S-05）

#### 5.6.1 Postman 导入

**输入**

- 用户通过系统打开文件对话框选择的 JSON 文件文本（或粘贴文本）；自动识别 Postman Collection v2.1 / Postman Environment。

**处理**

- **识别与解析 Postman Collection**：
  - JSON 解析失败 →「不是有效的 JSON 文件」；非对象/无法识别（info 缺失且无 item 数组且无 variable）→「无法识别为 Postman Collection」；schema 含 `environment` →「这是 Postman Environment 文件，请导入 Collection」。
  - 集合名：`info.name` trim，缺省「导入的 Collection」；递归展开文件夹（子项名称按 `父 / 子` 拼接，缺名「未命名请求」）。
  - 每个请求映射：method 大写（默认 GET）；URL 支持字符串或对象（`raw` 优先，否则 protocol+host+path+query 拼装）；headers 过滤有 key（`disabled`→enabled=false）；body：`raw`→raw 文本、`urlencoded`→urlencodedFields（过滤有 key，`disabled`→enabled=false）、`formdata`→formFields（`type=file` 时 value=""，`disabled`→enabled=false）；auth 支持 `bearer`/`basic`/`apikey`（缺省继承集合级 auth，无则 `none`；apikey 默认 key `X-API-Key`）；未知 auth 类型→`none`。
  - 集合变量：`variable` 中 key 非空的项收集为 VariableItem[]。
  - 没有可导入请求 →「Collection 中没有可导入的请求」。
  - 落库：新建集合；逐个保存请求项（`sort_order` 递增；`meta` 默认 bodyMode/表单字段/urlencodedFields/extractors=[]/runEnabled=true；query 为空时从 URL 解析）；若存在集合变量 → 新建环境 `<集合名> 变量`（变量列表，不激活；重名自动加时间戳后缀）。导入不去重（同名集合可并存）。刷新侧栏并展开新集合、切到集合 Tab；Toast「已导入 N 个请求」。
- **识别与解析 Postman Environment**：
  - JSON 解析失败同上；schema 含 `collection` 或有 `item` 数组 →「这是 Postman Collection 文件，请作为集合导入」；无 `values` 数组 →「无法识别为 Postman Environment」。
  - 读取 `name`（缺省「导入的环境」）与 `values` 中 `enabled !== false` 且 key 非空的变量；落库新环境（不激活；重名自动加时间戳后缀）；Toast「已导入环境「name」」。

**输出**

- 新集合 + 请求项（+ 可选变量环境）或新环境；侧栏/环境列表刷新；成功 Toast；校验失败 Toast。

**异常路径**

- 文件读取失败/空文件 → 错误提示（非 JSON 或无法识别）。
- JSON 语法错误；Environment 与 Collection 类型误用；空 Collection；变量/请求结构字段缺失按默认值容错（缺名称给默认名）。
- 环境重名 → 自动重命名 `name <timestamp>` 重试；仍失败 → 错误提示。
- 写入中途失败 → 已写入部分保留并提示错误（不静默回滚整批；用户可清理）。

#### 5.6.2 cURL 导入

**输入**

- 导入：粘贴的 cURL 命令文本（导入弹窗）。
- 复制：当前编辑器请求定义 + 激活环境变量 + 认证配置。

**处理**

- **命令词法解析**：去 BOM/trim；空串 →「请输入 curl 命令」；支持单/双引号包裹、反斜杠续行、双引号内 `\n\r\t\"\\\$` 与 `` \` `` 转义；未闭合引号 →「curl 单引号未闭合」/「curl 双引号未闭合」/「curl 字符串转义不完整」/「curl 反斜杠续行不完整」；首 token 须为 `curl` / `curl.exe`（允许路径）否则「请粘贴 curl 命令」。
- **参数解析**：支持 `-X/--request`、`-H/--header`、`-d/--data/--data-ascii`、`--data-raw/--data-binary`、`--data-urlencode`、`-F/--form`（`@file` 文件、`;type=`、`;filename=`、引号路径）、`-u/--user`、`-A/--user-agent`、`-e/--referer`、`-b/--cookie`、`--url`、`-G/--get`、`-k/--insecure`、`-m/--max-time`、`--connect-timeout`、`-o/--output`、短选项合并（如 `-sS`）与常见无值长选项（`--silent` 等）忽略；未知参数 →「不支持的 curl 参数：flag」；缺少取值 →「参数 flag 缺少取值」；flag 不接受取值却带 `=` → 报错；多个 URL →「curl 中出现多个 URL」；无 URL →「curl 中没有 URL」；`-d` 与 `-F` 同用 →「不能同时使用 -d 与 -F」；`--data-urlencode` 与 `-d/--data` 同用 →「不能同时使用 --data-urlencode 与 -d」；`-F` 无效 →「无效的 -F 参数：…」/「不支持 curl 的 <file 读入语法，请改用 @file」；`--data-urlencode` 文件读取 →「--data-urlencode 不读取文件」；`-H` 无冒号 →「无效的请求头：…」。
- **映射**：method 显式优先（大写），否则有 body/form → POST，`-G` → GET；`-d` 数据：GET（含 `-G` 且方法为 GET）时拼到 URL query，否则尝试解析为 urlencoded（单行且含 `=`、非 JSON/XML）→ `bodyMode=urlencoded` + 字段，否则 `bodyMode=raw` 并自动补 `Content-Type: application/x-www-form-urlencoded`（若头中无 Content-Type）；`--data-urlencode` → `urlencoded` 字段；`-F` → `form-data` 字段；`-u user:pass` → `AuthConfig.basic`；`-k/--insecure` → `insecure=true`；`-A/-e/-b` 映射为 User-Agent/Referer/Cookie 头。
- **导入结果**：校验 method 属于 HttpMethod，否则提示「不支持的方法：X」；回填编辑器（method/url/headers/body/bodyMode/formFields/urlencodedFields/auth；保留当前 extractors/runEnabled；不自动保存到集合）；若解析得 `insecure=true` 则开启全局不安全证书并展示警示条，Toast「已导入 cURL，并允许不安全证书」；否则 Toast「已导入 cURL」。
- **复制 cURL**：对当前编辑器请求先按激活环境渲染变量并应用认证头（同发送准备，过滤禁用/空 header），按 `curl -X METHOD 'url'` + `-H 'key: value'` + 视 bodyMode 输出 `-F` / `--data-urlencode` / `--data-raw`（shell 单引号转义 `'`→`'\''`；GET/HEAD 不输出体；multipart/urlencoded 模式移除 Content-Type 头），写入系统剪贴板；成功 Toast「已复制 cURL」，失败「复制失败」。

**输出**

- 编辑器请求定义（导入）；剪贴板文本（导出）；Toast。

**异常路径**

- 所有解析错误在弹窗/Toast 中文提示，不修改当前编辑器状态。
- 剪贴板不可用 →「复制失败」。
- 命令为 GET 且含 `-d` 等边界按上述映射处理，不报错。

#### 5.6.3 便携备份与恢复

**输入**

- 导出集合（集合及有序请求项）或导出环境（环境编辑器当前内容）；
- 导入文件（JSON 文件文本或 `.db` 文件路径）、保存路径（系统对话框选择）、二次确认结果；
- 备份/恢复动作（BackupAction：backup / restore）。

**处理**

- **便携 JSON 格式（`PORTABLE_VERSION = 1`，camelCase，省略 null 可选字段）**：
  - `tinypost.collection`：`{version:1, kind, name, requests:[PortableRequest]}`；`PortableRequest {name, method, url, headers, body, auth, query, bodyMode, formFields, urlencodedFields, extractors, runEnabled}`；导出时按 `sort_order`/`id` 排序，query 取已存 query 或从 URL 解析并过滤有效项；默认文件名 `<集合名>.json`。
  - `tinypost.environment`：`{version:1, kind, name, variables(过滤空 key), tls, cookies}`；默认文件名 `<name>.json`；环境名为空提示「请填写环境名称」。
  - `tinypost.backup`：`{version:1, kind, collections:[{name, requests[]}], environments:[{name, variables, isActive?, tls, cookies}], settings?: AppSettings}`（导入用；`settings` 校验 timeoutMs≥1000、insecure/followRedirects 布尔）。
- **便携 JSON 导入校验**：JSON 解析失败 →「不是有效的 JSON」；缺 version →「缺少 version」；版本不符 →「不支持的文件版本：X（当前仅支持 1）」；kind 不可识别 →「无法识别的 kind」；字段校验错误沿用原消息语义（如「集合缺少名称」「集合的 requests 必须是数组」「请求 #n 缺少名称」「请求「name」缺少方法」「请求「name」缺少 URL」「bodyMode 无效」「请求「name」的请求头 #n 缺少 key」「auth.type 无效」「表单字段 #n type 无效」「备份集合 #n 缺少名称」「settings.timeoutMs 无效」等）。
- **便携 JSON 导入落库**：`collection` → 新建集合 + 请求项；`environment` → 新建环境（不激活）；`backup` → 先确认「将导入备份中的集合和环境，不会删除现有数据。完整数据库请用「恢复」。继续？」，再逐个导入集合/请求项、环境（`isActive=true` 激活该环境）、若含 settings 则同步应用 timeoutMs/insecure/followRedirects；Toast「已导入备份中的集合和环境」；集合导入展开并切到集合 Tab；文件识别顺序：`kind` 以 `tinypost.` 开头走便携解析，`info.schema` 含 `environment` 或存在 `values` 数组走 Postman Environment，否则 Postman Collection。
- **整库备份**：先将内存库落盘到 `tinypost.db`，再复制到用户选择的目标文件（默认文件名 `tinypost-backup-YYYY-MM-DD-HH-MM-SS.db`，扩展名 `.db`）；取消 → Toast「已取消备份」；成功 Toast「已备份全部数据」。
- **整库恢复**：二次确认「恢复将用备份覆盖当前全部本地数据（集合、环境、历史、设置），且不能撤销。确定继续？」；校验文件存在（「备份文件不存在」）与有效性（临时打开并执行 `SELECT name FROM sqlite_master LIMIT 1`，失败 →「该文件不是有效的 TinyPost 数据库备份」）；将当前库复制为 `<db>.before-restore` 安全备份；替换库文件→重新打开→执行兼容迁移（增量补列）→落盘；成功后删除安全备份；失败则回滚安全备份并重新打开旧库；成功后重载全部数据与设置（timeoutMs/insecure/followRedirects）、清空内存 TLS 口令、解除编辑器绑定；Toast「已从备份恢复」；取消 →「已取消恢复」。

**输出**

- 导出文件（便携集合/环境 JSON、整库 `.db` 备份）；导入产生的新集合、请求项、环境与设置；恢复后的整库数据与 UI 重载；Toast 反馈。

**异常路径**

- 上述所有校验/IO 错误以中文 Toast 提示，不静默失败。
- 恢复失败 → 自动回滚到安全备份并保持原库可用，提示「恢复失败」语义错误。
- 覆盖/导入确认取消 → 无操作。
- 旧版本库/旧备份（v0.2.0）→ 直接恢复并自动补列迁移；新备份可被旧版恢复（格式保持 v1 兼容）。
- 导入备份 JSON 中部分字段无效 → 整体拒绝并提示原因（解析先于写库校验）。

### 5.7 应用设置（D-01）

**输入**

- 设置项：`timeoutMs`（毫秒；UI 以秒输入 1–300，默认 60 秒）、`insecure`（默认 false）、`followRedirects`（默认 true）；启动加载；便携备份/恢复后的 settings；系统明暗主题事件。

**处理**

- 启动从 `settings` 表读取 KV：`timeoutMs` 数值有限且 ≥1000 才生效，否则默认 60000；`insecure === "1"` 为 true，否则 false；`followRedirects !== "0"` 为 true，否则 false。
- 保存：`INSERT OR REPLACE` 写入 `timeoutMs`（字符串）、`insecure`（"1"/"0"）、`followRedirects`（"1"/"0"）；顶栏内联即时保存（超时输入取整并钳制 1–300 秒后乘 1000；切换开关即刻落库）。
- 语义：每次请求执行/集合运行读取最新设置；`insecure=true` 时顶栏下方常驻警示条「已允许不安全证书，TLS 证书校验已关闭——仅建议用于内网自签环境」（TP-BR-08）；明暗主题无持久设置项，始终跟随系统。
- 超时输入非有限数忽略；超时范围外钳制；主题变化实时应用亮/暗主题令牌。

**输出**

- 生效的执行选项与持久化 settings 记录；顶栏控件状态与警示条显隐；主题切换。

**异常路径**

- 非法/缺失 setting 值回退默认，不阻断启动。
- 保存失败 → 用户可见提示（不静默），内存值保留、下次启动回退旧值。
- 系统主题 API 不可用时默认亮色，不崩溃。

## 6. 状态机与流转（T2）

> 状态枚举统一登记在 `01-solution/common-spec/04-business-enum.md`；本节仅引用枚举（code + label），不内联重定义。

### 6.1 请求执行状态机（RequestExecutionStatus）

| 状态（枚举池） | 含义 | 进入条件 | 允许流转 |
|---------------|------|---------|---------|
| `pending`（待发送） | 请求定义就绪，尚未发出 | 初始化请求执行 | → `sending` |
| `sending`（发送中） | 请求已发出，等待响应 | 用户点击发送 / 集合运行步骤开始 | → `completed`；→ `failed`；→ `cancelled` |
| `completed`（已完成） | 收到任意 HTTP 响应（含 3xx/4xx/5xx） | HTTP 响应到达 | 终态（写历史、合并 Set-Cookie、按规则提取） |
| `failed`（失败） | 未取得响应（校验/准备/网络/超时/TLS/文件错误） | 准备校验失败或传输异常 | 终态（错误提示，不写历史） |
| `cancelled`（已取消） | 用户主动取消或同 requestId 被新请求取消 | 取消指令 / 同 id 重发 | 终态（提示「已取消」，不写历史） |

- 持久化：不持久化（运行态）；历史仅由 `completed` 写入请求快照。
- 并发约束：同一 requestId 仅一个在途执行；同一时刻全局仅一个活动执行（发送或集合运行互斥）。

### 6.2 集合运行状态机（CollectionRunStatus / RunStepStatus）

**CollectionRunStatus（运行级）**

| 状态（枚举池） | 含义 | 进入条件 | 允许流转 |
|---------------|------|---------|---------|
| `pending`（待运行） | 已确定参与运行序列，尚未开始 | 运行编排通过（5.2.1） | → `running` |
| `running`（运行中） | 串行执行进行中 | 开始执行首个步骤 | → `completed`；→ `stopped`；→ `cancelled` |
| `completed`（已跑完） | 全部参与项成功走到末尾 | 最后一步 `succeeded` 且无后续 | 终态 |
| `stopped`（已停止） | 某步失败/非 2xx/二进制/准备错误 | 步骤 `stopped` 或 `failed` | 终态（保留已完成步骤与已回写变量） |
| `cancelled`（已取消） | 用户中止运行 | 中止指令 | 终态（保留已完成步骤与已回写变量） |

**RunStepStatus（步骤级）**

| 状态（枚举池） | 含义 | 进入条件 | 允许流转 |
|---------------|------|---------|---------|
| `pending`（待执行） | 等待轮到该步骤 | 进入运行序列 | → `sending` |
| `sending`（发送中） | 准备完成并已发出请求 | 步骤开始 | → `succeeded`；→ `stopped`；→ `failed`；→ `cancelled` |
| `succeeded`（成功） | 收到 2xx 且非二进制响应 | 响应判定 `proceed=true` | 终态（继续下一步） |
| `stopped`（已停止） | 收到非 2xx 或二进制响应 | 响应判定 `proceed=false` | 终态（链路 `stopped`，不提取） |
| `failed`（失败） | 准备失败或网络异常/超时（未取得响应） | 校验/准备/传输错误 | 终态（链路 `stopped`） |
| `cancelled`（已取消） | 用户中止当前步骤 | 中止指令 | 终态（链路 `cancelled`） |

- 持久化：不持久化（运行态展示于运行结果面板）；每步收到响应时写入历史条目与环境更新。
- 停止/失败/取消后保留：已完成步骤及其历史、已写回的环境变量与 Cookie 罐（TP-BR-06）。

### 6.3 环境激活状态（EnvironmentStatus）

| 状态（枚举池） | 含义 | 进入条件 | 允许流转 |
|---------------|------|---------|---------|
| `未激活`（EnvironmentStatus 未激活） | 非当前执行上下文环境（`is_active=0`） | 新建未指定激活 / 切换到其他环境 | → `激活` |
| `激活`（EnvironmentStatus 激活） | 当前唯一执行上下文环境（`is_active=1`） | 设为激活 / 保存环境自动激活 / 默认环境创建 / 删除后自动接替 | → `未激活`（切换其他环境）；删除（物理） |

- 约束：任意时刻最多一个激活（TP-BR-04）；至少保留一个环境；删除激活环境后自动激活剩余第一个；切换事务内先清后置。

### 6.4 状态与枚举池映射

| 状态机/场景 | 引用枚举 | 枚举池文件 | 持久化 |
|------------|---------|-----------|--------|
| 请求执行 | RequestExecutionStatus | 04-business-enum.md | 否（运行态） |
| 集合运行 | CollectionRunStatus、RunStepStatus | 04-business-enum.md | 否（运行态） |
| 环境激活 | EnvironmentStatus | 04-business-enum.md | 是（`environments.is_active` 派生） |
| 请求项参与运行 | RunEnabledFlag | 04-business-enum.md | 是（`saved_requests.meta.runEnabled`） |
| 响应体呈现 | ResponseBodyKind | 04-business-enum.md | 否（按 Content-Type 推断） |
| 历史状态 | HistoryStatus | 04-business-enum.md | 是（由 `request_history.status` 派生） |
| 备份/恢复 | BackupAction | 04-business-enum.md | 否（操作语义） |
| 导入格式 | ImportFormat | 04-business-enum.md | 否（解析器路由） |

## 7. 查询筛选与导出（T4 / T5）

### 7.1 查询与筛选（T4）

| 列表/区域 | 筛选/排序维度 | 说明 |
|----------|--------------|------|
| 历史列表 | 时间倒序（`id DESC`）、limit 默认 50；侧栏关键字搜索 | 展示 method/url/status/duration_ms/created_at；无服务端分页 |
| 集合侧栏 | 关键字搜索（集合名、请求项名、URL 子串，大小写不敏感） | 搜索态禁用拖拽排序；集合/请求项按 id/`sort_order` 展示 |
| 环境列表 | 按 id 升序；名称 + 激活徽标（EnvironmentStatus） | 顶部选择器与编辑弹窗共用 |
| 响应文本 | 关键字搜索（大小写不敏感，高亮全部匹配并可定位） | 仅文本响应；二进制不提供搜索 |
| 运行结果面板 | 按执行顺序展示步骤 | 不提供历史查询接口 |

### 7.2 导出需求（T5）

| 导出物 | 格式与字段 | 触发 |
|--------|-----------|------|
| 响应体另存为 | 文本：按内容 `.json`/`.xml`/`.txt`（UTF-8）；二进制：按 Content-Type 扩展名，原始字节 | 响应检视「另存为」 |
| 集合导出 | 便携集合 JSON（`version:1, kind:"tinypost.collection", name, requests:[name, method, url, headers, body, auth, query, bodyMode, formFields, urlencodedFields, extractors, runEnabled]`） | 集合操作菜单「导出集合」 |
| 环境导出 | 便携环境 JSON（`version:1, kind:"tinypost.environment", name, variables, tls, cookies`） | 环境编辑器「导出环境」 |
| 整库备份 | `.db` 单文件（当前 SQLite `tinypost.db` 完整副本） | 备份按钮/菜单（BackupAction=backup） |
| cURL 文本 | shell 单引号转义命令（方法/URL/头/体/认证） | 请求编辑器「复制 cURL」 |
| 历史列表导出 | 无（N/A：本地工具无台账导出诉求；历史快照响应用户可单条在响应区另存） | — |

## 8. 外部对接与数据映射（T6 / T7 / T8）

### 8.1 对接系统与格式（T6）

| 对接对象 | 方向 | 方式 | 说明 |
|---------|------|------|------|
| 目标 HTTP/HTTPS 系统 | 出站 | HTTP/HTTPS（HttpMethod 七值；自签/insecure、客户端证书、Bearer/Basic/API Key） | 唯一允许的网络访问（TP-BR-01） |
| Postman Collection v2.1 | 入站 | JSON 文件导入 | 集合/请求项/变量 → 新集合 + 请求项 + 可选环境 |
| Postman Environment | 入站 | JSON 文件导入 | values → 新环境 |
| cURL 命令 | 入站/出站 | 文本粘贴导入 / 剪贴板复制导出 | 请求定义映射 |
| TinyPost 便携 JSON（v1） | 入站/出站 | 文件导出/导入（collection/environment/backup） | 跨端与跨机器互通 |
| TinyPost SQLite 数据库 | 入站/出站 | `.db` 文件备份（出）/恢复（入） | 覆盖式恢复 + 失败回滚；直读 v0.2.0 旧库 |
| 系统文件对话框 | 平台能力 | 由双端应用外壳实现并注入 | 打开/保存路径；取消不是错误 |

### 8.2 数据映射（T7）

| 来源 | 字段/规则 | 目标 |
|------|----------|------|
| Postman Collection request | method（大写，缺省 GET）；url（raw 优先，否则 protocol+host+path+query）；header（disabled→enabled=false；空 key 丢弃）；body.mode → BodyMode（raw/urlencoded/formdata→form-data，其余→raw）；auth（bearer token / basic username+password / apikey key 默认 X-API-Key；缺省继承集合 auth） | SavedRequest / RequestMeta / AuthConfig |
| Postman Collection variable / info.name | variable key 非空 → VariableItem[]；无 info.name →「导入的 Collection」；文件夹名用 ` / ` 拼接 | 环境 `<集合名> 变量` 与集合/请求项名称 |
| Postman Environment | values 中 enabled!==false 且 key 非空 → VariableItem[]；无 name →「导入的环境」 | 新 Environment |
| cURL flags | -X→method；-H→HeaderItem；-d/--data-raw→raw/urlencoded；-F→FormField；--data-urlencode→UrlEncodedField；-u→AuthConfig.basic；-k→insecure=true；-A/-e/-b→头；-G→query；URL 位置参数/--url→url | 编辑器请求定义 |
| 便携集合/环境/备份 | 字段与 SavedRequest/Environment/AppSettings 一一映射（camelCase）；`runEnabled` 缺省 true；`auth` 缺省 none；`cookies` 缺省 `{enabled:true,items:[]}`；`tls` 缺省空路径 | 新集合/请求项/环境/设置 |
| 引擎/导出映射 | RequestMeta ↔ meta JSON（bodyMode、formFields、urlencodedFields、extractors、runEnabled）；query ↔ saved_requests.query JSON；headers ↔ JSON | SQLite 5 表 |

### 8.3 幂等与重复处理（T8）

| 场景 | 策略 |
|------|------|
| Postman / 便携 JSON 导入 | 不去重：允许重名集合并存；记录追加；导入不删除现有数据；便携备份导入需先确认 |
| 重名环境（导入路径） | 名称 UNIQUE 冲突自动追加时间戳后缀重试（`name <timestamp>`） |
| 整库恢复 | 覆盖式（先二次确认）；失败自动回滚安全备份并恢复原库；成功后重载全部数据 |
| 集合删除 | 级联删除请求项，事务保证一致 |
| 请求保存/更新 | 新保存按 `sort_order` 追加；更新按 id 覆盖不改顺序 |
| 拖拽排序 | 完整 `orderedIds` 原子重排为 0..n-1；重复提交结果幂等 |
| 重复发送 | 同一 requestId 再次发送取消旧请求；历史按每次完成的响应各记一条 |
| 提取回写 | 同名变量覆盖值，不存在追加（重复执行幂等） |
| 历史清空 | 物理删除全部（TP-BR-10），无回收站 |

## 9. 业务规则（N3）

### 9.1 红线与业务规则（TP-BR-01~10）

| 规则 | 产品要求 | 验证点 |
|------|---------|--------|
| TP-BR-01 离线优先 | 无遥测/崩溃上报/云同步/外发统计/在线更新检查/CDN/WebView；唯一网络访问是用户显式发起的目标请求 | 静态扫描无遥测依赖与远程资源；抓包仅见目标请求 |
| TP-BR-02 敏感数据 | token/密码/Cookie/客户端证书路径/口令仅存本机 SQLite（口令仅内存不落库）；不写入日志/错误消息；不在备份之外导出 | 错误文案/日志审查；口令内存态检查 |
| TP-BR-03 三平台等价 | Windows x64、银河麒麟 V10 SP3 arm64、通用 Linux x64 行为一致；允许原生依赖但须三平台可运行 | 双端同 PageSpec/同文案/同快捷键/同确认规则；三平台发布产物可运行 |
| TP-BR-04 环境互斥 | 同一时刻仅一个激活；变量渲染、Cookie 携带、TLS 证书取自激活环境 | 事务先清后置；切换后上下文整体变化 |
| TP-BR-05 Cookie 隔离 | Cookie 罐按环境隔离；仅响应 Set-Cookie 写入；请求发出前按 URL 匹配携带 | Cookie 用例：域/路径/过期/secure/环境隔离 |
| TP-BR-06 集合运行语义 | 严格按 `sort_order` 串行；`meta.runEnabled=false` 不执行；提取写回供后续使用；任一步非 2xx 或二进制即停且不提取 | 运行用例：顺序、跳过、2xx 提取、非 2xx/二进制停止不提取、中止保留已写变量 |
| TP-BR-07 变量渲染 | 发出前渲染，作用于 URL/Query/Headers/Body；未定义变量原样保留并可辨识 | 渲染用例：已定义替换、空白容错、未定义原样 |
| TP-BR-08 insecure | 默认关闭，用户显式开启；开启状态在 UI 可见（常驻警示条） | 默认值检查；开启态警示条可见 |
| TP-BR-09 二进制响应 | 不进文本渲染管线，仅另存为；文本按 Content-Type 格式化 | 二进制响应展示与另存用例 |
| TP-BR-10 排序与物理删除 | 历史/集合按时间倒序、`sort_order` 排序；删除即物理删除，无审计诉求 | 删除/清空用例；顺序一致性 |

### 9.2 规则细节（继承 v0.2.0 行为 oracle）

- **URL 与查询参数**：`buildUrl` 将启用且有 key 的查询项编码重组，`{{...}}` 占位不编码；禁用项不拼入；URL 中已有 query 解析为参数行。
- **认证覆盖**：认证产生的头覆盖同名已有头（大小写不敏感）；bearer token 为空不设置；apikey value 为空不设置；basic 始终设置（允许空用户名/密码）。
- **Cookie 优先级**：请求头已有 Cookie 头时不自动追加；`jar.enabled=false` 时不收集、不携带。
- **重定向规则**：最多 10 跳；303→GET，301/302 非 GET/HEAD→GET；转 GET 丢弃 body；Location 解析以当前 URL 为基准；总超时覆盖整链。
- **请求级 TLS 优先**：请求执行载荷中的 TLS 覆盖字段优先于激活环境 TLS 配置（用户界面入口为环境级 TLS 配置）。
- **请求/集合顺序**：保存新请求项追加末尾；复制插入原项之后；拖拽重排为 0..n-1 连续整数。
- **历史口径**：仅在收到 HTTP 响应时留档（含 4xx/5xx）；网络失败/超时/取消/准备失败不留档；二进制响应历史体为占位文本。
- **环境守卫**：至少保留一个环境；删除激活环境后自动激活剩余第一个；启动空库创建默认环境「本地」并激活。
- **导入容错**：字段缺失使用默认值；未知 auth 类型回退 `none`；批量导入中途失败保留已导入部分并提示。
- **用户可见文案**：中文、直白、说明原因与下一步；禁止 emoji/感叹号堆叠、空洞夸赞、系统腔（ER-04）。

## 10. 非功能性要求（N1，按产品形态）

| 维度 | 实际约束 |
|------|---------|
| 产品形态 | 单机单用户本地桌面工具：无服务端、无多租户、无账号权限、无高可用/集群/弹性伸缩需求；三平台行为等价（TP-BR-03） |
| 目标框架与发布 | C# 12 / .NET 8（LTS）；Windows x64 WinUI 3 非打包自包含（`WindowsPackageType=None`、`WindowsAppSDKSelfContained=true`）；Linux arm64/x64 Avalonia UI 11 自包含发布（`--self-contained true`）+ `.deb` / `tar.gz`；Skia 渲染（X11，Wayland 经 XWayland） |
| 启动与响应性能 | 启动到可用 ≤ 3s（本地 SQLite 直读，典型数据量）；发送/运行不阻塞 UI 线程（异步 + 取消）；集合运行与发送互斥，单步开销以目标服务耗时为主，工具自身序列化/渲染开销可忽略 |
| 数据量级 | 单机使用：历史千级（列表默认取近 50 条）、请求项百级、集合数十、环境数十；SQLite 单文件足够；大列表虚拟化/分页展示，大响应文本分块渲染防卡顿 |
| 超时与取消 | 请求超时 1–300 秒（默认 60 秒，最小 1000ms）；超时覆盖整条重定向链；任意发送/运行可取消，取消抛 `OperationCanceledException` 语义并保留已完成结果 |
| 并发与事务 | SQLite 写事务串行、事务内不 await/不发 HTTP；同一 requestId 再次发送取消旧请求；同一时刻仅一个活动执行；写操作事务化（环境激活互斥、集合级联删除、排序重排、备份恢复、环境增改） |
| 离线与资源 | 禁止 webfont/CDN/远程图片/WebView/在线更新/遥测/崩溃上报；字体使用系统栈（Windows Cascadia Code/Segoe UI/Microsoft YaHei UI；Linux Sarasa Mono SC/Noto Sans CJK 回退）；图标矢量内嵌 |
| 数据兼容与迁移 | 直读 v0.2.0 `tinypost.db`（5 表 schema 与 JSON 列 camelCase 不变，增量补列迁移）；默认库路径 Windows `%APPDATA%\tinypost\tinypost.db`、Linux `~/.config/tinypost/tinypost.db`（XDG_CONFIG_HOME 优先）；`PORTABLE_VERSION=1` 双端互通、旧版可恢复新备份 |
| 安全与隐私 | 敏感数据仅本机（TP-BR-02）；`insecure` 默认 false 且开启态可见（TP-BR-08）；证书校验默认开启；客户端证书口令不落库；错误消息不暴露堆栈/口令/证书内容 |
| 可达性与交互约定 | 双端共用同一套交互：焦点可见、`Escape` 关闭对话框、`Ctrl+Enter` 发送、`Ctrl+S` 保存（按上下文：请求/环境/cURL 导入）；系统减少动效时禁用过渡动画；明暗主题跟随系统；水墨与纸设计令牌（身份绿/暖纸底/圆角 6·10·14/方法色/mono 等宽数字） |
| 可维护性 | 业务逻辑集中在平台无关 `TinyPost.Core`，双端表现层共享 `TinyPost.App.Shared`，平台差异限于壳层；核心库有对应 xUnit 测试（旧 vitest 用例移植 + 数据兼容测试）；服务接口 XML 文档完整、无 TODO/占位实现 |
| 可靠性 | 恢复失败回滚安全备份；写入失败给出可见提示并回滚乐观更新；导入错误中文可读；不静默失败 |

## 11. 异常场景汇总（N2）

| # | 场景 | 产品处理 |
|---|------|---------|
| 1 | 网络失败 / 超时 | 状态 `failed`；响应区/步骤显示中文错误（请求超时 / 请求失败: 原因）；**不写历史**；环境不变；可在界面重试 |
| 2 | URL 为空 / 无效 | 提示「请填写请求 URL」/「URL 无效」；不发送、不写历史；集合运行步骤记 `failed` 并停止链路 |
| 3 | 用户取消请求/运行 | 状态 `cancelled`；当前步/请求提示「已取消」；已完成步骤、历史、已回写变量保留 |
| 4 | 自签证书 / 证书错误 | 默认校验失败报错；用户显式开启 insecure 后放行，顶栏常驻警示条 |
| 5 | 客户端证书缺失 / 路径无效 / 口令错误 | 校验/加载错误中文提示且不发送；状态 `failed`；口令不进入错误文案 |
| 6 | 响应体过大 / 二进制 | 不进入文本渲染；展示类型/大小并提供「保存原始响应」；历史 body 存占位文本 |
| 7 | 备份恢复冲突 / 损坏文件 | 覆盖前二次确认；无效文件拒绝并提示；失败自动回滚安全备份；成功后全量重载 |
| 8 | 变量缺失 | 未定义变量原样保留 `{{key}}`，渲染结果可辨识（TP-BR-07） |
| 9 | 提取失败 / 非 JSON / JSONPath 错误 | 提取结果逐条展示失败原因，不写入变量；不阻断链路继续（2xx 且非二进制仍成功） |
| 10 | 非 2xx / 二进制响应（集合运行） | 步骤 `stopped`；链路停止；不执行提取；已收到响应仍写历史 |
| 11 | 无激活环境 | 发送/运行前提示「没有活动环境」；提取回写提示「没有活动环境」；渲染使用空变量表 |
| 12 | 删除最后一个环境 | 拒绝并提示「至少保留一个环境」 |
| 13 | 请求项排序列表不一致 / 保存失败 | 提示并重新加载列表回滚；不发生部分写入（事务） |
| 14 | 导入文件非法 / 类型不符 / 结构错误 | 中文错误提示并保持界面原状；不写库 |
| 15 | 重名环境 / 重名集合 | 环境唯一约束（导入时自动加时间戳后缀重试）；集合允许重名（不去重） |
| 16 | 历史 JSON 列损坏 / 旧库缺列 | 启动迁移自动补列；损坏 JSON 回退默认值，不崩溃 |
| 17 | 设置值非法 | 回退默认（timeout 60000 / insecure false / followRedirects true）；UI 超时输入钳制 1–300 秒 |
| 18 | 无响应可另存 / 二进制缓冲失效 | 按钮禁用或提示无法保存原始响应，不写空文件 |
| 19 | cURL 解析错误 | 提示具体错误（引号未闭合/不支持参数/缺 URL 等），不修改当前编辑器 |
| 20 | 文件写入/读取失败 | 中文错误提示并保留 UI 数据，不静默失败 |

## 12. 历史需求（N4）

- **历史快照完整性**：`request_history` 保存 `auth` / `query` / `meta`（迁移列），保证历史回填后发送行为与当时一致；二进制响应仅存占位说明，原始字节不落库。
- **无审计诉求**：本地工具，集合/请求项/环境/历史删除均为物理删除（TP-BR-10）；无操作日志、无操作人字段。
- **兼容追溯**：必须能直读 v0.2.0 旧库、恢复旧版 `.db` 备份与旧版便携 JSON；新客户端生成的便携 JSON 与备份旧版可读；迁移只增列不删列/不改列名。
- **版本演进**：便携 JSON 以 `PORTABLE_VERSION=1` 标识；不支持版本明确拒绝（「不支持的文件版本：X（当前仅支持 1）」）；数据库迁移等价旧 `ensureColumn` 增量补列。

## 13. PRD 完备性检查结论（D2-1）

### 13.1 功能类型判定

**混合类型**：**主数据类 + 工具类 + 集成对接类**。

- 主数据类：集合、请求项、环境、历史条目（本地持久化数据生命周期与顺序/激活约束）。
- 工具类：请求构建与发送、集合运行、响应检视/落盘、应用设置（无持久业务状态机的执行能力，运行态以子流程建模）。
- 集成对接类：Postman Collection v2.1 / Postman Environment / cURL / 便携 JSON / SQLite 备份恢复（入站/出站格式映射与幂等规则）。

### 13.2 三层检查结果

| 层级 | 编号 | 检查项 | 结果 | 证据章节 |
|------|------|--------|------|---------|
| 第一层 | G1 | 业务目标 | ✅ | §1 |
| 第一层 | G2 | 功能范围（做什么/不做什么） | ✅ | §2 |
| 第一层 | G3 | 角色定义 | ✅ | §3 |
| 第一层 | G4 | 领域对象 | ✅ | §4、[domain-model.md](domain-model.md) |
| 第一层 | G5 | 对象关系 | ✅ | §4.1、§4.2、§4.3 |
| 第二层 | T1 | 业务字段 | ✅ | §4.2、§5 |
| 第二层 | T1a | 被引用关系 | ✅ | §4.3 |
| 第二层 | T2 | 状态流转 | ✅ | §6（引用枚举池） |
| 第二层 | T3 | 审批规则 | N/A | 单机单用户工具，无审批角色与审批流程 |
| 第二层 | T4 | 查询筛选条件 | ✅ | §7.1 |
| 第二层 | T5 | 导出需求 | ✅ | §7.2 |
| 第二层 | T6 | 对接系统 | ✅ | §8.1 |
| 第二层 | T7 | 数据映射 | ✅ | §8.2 |
| 第二层 | T8 | 幂等策略 | ✅ | §8.3 |
| 第二层 | T9 | 输入输出规格 | ✅ | §5（每个功能输入/处理/输出/异常路径） |
| 第三层 | N1 | 非功能性要求 | ✅ | §10 |
| 第三层 | N2 | 异常场景 | ✅ | §11 |
| 第三层 | N3 | 业务规则细节 | ✅ | §9 |
| 第三层 | N4 | 历史需求 | ✅ | §12 |

**检查项**：通过 18/18（G 5/5、T 9/9 适用项、N 4/4）；N/A 1 项（T3 审批规则：单机单用户无审批）。

**结论：通过** — 可进入 D3 API 设计（按激活栈规约 `{stack.api_spec}`：共享核心库 C# 进程内契约）。

### 13.3 相对基线 tinypost PRD v1.2 的变更影响范围（供 D3 变更摘要引用）

| 变更点 | 说明 | 影响范围 |
|--------|------|---------|
| 模块拆分与接口面 | 新模块 `tinypost-client`；原 Electron IPC 27 通道不再作为目标接口面，改为 `TinyPost.Core` 公开 C# 服务接口 + 双端进程内引用 | D3 接口全量重设（不复用 IPC 通道） |
| 三平台基线 | 目标平台从 Windows x64 + 麒麟 arm64 扩展为 Windows x64 + 银河麒麟 V10 SP3 arm64 + 通用 Linux x64；允许原生依赖，三平台行为等价 | 全功能 NFR、打包发布、数据路径 |
| 枚举新增 | 新增 `RequestExecutionStatus`、`CollectionRunStatus`、`RunStepStatus`；`ImportFormat` 增加 `postman-environment`（已登记 `04-business-enum.md`） | D3 枚举引用清单 |
| 领域对象一致与补充 | 沿用 3 聚合根 + 2 子流程 + 值对象群；补充 `StoredCookie` 值对象、明确导入导出/响应/环境等过程数据分类；同步回写 `knowledge/business-concepts` | 领域模型 `domain-model.md`、知识库 |
| 能力补齐口径 | 明确集合/环境便携 JSON 导出与导入、Postman Environment 导入、复制 cURL、手动提取到变量、响应搜索等基线已实现能力的 PRD 描述 | D3 契约操作清单、D4 菜单/Action |
| 历史写入口径 | 以 v0.2.0 行为 oracle 为准：仅收到 HTTP 响应（含 4xx/5xx）写入历史；网络失败/超时/取消不写入（`status=null` 仅兼容旧库历史） | 历史服务契约、测试用例 |
| 主题与 TLS 口径 | 主题仅跟随系统（无独立主题设置项）；请求级 TLS 覆盖为契约字段，用户界面入口为环境级 TLS 配置 | D3 AppSettings 契约、D4 设置/环境页 |
| 不做什么调整 | 移除「仅 win-x64/kylin-arm64 双平台打包」旧限制，改为三平台基线；其余不做边界保持 | D3/D4 范围边界 |

### 13.4 待复核（D2 默认口径）

| # | 事项 | D2 默认取值 | 备选/风险 |
|---|------|------------|-----------|
| 1 | 历史写入语义 | 以 v0.2.0 代码 oracle 为准：仅收到 HTTP 响应（含 4xx/5xx）写入历史，网络失败/超时/取消不写；`status=null` 仅兼容旧库历史 | 基线 `tinypost-prd.md` §7 写「网络失败/超时 历史仍留档 status=null」，与代码不一致 |
| 2 | 基线已实现能力的 PRD 覆盖 | 纳入 Postman Environment 导入、集合/环境便携 JSON 导出与导入、复制 cURL、手动提取到变量、响应搜索 | 基线 D1 FL 菜单未列上述菜单；如需对齐请 D4 阶段补 PageSpec 或回溯 FL |
| 3 | 明暗主题 | 仅跟随系统，无独立主题设置项（沿用 common-spec 注释） | 如需显式主题选项须新增枚举并回写枚举池 |
| 4 | 请求级 TLS 覆盖 | 契约保留字段，用户界面入口为环境级 TLS 配置 | 如要求请求级 UI 配置需新增页面字段（D4） |

## 更新记录

| 版本 | 日期 | 更新说明 |
|------|------|---------|
| v1.0 | 2026-12-19 | 初始生成（模块 tinypost-client）：基于 D1 v3.0 三文档 + D0 澄清 + v0.2.0 行为 oracle；覆盖全部角色与 7 大功能域（21 子模块 + 应用设置），每功能写清输入/处理/输出/异常路径；引用并登记枚举池（新增 3 个运行态枚举、补充 ImportFormat）；非功能要求按单机离线三平台形态落地；PRD 完备性检查 G/T/N 通过（18/18）；领域模型独立落盘 domain-model.md 并同步知识库对象模型 |
