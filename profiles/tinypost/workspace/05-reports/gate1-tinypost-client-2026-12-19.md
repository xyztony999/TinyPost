# Gate 1 验证报告 — 设计→代码门控

| 属性 | 值 |
|------|-----|
| 模块 | tinypost-client |
| 检查时间 | 2026-12-19 |
| API 文档版本 | `tinypost-client-api.md` v1.0 + `tinypost-client-ui-contract.md` v1.0 |
| 检查对象（D1-D4） | `00-architecture/`（BA/AA/FL v3.0、CHANGELOG.md、D0-clarification-tinypost-client.md）；`02-detailed/prd/`（prd-tinypost-client.md v1.0、domain-model.md v1.0）；`02-detailed/api/`（tinypost-client-api.md v1.0、tinypost-client-ui-contract.md v1.0）；`02-detailed/interaction/api-debugger/tinypost-client/tinypost-client.md` v1.0 |
| 枚举/索引 | `01-solution/common-spec/03-common-enums.md`、`04-business-enum.md`、`05-select-service-pool.md`；`INDEX.md` |
| 激活链与口径 | dotnet-core（backend）→ dotnet-desktop（frontend）→ tinypost。按 `engine-rules.md` G1-01~G1-11 为唯一编号源；执行清单按 validation skill Gate 1 展开 + design skill S1~S8 阶段汇总预检。validation skill 中假定 Java/Web 业务系统的条目（HTTP POST、`Result<T>` 包络、`/{domain}/{resource}/{action}`、`{module}_id`、审计字段、MQ、审批等）按「异栈激活时以该栈规则替换」（`core-specs/01-contract.md:5-13,26-52`）判为不适用并写明原因，等价契约检查按 `core-specs/01-contract.md` 模板与 `desktop-specs/01-component-mapping.md:60-68` 执行 |
| **总体判定** | **WARN** —— G1-01~G1-11 全过（11/11）、S1~S8 全过（8/8），无阻断项；附 5 项非阻塞建议项（W-1~W-5，见 §8），按引擎门控语义列建议项供用户确认后进入代码阶段 |

> 证据路径均相对项目仓根 `D:\Project\TinyPost\profiles\tinypost\workspace\`（另注明者除外）。`path:line` 行号以本次检查时文件内容为准。

---

## 1. 引擎检查项逐项结果（G1-01~G1-11，唯一编号源 `engine-rules.md:33-43`）

| # | 检查项 | 结果 | 证据位置与说明 |
|---|--------|------|----------------|
| G1-01 | 架构文档是否与模块设计一致 | ✅ PASS（附 W-1/W-5 建议） | BA v3.0（`00-architecture/business-arch.md:5-7`，L2/L3/L4 见 `:49-167`、架构树 `:173-205`、附录A/B `:213-240`）；AA v3.0（`application-arch.md:5-7`，DDD 四层 `:47-54`、21 个功能子模块 `:66-329`、平台支撑域 P-01~P-06 `:349-407`、技术实现约定 `:484-529`）；FL v3.0（`function-list.md:5-7`，21 个子模块 36 个菜单 `:53-269`、视图树 `:275-346`）。自动计数：BA L4 21 = AA 子模块 21 = FL 子模块 21；FL 菜单 36（§4.1 表行计数）= `function-list.md` 菜单行 36；模块口径与 `D0-clarification-tinypost-client.md:52-63`、PRD §1-§2（`prd-tinypost-client.md:15-66`）、AA 技术约定 ↔ D3/D4（`tinypost-client-api.md:16-78`、`tinypost-client-ui-contract.md:26-41`）一致。非阻断偏差见 W-1（FL 未回填基线已实现扩展能力菜单）与 W-5（主题措辞） |
| G1-02 | PRD 是否覆盖所有业务场景和角色 | ✅ PASS | `prd-tinypost-client.md` §1 业务目标（`:15-31`）、§2 功能范围含做什么/不做什么（`:33-66`）、§3 角色定义（`:68-74`，单一角色 API 调试者）、§4 领域对象/关系/枚举（`:76-146`）、§5 功能需求逐域含输入/处理/输出/异常路径（`:148-732`，覆盖 21 子模块 + 应用设置）、§6 状态机（`:734-797`）、§7 查询筛选与导出（`:799-820`）、§8 对接/映射/幂等（`:822-859`）、§9 业务规则（`:861-889`）、§10-§12 NFR/异常/历史（`:891-938`）、§13.2 三层检查 18/18（`:952-974`；G 5/5、T 适用 9/9 + T3 N/A、N 4/4）。本次独立复核逐项见 §4 |
| G1-03 | API 设计是否完整（路径/请求/响应/错误码） | ✅ PASS（dotnet-core 栈等价映射） | 激活栈规约 `core-specs/01-contract.md:5-13`：本产品无后端/HTTP 接口面，接口面为共享 `TinyPost.Core` 的 C# 进程内 API，禁止 `POST /xxx`/`Result<T>` 包络。`tinypost-client-api.md` §3.1 接口规范（`:135-149`）、§5 服务接口 8 组 39 方法（`IHttpService` 3、`IRequestExecutionService` 3、`IEnvironmentService` 9、`ICollectionService` 9、`ICollectionRunService` 1、`IHistoryService` 3、`ISettingsService` 2、`IImportExportService` 9）均有签名 + 入参/返回/行为校验/错误码/事务/取消并发六列（`:624-915`）；平台端口 `IFileDialogService` 2 方法（`:1003-1024`）；纯函数工具 12 组（`:917-1001`）；错误码表 73 条全局唯一、格式 `TP_<AREA>_<CODE>`（`:196-274`，脚本核对 73/73 唯一、无格式异常、4 列完整）；5 表 schema/DDL/兼容迁移（`:334-495`）与基线 `src/main/db.ts:62-117` 逐列一致；便携 JSON（`:583-594`）与 `src/shared/portable.ts:17-55` 一致；接口覆盖 `core-specs/01-contract.md:26-39` 全部必含操作（HTTP 传输、环境与执行上下文、集合管理、集合运行、历史、设置、导入导出、纯函数工具）；v0.2.0 27 IPC 通道 27/27 有映射（`:1028-1061`，`http 2 + db 19 + dialog 6 = 27`）；附录A 逐条自检 `:1104-1210`。脚本核对接口声明方法全部有对应规格行（缺失 0） |
| G1-04 | 交互设计是否覆盖所有页面类型（列表/表单/详情/审批） | ✅ PASS（桌面双端栈等价映射） | `tinypost-client.md`（PageSpec v1.0）：P-01 主窗口·集合调试页（集合/历史列表树 + 请求编辑器 + 响应区 + 运行结果面板，`§5:137-339`，属列表/详情/编辑混合页）；P-02 环境编辑器模态表单（`§6:341-384`）、P-03 cURL 导入模态表单（`§7:386-408`）、P-04 提取到变量模态表单（`§8:410-431`）、P-05 通用确认对话框（`§9:433-458`）；审批类页面 N/A（单机单用户无审批流，PageSpec `§13.1:535-536` FX-065~086 已注明）。双端覆盖：每页结构/字段/控件表均含 WinUI 3 与 Avalonia UI 11 两列；脚本统计 10 张分页 Action 表（含 5.1 启动动作表）全部含双端触发控件列、47 行分配合计 47 个唯一 Action；`desktop-specs/01-component-mapping.md:60-68` 双端等价 7 项全过（PageSpec `§13.2:546-556`） |
| G1-05 | API 字段与交互规格字段是否对齐 | ✅ PASS | 脚本抽取 `Type.Field` 引用：PageSpec 278 处、UI 契约 142 处；除平台端口 `IClipboardService.SetTextAsync`（定义于 `tinypost-client-ui-contract.md:79-91`）、控件 API（`DragDrop.DoDragDrop`、`ToolTipService.ToolTip`、`ToolTip.Tip`）及旧源码引用 `App.tsx` 外全部在 API 文档命中；PageSpec 各页字段表逐项标注 DTO 字段（`:166-175`、`:242-260`、`:281-296`、`:310-316`、`:357-366`）；UI 契约 §3.6 DTO 绑定约定（`:175-189`）；API §5.1 DTO 总表（`:672-716`）覆盖全部引用类型（`RequestDefinition`/`SavedRequest`/`CollectionInfo`/`EnvironmentInfo`/`HistoryEntry`/`AppSettings`/`SendRequestResult`/`RunStepResult`/`ExtractionHit`/`ParsedImport`/`ImportApplyResult` 等）；无臆造字段（PageSpec `§13.3:565`） |
| G1-06 | 状态机定义是否完整（状态/流转/触发条件） | ✅ PASS | PRD §6.1 `RequestExecutionStatus`（`prd-tinypost-client.md:738-749`：pending→sending→completed/failed/cancelled，含进入条件、允许流转、持久化与并发约束）；§6.2 `CollectionRunStatus`（`:753-761`）与 `RunStepStatus`（`:763-775`，含进入条件、流转、终态保留语义）；§6.3 `EnvironmentStatus`（`:777-784`，含全局唯一激活/至少保留一个环境约束）；§6.4 状态与枚举池映射（`:786-797`）；API §4.1.7 状态模型（`tinypost-client-api.md:497-504`）与 §4.2 汇总（`:516-529`）与 PRD 一致；枚举池 `04-business-enum.md:7,13-15` 有定义；PageSpec 状态映射（`:97-105`）一致 |
| G1-07 | 枚举定义是否统一且无冲突（code+label 格式；API 引用的枚举均在枚举池有定义、无重复） | ✅ PASS（附 W-3 建议） | 公共池 `03-common-enums.md:7-10`（HttpMethod/AuthType/BodyMode/FormFieldType）+ 业务池 `04-business-enum.md:7-15`（EnvironmentStatus/ResponseBodyKind/RunEnabledFlag/HistoryStatus/BackupAction/ImportFormat/RequestExecutionStatus/CollectionRunStatus/RunStepStatus）= 13 个，脚本核对重复 0；PRD `§4.4:132-146`、API `§3.4.1:180-194`、PageSpec `§3:91-105` 各 13/13 与池一致，池外引用 0、缺失 0；API §3.4.1 给出 C# 枚举名与持久化/线上值，与池值/标签一致；无内联重定义（API 附录 `A.2:1157-1158,1207`）。池值列格式与 HistoryStatus 备注的非阻断建议见 W-3 |
| G1-08 | 接口路径是否符合规范（/domain/resource/action） | ✅ PASS（HTTP 路径 N/A，按栈规约等价核对） | `core-specs/01-contract.md:5-13` 明确单机桌面工具无后端服务、无 HTTP REST 接口面，并禁止把契约写成 HTTP 路径/JSON 包络；等价规范为 `namespace + I*Service.Method + DTO`（`tinypost-client-api.md:137-149`、装配 `:626-650`）；39 个服务方法 + 2 个端口方法均有规范声明与规格行（脚本缺失 0）；API 附录 `A.1:1111`（M2 等价）、`A.2:1141`（CH3-001~004 等价）已记载等价映射；全文无 `POST /xxx` 接口定义（`core-specs/01-contract.md:11-13` 合规） |
| G1-09 | 设计文档 changelog 是否已填写 | ✅ PASS | `00-architecture/CHANGELOG.md:5-19`（v1.0→v3.0，含 2026-12-19 tinypost-client 变更记录与验证）；BA/AA/FL 更新记录 `business-arch.md:242-249`、`application-arch.md:542-549`、`function-list.md:352-359`（v3.0/2026-12-19）；PRD 更新记录 `prd-tinypost-client.md:1000-1004`（v1.0/2026-12-19）；domain-model 更新记录 `domain-model.md:133-137`（v1.0）；API §6 变更摘要/变更记录 `tinypost-client-api.md:1026-1102`（变更类型词汇表 + 版本号规则 + v1.0 行，`:1094-1098`）；UI 契约变更记录 `tinypost-client-ui-contract.md:395-399`；PageSpec 更新记录 `tinypost-client.md:579-583`。API 文档头日期 2026-12-19 = changelog 最新日期 2026-12-19（GL-001a） |
| G1-10 | 状态索引（{ws.index}）模块状态是否已更新 | ✅ PASS | `INDEX.md:88-100` 模块 `tinypost-client`：requirement/api/interaction 均 `complete`（`:90-93`）；本次门控后更新 `gates.gate1` 为 `status: pass` 并记 WARN/报告路径/待用户确认（`:98`），pipeline 新增 `gate1-tinypost-client` 条目（`:44-48`）；`engine-cli check tinypost --root D:/Project/TinyPost` → `C-10 INDEX.md schema: 2 个 module 条目结构有效`，汇总 `11 pass / 0 warn / 0 fail → 判定: PASS` |
| G1-11 | 跨阶段模型一致性（API 领域对象 ↔ D2 领域模型；PageSpec Action ↔ API 接口） | ✅ PASS（附 W-4 自检措辞建议） | 领域对象：`domain-model.md:69-86` 的 14 项对象（Collection/SavedRequest/AuthConfig/请求要素/ExtractRule/Environment/VariableItem/CookieJar/StoredCookie/TlsConfig/HistoryEntry/AppSettings）与 API `§1.4:51-67` 逐项对应（角色一致：3 聚合根 + 域内实体/值对象 + 子流程 + 过程数据）；聚合根与不变量：`domain-model.md:60-67` ↔ API `§2.1-2.2:84-120`（INV-01~07）；子流程 I/O：`domain-model.md:91-98` ↔ API `§4.3.1-4.3.2:533-559`；过程数据 P1~P7：`domain-model.md:108-118` ↔ API `§4.3.6:596-606`。PageSpec Action ↔ API：脚本核对 PageSpec 与 UI 契约 Action 集合均 47 个（A-01~A-47）且一致、无缺无余；PageSpec 每页 Action 表 47 行合计唯一 47；PageSpec/UI 契约引用的 `I*Service.Method`（33/41 个去重）除 `IClipboardService`（UI 契约 §2.2 定义）外全部在 API 声明；纯函数工具引用 15/16 个去重全部在 API §5.10 命中；错误码引用 48 个去重全部在 §3.4.2 命中；无契约外 Action（PageSpec `§2:33`、`§13.4:577`） |

> 计数：G1-01~G1-11 通过 **11/11**，失败 0。

---

## 2. 设计侧阶段汇总预检 S1~S8（design skill）

| # | 预检项 | 结果 | 证据位置与说明 |
|---|--------|------|----------------|
| S1 | 三文档全局检查通过 | ✅ | BA/AA/FL 均 v3.0（`business-arch.md:5-7`、`application-arch.md:5-7`、`function-list.md:5-7`）；结构完整（第一部分概述→第二部分→第三部分视图树→更新记录）；BA 6 L3/21 L4 ↔ AA 21 子模块 ↔ FL 21 子模块/36 菜单覆盖一致（脚本计数）；`CHANGELOG.md:5-19` 已记 v3.0 验证。非阻断建议见 W-1/W-2/W-5 |
| S2 | PRD 完备性检查通过 | ✅ | `prd-tinypost-client.md:950-976` 三层检查 18/18（G 5/5、T 适用 9/9 + T3 N/A、N 4/4）；本次独立复核见 §4 |
| S3 | 领域模型分离完成 | ✅ | `domain-model.md`：3 聚合根 A1-A4 判定（`:58-67`：Collection/Environment/HistoryEntry）+ 域内实体/值对象（`:69-86`）+ 2 子流程 I/O（`:91-98`）+ 关联领域对象无（`:102-106`）+ 过程数据分类 P1~P7（`:108-118`）；5 类对象已分类、聚合根已确认 |
| S4 | API 文档全局模板合规性检查通过 | ✅ | `tinypost-client-api.md:1106-1122` 机械自检 M1~M5 + 栈适配 M1~M5 全过；`:1124-1208` 逐条核查 CH1~CH5/GL 无 ❌、N/A 均有形态原因；本次独立复核：方法规格行 0 缺失、错误码 73/73 唯一合规、13 枚举 0 缺失 0 重复、27 IPC 映射齐全、必填章节无占位（详见 §5）；自检中 M4 的「D4 尚未生成」留痕见 W-4 |
| S5 | API 文档变更摘要已生成 | ✅ | `tinypost-client-api.md` §6.1 基线 27 IPC → 新服务映射（`:1028-1061`：http 2/db 19/dialog 6=27）、§6.2 新增核心能力（`:1063-1073`）、§6.3 被取代/移除形态（`:1075-1084`）、§6.4 变更类型词汇表/版本号规则/变更记录（`:1086-1098`）、§6.5 被取代旧决策（`:1100-1102`）；UI 契约 §7.2（`:395-399`） |
| S6 | PageSpec 输出校验通过 | ✅ | `tinypost-client.md` §13.1 FX 质量清单按双端栈等价适配（`:521-544`，适用项全 ✅、N/A 均注明原因）、§13.2 双端等价 7 项（`:546-556`）、§13.3 机械自检 12 项（`:558-573`）、§13.4 输出校验 PASS（`:575-577`）；本次独立复核：47/47 Action、10 张分页 Action 表双端列齐、DTO 字段引用全部命中 API、13 枚举来自池 |
| S7 | 跨阶段一致性 | ✅ | 同 G1-11：领域对象/聚合根/子流程/过程数据 ↔ API §1.4/§2/§4.3/§4.3.6 一致；PageSpec Action 47/47 ↔ UI 契约 §4.2 ↔ API 方法与 DTO 可追溯；建议见 W-1/W-4 |
| S8 | 枚举池无冲突 | ✅ | 同 G1-07：池 13 个无重复；PRD/API/PageSpec 引用 13/13 均在池；建议见 W-3 |

判定（design skill）：所有 S1~S8 通过；S1~S6 无未通过项，S7~S8 无阻断项 → 不触发 FAIL/WARN 判定规则；门控建议项另见 §8。

---

## 3. PRD就绪检查

### 3.1 汇总（validation skill Gate 1 模板）

| 层级 | 通过/总数 | 状态 |
|------|----------|------|
| 第一层（G1-G5） | 5/5 | PASS |
| 第二层（T1-T9） | 9/9 适用（T3 N/A，共 10 项） | PASS |
| 第三层（N1-N4） | 4/4 | INFO |

### 3.2 逐项明细与证据

| 层级 | 编号 | 检查项 | 结果 | 证据位置 |
|------|------|--------|------|----------|
| 第一层 | G1 | 业务目标（问题/为谁/价值） | ✅ | `prd-tinypost-client.md:15-31`（解决什么/为谁/业务价值三要素齐备） |
| 第一层 | G2 | 功能范围（做什么/不做什么） | ✅ | `prd-tinypost-client.md:33-66`（§2.1 做什么、§2.2 不做什么、§2.3 双端与数据兼容） |
| 第一层 | G3 | 角色定义 | ✅ | `prd-tinypost-client.md:68-74`（唯一角色 API 调试者，职责与全功能权限；目标平台） |
| 第一层 | G4 | 领域对象 | ✅ | `prd-tinypost-client.md:76-94`；`domain-model.md:69-86`（3 聚合根 + 域内实体 + 值对象 + 子流程 + 过程数据） |
| 第一层 | G5 | 对象关系 | ✅ | `prd-tinypost-client.md:78-128`（对象总览/关系/业务字段/被引用关系）；`domain-model.md:60-106` |
| 第二层 | T1 | 业务字段 | ✅ | `prd-tinypost-client.md:96-128`（§4.2 各对象字段）；`domain-model.md:69-86`（核心业务字段列） |
| 第二层 | T1a | 被引用关系 | ✅ | `prd-tinypost-client.md:120-128`（§4.3 被引用关系表 5 对象） |
| 第二层 | T2 | 状态流转 | ✅ | `prd-tinypost-client.md:734-797`（§6.1-§6.4 三个运行态状态机 + EnvironmentStatus，含进入条件/允许流转/持久化） |
| 第二层 | T3 | 审批规则 | N/A | 单机单用户工具无审批角色与流程（`prd-tinypost-client.md:962`；产品形态见 `prd:50-57`） |
| 第二层 | T4 | 查询筛选条件 | ✅ | `prd-tinypost-client.md:801-809`（§7.1 历史/侧栏/环境/响应/运行面板筛选与排序） |
| 第二层 | T5 | 导出需求 | ✅ | `prd-tinypost-client.md:811-820`（§7.2 响应另存/集合/环境/整库备份/cURL/历史 N/A） |
| 第二层 | T6 | 对接系统 | ✅ | `prd-tinypost-client.md:824-834`（§8.1 目标 HTTP、Postman Collection/Environment、cURL、便携 JSON、SQLite、文件对话框） |
| 第二层 | T7 | 数据映射 | ✅ | `prd-tinypost-client.md:836-845`（§8.2 Postman/cURL/便携/SQLite 映射规则） |
| 第二层 | T8 | 幂等策略 | ✅ | `prd-tinypost-client.md:847-859`（§8.3 导入/重名环境/恢复/删除/排序/重复发送/提取/清空） |
| 第二层 | T9 | 输入输出规格 | ✅ | `prd-tinypost-client.md:148-732`（§5.1-§5.7 每功能按输入/处理/输出/异常路径；工具类主链见 §5.1/§5.2） |
| 第三层 | N1 | 非功能性要求 | ✅ | `prd-tinypost-client.md:891-906`（§10 形态/发布/性能/数据量/超时取消/并发事务/离线/兼容/安全/可达性/可维护性/可靠性） |
| 第三层 | N2 | 异常场景 | ✅ | `prd-tinypost-client.md:908-931`（§11 20 类场景处理表） |
| 第三层 | N3 | 业务规则细节 | ✅ | `prd-tinypost-client.md:861-889`（§9 TP-BR-01~10 验证点 + 规则细节） |
| 第三层 | N4 | 历史需求 | ✅ | `prd-tinypost-client.md:933-938`（§12 历史快照/无审计/兼容追溯/版本演进） |

---

## 4. API文档完整性

### 4.1 汇总（validation skill Gate 1 模板；按 dotnet-core 栈规约适配）

| 章节 | 通过/总数 | N/A（有因） | 状态 |
|------|----------|-------------|------|
| 第1章 模块设计概述 | 12/12 | 0 | PASS |
| 第2章 跨聚合根设计 | 4/4 | 0 | PASS |
| 第3章 应用/基础设施层 | 11/16 | 5（CH3-001~005） | PASS |
| 第4章 聚合根详细设计 | 41/87 | 46（见 §4.2） | PASS |
| 第5章 模块清单汇总 | 3/23 | 20（见 §4.2） | PASS |
| 全局一致性检查 | 16/22 | 6（GL-009~011、GL-029/030/032） | PASS |

> 统计口径：按 `validation/SKILL.md` Gate 1 清单逐条编号计数（CH1 12 条、CH2 4 条、CH3 16 条、CH4 87 条、CH5 23 条、GL 22 条，合计 164 条）。异栈不适用项均按 `core-specs/01-contract.md` 与 `desktop-specs/01-component-mapping.md` 的等价检查替代，并在下方列明原因；无 ❌。

### 4.2 分章要点与不适用项说明

**第1章 模块设计概述（12/12 ✅）**
- CH1-001 业务背景三要素 → `tinypost-client-api.md:20-22`；CH1-002/003 边界做什么/不做什么 → `:24-29`；CH1-004 设计决策 11 条（决策点/选择/理由）→ `:31-45`；CH1-005 混合模式声明（全自管 SELF_MANAGED）→ `:43`、`:330`；CH1-006 领域对象总览含角色 → `:47-67`；CH1-007 子流程表含触发条件与写入对象 → `:531-581`；CH1-008/009 关联领域对象表为空且无服务集成关系对象 → `:612`；CH1-010 上下游/集成关系 → `:69-78`；CH1-011 上下文映射按栈模板列「本方↔对方↔关系↔集成方式」（`core-specs/01-contract.md:21` 要求），无 SQL/代码实现细节 → `:69-78`；CH1-012 数据同步/流向（单机自有持久化、外部 ACL 单向出站/入站）→ `:71-78`。

**第2章 跨聚合根设计（4/4 ✅）**
- CH2-001 聚合根关系图 → `:84-108`；CH2-002 跨聚合根不变量 INV-01~07 → `:110-120`；CH2-003 跨聚合根编排 → `:122-131`；CH2-004 跨聚合一致性按栈等价：无 MQ/领域事件，以串行编排 + 事务化 SQL 保证（`:126-131`、`:610`），理由已写明（单机工具无跨域集成）。

**第3章 应用/基础设施层（11/16 ✅ + 5 N/A）**
- N/A（5，dotnet-core 栈规约 `core-specs/01-contract.md:5-13`：无 HTTP REST 接口面，禁止 HTTP 路径/POST/`Result<T>`）：CH3-001 基础路径、CH3-002 POST、CH3-003 `Result<T>`、CH3-004 三级路径、CH3-005 operList。等价检查：§3.1 接口规范以 namespace + `I*Service.Method` + DTO 声明并给出异步/错误/取消/线程安全约定（`:135-149`）；operList 在单机桌面形态无对应（PageSpec `§2:32` 注明无后端 operList）。
- ✅：CH3-006 权限守卫规则已声明（单用户全功能、无权限分层、无守卫，`:164-172`）；CH3-007 用户类型标注（API 调试者统一豁免，`:146`、`:172`）；CH3-008 依赖方表、CH3-009 被依赖方表（同一表双向列明，`:151-162`）；CH3-010 角色定义、CH3-011 操作权限矩阵、CH3-012 数据权限规则（`:166-171`）；CH3-013 枚举引用清单、CH3-014 来源池标注（`:176-194`，13/13）；CH3-015 错误码定义（73 条全局表 `:196-274`；权限拒绝码 N/A：无权限拒绝分支，`:169`）；CH3-016 配置项（AppSettings 默认值/约束 `:278-285`、业务常量 `:286-300`）。

**第4章 聚合根详细设计（41/87 ✅ + 46 N/A）**
- ✅ 41 项：CH4-001~004（混合模式声明、表结构组合、对象角色、对象关系，`:320-332`、`:426-433`、`:47-67`）；CH4-006 业务字段表（`:334-425`、`:672-716`）；CH4-009~013（枚举化字段与池核对，`:176-194`、`:516-529`）；CH4-018 不变量（`:110-120`、`:497-504`）；CH4-019 领域服务、CH4-020 业务常量（`:506-514`、`:286-300`）；CH4-023/024 状态定义/流转（`:497-529`）；CH4-028/029 子流程清单/I-O 契约、CH4-030 内部状态模型、CH4-031 内部接口、CH4-032 内部领域模型、CH4-033 接口分组（`:531-606`、`:624-1024`）；CH4-037 写操作权限范围（`:172`）；CH4-041/042 服务依赖与引用一致（`:658-670`、`:613-622`）；CH4-043 请求参数表、CH4-044 分页参数（无分页，仅 `limit=50`，`:834`、`:652-654` 各方法表）；CH4-045 响应表、CH4-046 字典 key+value（DTO 强类型 + 枚举池标签，`:672-716`）；CH4-048 options 等价（`ListAsync`/选择池，`:1178`）；CH4-049/050 枚举列出来源池不内联重定义（`:176-194`）；CH4-051~053 业务规则/复用规则/校验规则（`:122-131`、`:286-312`、`:613-622`、各方法表）；CH4-055 错误码格式（`TP_<AREA>_<CODE>`，`:196-274`）；CH4-056 服务方法规格（`:624-1024`）；CH4-058a~c 事务边界等价（每方法「事务边界」列，`:652-1024`，SQLite 单事务：激活互斥/级联/重排/备份恢复/环境增改）；CH4-064 跨接口复用规则（`:613-622`）；CH4-071 仓储契约等价（不暴露 `IRepository`，Storage internal 参数化 SQL，`:611`）。
- N/A 46 项及原因：
  - CH4-005a~005e 审计字段/乐观锁/软删除/业务编码/业务编号（5）——本地单机工具，`TP-BR-10` 物理删除、无审计诉求，且数据兼容强制沿用 v0.2.0 schema（API `§4.1.1-4.1.6`；`tinypost-business-rules.md:23`）；
  - CH4-005f/005g 来源标识/manage_mode（2）——005f 按需（本地工具无外部来源字段）、005g 不需要（全自管，无 `manage_mode`），见 API `§4.1.1:330`、`§4.1.2-4.1.5`；API 附录 A.2 未单列此 2 项（见 W-4 建议）；
  - CH4-007/008 主键命名 `{module}_id` / VARCHAR(32) 禁自增（2）——数据兼容优先沿用 v0.2.0 `id INTEGER PRIMARY KEY AUTOINCREMENT`（API `A.2:1155-1156`，`core-specs/01-contract.md:44-49`）；
  - CH4-014~017 冗余字段 8 组/部门字段/合作方/物料/币种/公司/组织/上游单据冗余/数据溯源（9：CH4-014、015、016a~f、017）——本地工具无组织/伙伴/物料/币种等外部冗余，无外部数据溯源（API `A.2:1159`、`§4.1.1:332` 冗余策略）；
  - CH4-021/022 标签池（2）——无标签体系（API `A.2:1163`、`§4.1.8:513`）；
  - CH4-025~027 审批类状态/驳回撤回/状态历史（3）——无审批、无驳回撤回、无状态历史（API `A.2:1165`、`TP-BR-10`）；
  - CH4-034~036 管理接口/服务接口/workflow-callback（3）——进程内 C# 库无工作流/回调（API `A.2:1171`）；
  - CH4-038~040 动作接口/对应管理接口/独立 HTTP 端点（3）——进程内 API 无动作接口/HTTP 端点（API `A.2:1173`）；
  - CH4-047 operList（1）——单机桌面无 operList（API `A.2:1177`、PageSpec `§2:32`）；
  - CH4-054 写操作权限校验规则（1）——单用户全功能无权限校验（API `A.2:1183`、`§3.3`）；
  - CH4-057 触发来源仅用于审计日志（1）——无审计日志（API `A.2:1186`）；
  - CH4-059a/b MQ 发送（2）——无 MQ（API `A.2:1188`）；
  - CH4-060~062 标签重建/diff/零写入（3）——无标签体系（API `A.2:1189`）；
  - CH4-063 操作日志（1）——本地工具无操作日志诉求（`TP-BR-10`，API `A.2:1190`）；
  - CH4-065~070 枚举定义重列/领域事件/MQ 结构/businessType（6）——无领域事件/MQ；枚举仅引用池（API `A.2:1192`、`§3.4.1`）；
  - CH4-072/073 关联域调用/一一对应（2）——单一业务上下文，无关联域（API `A.2:1194`、`§4.4:612`）。

**第5章 模块清单汇总（3/23 ✅ + 20 N/A）**
- ✅：CH5-001 对外服务清单（`:624-1024`，8 服务接口 + 平台端口 + 纯函数工具）；CH5-004 SQL 清单与 CH5-005 DDL（`:435-495`，新建 DDL + 兼容迁移，与 `src/main/db.ts:62-117` 一致，无新增 DDL）。
- N/A 20 项：CH5-002/003（主数据 options+detail+list / 业务单据 detail+审批回调，2）——非 Web 主数据/单据模块、无审批（API `A.2:1196`）；CH5-006~018（字段 COMMENT/标准字段/主键命名与类型/字符集 utf8mb4+InnoDB/索引/VARCHAR 索引/金额/数量/状态码/布尔类型/扩展表/标签表/附件表/日志表/审批表，18）——SQLite 表结构强制沿用 v0.2.0 schema，无 COMMENT/字符集/InnoDB/扩展表（API `A.2:1198`；列中文说明见 `§4.1.2-4.1.5`）。

**全局一致性检查（16/22 ✅ + 6 N/A）**
- ✅：GL-001a 头日期≥changelog（2026-12-19=2026-12-19，`:3-7` vs `:1094-1098`）；GL-001b 六章齐全非空；GL-002 N/A 项均注明原因（`:1104-1210`）；GL-003 全自管一致；GL-004 领域对象总览与第4章一致（`:47-67` ↔ `:318-529`）；GL-005 子流程一致（`:47-67` ↔ `:531-606`）；GL-006 关联领域对象/调用均为无（`:612`）；GL-007/008 单角色与无消费方（`:164-172`、`:610`）；GL-012 写操作权限规则（单用户全功能声明，`:172`）；GL-021/022/026/027/028 枚举池核对（池 13 个无重复、13/13 有来源池且无池外；池文件为单表无分节，来源标注到文件级，适配通过，`:180-194`）；GL-031 options 等价（`ListAsync`/选择池 `05-select-service-pool.md:5-12`）。
- N/A 6 项：GL-009 三级路径/GL-010 HTTP POST/GL-011 `Result<T>`（3）——dotnet-core 栈无 HTTP 接口面（`core-specs/01-contract.md:11-13`，等价检查见 §3.1）；GL-029 detail AO 含 `withXxx`/GL-030 子表查询开关（2）——无 detail AO/按需加载，Core 一次返回完整快照（PageSpec `§13.1:539`、API `A.2:1208`）；GL-032 dict/batch 禁止独立端点（1）——无 HTTP 字典端点，进程内 C# 枚举与枚举池替代（PageSpec `§3:89`）。

---

## 5. 前后端契约一致性（CT 系列）

> 异栈说明：本模块无 HTTP 后端前端分离；「前后端」等价为「共享核心库 `TinyPost.Core` 契约（D3）↔ 双端页面 PageSpec（D4）+ UI 调用契约（D3 配套）」。核对以 `tinypost-client-api.md` v1.0 为唯一契约源、`tinypost-client-ui-contract.md` v1.0 §4 为 Action 映射矩阵。

| 编号 | 检查项 | 状态 | 证据 / 适配说明 |
|------|--------|------|----------------|
| CT-001 | API 路径与 PageSpec 中的 Action 路径对齐 | PASS | 无 HTTP 路径；等价核对：PageSpec 与 UI 契约 Action 集合均 47 个（A-01~A-47）且完全一致（脚本 0 missing / 0 extra）；PageSpec 每页 Action 表 47 行对应唯一 47；所引用的 `I*Service.Method` 在 API 声明（PageSpec 33 个、UI 契约 41 个去重引用；`IClipboardService` 定义在 UI 契约 `:79-91`，其余均在 API `§5`） |
| CT-002 | 请求/响应字段与页面字段对应 | PASS | 脚本抽取 `Type.Field` 引用 PageSpec 278 处、UI 契约 142 处，除平台端口/控件 API/旧源码路径外全部在 API 文档命中；API `§5.1:672-716` DTO 总表覆盖全部页面绑定类型；PageSpec 字段表逐项标注 DTO 字段（`:166-175`、`:242-260`、`:281-296`、`:310-316`、`:357-366`）；无臆造字段 |
| CT-003 | 枚举值在前后端一致 | PASS | 13 枚举池（`03-common-enums.md:7-10` + `04-business-enum.md:7-15`）↔ PRD `§4.4:132-146` ↔ API `§3.4.1:180-194` ↔ PageSpec `§3:91-105` 逐名核对一致，0 缺失/0 重复（脚本）；C# 枚举名与持久化/线上值与池 label 对应（非阻断表述建议见 W-3） |
| CT-004 | Action 表中所有 Action 在 API 文档中有对应接口 | PASS | 47/47 Action 均有 Core 服务方法/纯函数工具/平台端口或已加载 DTO 绑定（UI 契约 `§4.2:238-286`、`§4.3:288-348`；PageSpec `§2:37-85` 及各页 Action 表）；A-09/A-30/A-33/A-43 为已加载 DTO 绑定（无新服务调用，来源 A-01/A-21/A-29/A-42），A-17/A-18/A-19/A-32/A-38 为草稿态（保存随 A-10/A-16/A-35）；自检措辞差异见 W-4 |
| CT-005 | 列表页列字段来源于 API 的 ListVO | PASS | 等价：集合/请求项/历史/运行步骤列表行字段来源 `CollectionInfo`/`SavedRequest`/`HistoryEntry`/`RunStepResult`（PageSpec `:194-195`、`:225-226`、`:313-315`），字段全部在 API `§5.1` 定义（`CollectionInfo:691`、`SavedRequest:690`、`HistoryEntry:693`、`RunStepResult:708`）；侧栏搜索字段来源同名 DTO（`:192`、`:225`） |
| CT-006 | 表单页字段来源于 API 的 SaveAO | PASS | 等价：请求编辑器→`RequestDefinition`/`SaveRequestInput`（API `:689`、`:704`；PageSpec `:242-260`）；环境编辑器→`SaveEnvironmentInput`/`EnvironmentInfo`/`TlsConfig`/`CookieJar`/`StoredCookie`（API `:685`、`:692`、`:705`；PageSpec `:357-366`）；响应搜索/手动提取/导入 cURL 等字段均在 API DTO/工具入参定义（PageSpec `:285-287`、`:417-418`、`:393-395`） |
| CT-007 | 字典 Key 与后端枚举类对应 | PASS | 无 dict 端点（等价：进程内枚举/选择池）；PageSpec `§3:91-105` 的 13 个字典 key 与 API `§3.4.1` C# 枚举名一一对应（HttpMethod/AuthType/BodyMode/FormFieldType/EnvironmentStatus/ResponseBodyKind/RunEnabledFlag/HistoryStatus/BackupAction/ImportFormat/RequestExecutionStatus/CollectionRunStatus/RunStepStatus）；选择器数据源见 `05-select-service-pool.md:5-12` |
| CT-008 | 分步表单时 API 含 generate-id 和 save-{business} 接口 | N/A | 本产品无分步表单/无审批/无 step_complete_status（PageSpec `§12 #5:501`、`§13.1:536` FX-065~086 N/A；PRD 功能形态为单窗口工具） |

---

## 6. 本次实测命令与输出（可复现检查）

> 以下均为本次检查会话内实际执行（Node 一次性抽取脚本以 `node <<'NODE' … NODE` 方式运行；仓库内未新增脚本文件）。

| 检查 | 命令/方法 | 输出摘要 |
|------|-----------|----------|
| Action 一致性 | Node 脚本抽取 `A-\d{2}` 集合（PageSpec vs `tinypost-client-ui-contract.md`） | PageSpec 47、UI 契约 47；`missing in PageSpec: []`、`extra in PageSpec: []`、`action rows found: 47 missing rows: none` |
| 分页 Action 表双端列 | Node 扫描所有 `\| Action \|` 表头及表体 | 11 个表头（1 个 §2 汇总 + 10 个分页 Action 表）；10 个分页表均含 `WinUI 3 触发控件` 与 `Avalonia 触发控件` 列；表体 47 行、每行 8 列、`badCellCount: 0`；47 行合计唯一 47 |
| DTO 字段引用 | Node 正则抽取 `` `Type.Field` ``（PageSpec / UI 契约）并在 API 文本核对 | PageSpec 278 处、UI 契约 142 处；未命中仅 `IClipboardService.SetTextAsync`（UI 契约 `:79-91` 定义）、`DragDrop.DoDragDrop`、`ToolTipService.ToolTip`、`ToolTip.Tip`、`App.tsx`（控件 API/旧源码引用），API 字段引用 0 缺失 |
| 服务接口方法引用 | Node 抽取 `I*Service.Method` 并核对 API 接口声明块 | PageSpec 33 个、UI 契约 41 个去重；除 `IClipboardService`（UI 契约 §2.2）外无缺失 |
| 纯函数工具引用 | Node 抽取 19 个工具类 `Class.Method` 并核对 API §5.10 | PageSpec 15 个、UI 契约 16 个去重，`missing: none` |
| 接口方法与规格行 | Node 解析 `public interface` 声明并核对 API 文本 | `IHttpService 3, IRequestExecutionService 3, IEnvironmentService 9, ICollectionService 9, ICollectionRunService 1, IHistoryService 3, ISettingsService 2, IImportExportService 9, IFileDialogService 2`；`methods missing from API tables: none` |
| 错误码 | Node 抽取 §3.4.2 `TP_...` 与引用码 | `error codes defined: 73 unique: 73 dups: none`；`format anomalies: none`；`error rows: 73 bad: none`；UI 契约/PageSpec 引用 48 个去重全部命中（`not in API error table: none`） |
| 枚举池 | Node 抽取池枚举名并与 PRD/API/PageSpec 对照 | 池 13 个（公共 4 + 业务 9）`duplicates: none`；API/PRD/PageSpec 各 13 个，`missing from pool: none`、`pool not in API: none` |
| IPC 映射 | Node 统计 §6.1 映射行 | `{ http: 2, db: 19, dialog: 6 } total 27` |
| BA/AA/FL 覆盖 | Node 计数 BA `######` L4、AA `#####` 子模块、FL `######` 子模块与菜单表行 | BA L4 21；AA 子模块 21；FL 子模块 21；FL 菜单 36 |
| 占位符扫描 | `grep -rnE '\{按需填写\}\|TODO\|TBD\|FIXME\|待填写\|待补充\|占位符\|\{占位\}\|XXX' 00-architecture 02-detailed 01-solution` | 唯一实质命中 `00-architecture/function-list.md:350:{按需填写}`（FL 可选附录，模板允许，见 W-2）；其余为文档说明文字（API `:198` `{0}` 模板、`:1113` 自检文字，PRD `:905` 无 TODO 表述，PageSpec `:571,:577` 自检结论）；D1-D4 必填章节无未替换占位 |
| 文档日期/变更记录 | Node 读取 9 个文档头与更新记录 | 全部含 `2026-12-19`；API 头日期 `2026-12-19` = changelog 最新 `2026-12-19`；各文档版本 v3.0/v1.0 与更新记录一致 |
| 基线数据兼容抽查 | 对照 `src/main/db.ts:62-117`、`src/shared/portable.ts:17-55`、`src/shared/contentType.ts:1-48` 与 API §4.1/§4.3.5/§5.10 | 5 表列名/类型/默认值/迁移补列一致；便携 JSON 三类结构 `PORTABLE_VERSION=1` 一致；文本 Content-Type 判定与扩展名映射、二进制历史占位一致 |
| 索引/契约校验 | `node <engine>/cli/bin/engine-cli.js check tinypost --root D:/Project/TinyPost`（更新 INDEX 后执行） | `C-10 INDEX.md schema: 2 个 module 条目结构有效`；汇总 `11 pass / 0 warn / 0 fail → 判定: PASS` |
| 说明 | `engine-cli doccenter` 未在本次运行（D1 CHANGELOG 已记 2026-12-19 生成；`profiles/tinypost/doc-center.json` 存在且 `_generated.generatedAt=2026-12-19T07:15:45.475Z`）；本次 Gate 1 为静态文档核对，不执行代码构建/测试 | — |

---

## 7. 不通过项

无。G1-01~G1-11 均无实质缺失、无必填章节占位符残留、无契约不对齐项；无 FAIL/CRITICAL 阻断项。

---

## 8. 建议项（WARN，非阻塞）

| # | 位置 | 问题 | 建议 | 影响判定 |
|---|------|------|------|----------|
| W-1 | `00-architecture/function-list.md:57-269`（FL 36 菜单）；`02-detailed/prd/prd-tinypost-client.md:996`（§13.4 #2）；`02-detailed/api/tinypost-client-ui-contract.md:246,252,263,264,266,280`；`tinypost-client.md` A-07/A-13/A-24/A-25/A-27/A-41 | D1 FL v3.0 未回填 PRD/D4 已覆盖的基线已实现能力菜单（导出集合、导出环境、复制请求项、响应搜索、手动提取到变量、复制 cURL；Postman Environment 导入未单列）。PRD §13.4 #2 已登记为待复核默认（「如需对齐请 D4 阶段补 PageSpec 或回溯 FL」），D4 以「扩展」Action 补齐；功能无缺失，但 FL 作为 D1 功能追溯源与 D2/D4 存在追溯缺口。脚本核对：47 Action 中 A-01/A-09 为系统/加载动作，其余 6 个能力 Action 未在 FL §4.1 映射中出现 | FL 走一次增量更新补齐对应菜单（或明确记录 PRD §13.4 #2「D4 补 PageSpec」选择为已确认留痕），使 AA/FL↔PRD↔D4 双向可追溯 | 非阻塞；建议，不影响 G1-01 通过 |
| W-2 | `00-architecture/function-list.md:350` | FL 附录为 `{按需填写}`（模板占位残留）。按 `d1-architecture.md:15,303,386`：🔓 可裁剪章节生成时填 `{按需填写}`、校验仅查 🔒 必填章节，FL Step 4 格式合规只要求 第一部分→第二部分→第三部分→更新记录，故此占位不构成必填章节占位缺陷 | 将附录改为「无」或补充内容，消除模板残留，避免后续机械扫描误报 | 非阻塞；建议 |
| W-3 | `01-solution/common-spec/04-business-enum.md:10`；`tinypost-client.md:100`；`prd-tinypost-client.md:567-568,886,987,995`；`tinypost-client-api.md:191,345,359,527,881-886,906` | 枚举池 `HistoryStatus` 标签/备注仍为基线口径「失败(网络异常)」「null=网络失败」，与 PRD/API 已澄清口径（仅收到 HTTP 响应写历史，网络失败不写历史；`status=null` 仅兼容旧库/导入数据）不一致；PageSpec §3 沿用了「失败(网络异常)」；池值列格式混排（纯中文 label / 线上 code / code(label)）；`ImportFormat.Curl` 在 §3.4.1 有定义但无 `ParsedImport` 载体（cURL 走 `CurlParser.Parse` 返回 `ParsedCurl`，不经 `ParseImportJsonAsync`） | 修正池 HistoryStatus 标签/备注（如「失败（旧库/导入 null）」）并同步 PageSpec §3；将池值列统一为 code+label（或明示 C# 枚举名↔持久化值↔显示 label 三列）；为 `ImportFormat.Curl` 补承载字段或注明仅作格式标识 | 非阻塞；枚举存在性/无重复/引用一致性均通过，仅表述与格式建议 |
| W-4 | `tinypost-client-api.md:1121`（附录A 栈 M4）、`:1153`（CH4-005a~e）；`tinypost-client-ui-contract.md:388,393`；`tinypost-client-ui-contract.md:248,269,272,282` | D3 自检留痕为 D4 生成前口径：API 附录 A.2 栈 M4 仍写「D4 PageSpec 尚未生成……待 D4 复核」，UI 契约 §7.1 同写「待 D4 生成后逐项复核」；UI 契约 §7.1「每个 Action 有 Core 服务方法/工具或平台端口调用」与 §4.2 中 A-09/A-30/A-33/A-43 的「无（新）服务调用（使用已加载 DTO）」表述不一致；API 附录 A.2 仅列 CH4-005a~e，未单列 CH4-005f/005g（正文 §4.1.1/§4.1.2 已覆盖无 manage_mode/无来源字段） | Gate 1 结论落档后把 M4/UI 契约 §7.1 的「待 D4」改为「D4 已生成，47/47 对齐复核通过」；自检表述区分「服务方法/工具调用 / 已加载 DTO 绑定 / 草稿态」；附录 A.2 补 CH4-005f/005g 两行 N/A 说明 | 非阻塞；本次 Gate 1 已独立完成 47/47 映射复核 |
| W-5 | `application-arch.md:337,445`；`function-list.md:269,345`；`prd-tinypost-client.md:721,988,997`；`tinypost-client-ui-contract.md:95-97`；`tinypost-client.md:172-175` | 主题措辞跨文档不一致：AA D-01 / FL 菜单把「明暗主题（跟随系统）」列为应用设置，FL 视图树 `:345` 又未列主题；PRD 明确「明暗主题无持久设置项，始终跟随系统」，UI 契约/PageSpec 顶栏无主题控件（仅平台壳跟随系统） | 统一 AA D-01 与 FL 第二部分/视图树措辞为「明暗主题随系统（无独立设置项，平台壳实现）」，使 AA/FL ↔ PRD ↔ D4 口径一致 | 非阻塞；建议 |

---

## 9. 待用户确认（设计侧默认取值，不阻塞）

- AA「待复核（D1 默认取值）」4 项：`application-arch.md:531-540`（Windows 分发形态、Linux 分发形态、麒麟 arm64 渲染后端、P-05/P-06 拆分）。
- PRD「待复核（D2 默认口径）」4 项：`prd-tinypost-client.md:991-998`（历史写入语义、基线已实现能力覆盖、明暗主题、请求级 TLS 覆盖）。
- PageSpec「待复核（交互确认默认取值）」16 项：`tinypost-client.md:491-517`（7 项交互确认 + 上游继承项 8~16）。
- Gate 1 判定为 WARN：按 `engine-rules.md:58`「WARN → 列出建议项，用户确认后继续（确认记录写入报告）」，请确认 §8 建议项后进入代码阶段；确认结果可回填本报告。

---

## 10. 总结

**判定**：WARN

- 引擎检查项 G1-01~G1-11：通过 11/11（失败 0）；无实质缺失、无必填章节占位符残留、无契约不对齐。
- 设计侧阶段汇总预检 S1~S8：通过 8/8。
- PRD 就绪：第一层 5/5、第二层 9/9 适用（T3 N/A）、第三层 4/4 INFO。
- API 文档完整性（按 dotnet-core 栈替换）：适用项 87/87 通过；77 项 N/A 均按栈规约/产品形态注明原因；无 ❌。
- 前后端契约一致性（等价 Core ↔ 双端 PageSpec）：CT-001~CT-007 通过 7/7；CT-008 N/A（无分步表单）。
- 建议项：5 项（W-1~W-5），非阻塞；不通过项：0。
- 状态索引：`INDEX.md:98` `gates.gate1` 已更新为 `status: pass`（note 记 WARN 与报告路径；`INDEX.md` schema 的 gates 状态枚举为 `todo|pending|pass|fail`，见 `engine/01-pipeline-definition.md:68-78`，WARN 不阻塞故记 pass 并在 note/本报告标注）；pipeline 新增 `gate1-tinypost-client`（`INDEX.md:44-48`）；`engine-cli check tinypost` 验证 INDEX 有效（11 pass/0 warn/0 fail）。
- 结论：可进入代码阶段（记 WARN 附 5 项建议，待用户确认后继续；确认记录写入本报告）。
