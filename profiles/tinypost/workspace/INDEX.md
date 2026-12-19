---
# TinyPost 工作区状态索引（{ws.index}；schema：引擎 01-pipeline-definition.md §4）
pipeline:
  - id: d0-clarification
    title: "D0 需求澄清报告"
    path: "00-architecture/D0-clarification.md"
    status: complete
    note: "代码库 v0.2.0 逆向建档，7 项澄清全部闭合"
  - id: d0-clarification-tinypost-client
    title: "D0 需求澄清报告（tinypost-client）"
    path: "00-architecture/D0-clarification-tinypost-client.md"
    status: complete
    note: "2026-12-19 8 项澄清确认：WinUI 3 + Avalonia 双端、共享 .NET 核心库、三平台等价、旧库直读"
  - id: d1-architecture
    title: "D1 架构三文档（BA/AA/FL）"
    path: "00-architecture/"
    status: complete
    note: "v3.0（2026-12-19 tinypost-client 变更管理：双端拆分平台支撑域改述 + P-05/P-06；Step3/4 全过）"
  - id: d2-prd
    title: "D2 PRD 与领域模型"
    path: "02-detailed/prd/"
    status: complete
    note: "v1.2（2026-11-11 随 D1 v2.0 同步模块口径；聚合结构不变）"
  - id: d3-api
    title: "D3 IPC 契约设计"
    path: "02-detailed/api/"
    status: complete
    note: "v1.1（复核修复：返回类型/排序/meta 契约对齐实现；INV 由代码落地）"
  - id: d4-interaction
    title: "D4 交互 PageSpec"
    path: "02-detailed/interaction/"
    status: complete
    note: "v1.1 as-built（虚构 UI 改实装描述；21 Action/26 通道重计）"
  - id: design-review
    title: "设计产物复核报告（27 项确证）"
    path: "05-reports/design-review-2026-10-27.md"
    status: complete
    note: "high9/med12/low6 全部 verified 并处置（代码8+文档19）"
  - id: gate1
    title: "Gate 1 设计门控报告 v1.1"
    path: "05-reports/gate1-tinypost-2026-10-27-v2.md"
    status: complete
    note: "PASS 附 W-1；用户已确认（2026-10-27），Gate 2 随之通过"
  - id: gate1-tinypost-client
    title: "Gate 1 设计门控报告（tinypost-client）"
    path: "05-reports/gate1-tinypost-client-2026-12-19.md"
    status: complete
    note: "WARN：G1-01~G1-11 全过，附 5 项非阻塞建议（2026-12-19）"
  - id: gate2
    title: "Gate 2 代码→交付门控报告"
    path: "05-reports/gate2-tinypost-2026-10-27.md"
    status: complete
    note: "PASS 附 3 项披露（E2E/coverage/lint 未配置）"
  - id: gate2-tinypost-client
    title: "Gate 2 代码→交付门控报告（tinypost-client）"
    path: "05-reports/gate2-tinypost-client-2026-12-19.md"
    status: complete
    note: "WARN：CRITICAL 全过，附 5 项非阻塞建议（2026-12-19）"
  - id: e2e-release-tinypost-client
    title: "Windows E2E 与发布产物复核（tinypost-client）"
    path: "05-reports/e2e-tinypost-client-2026-12-19.md"
    status: complete
    note: "Windows E2E 与 setup 安装/卸载通过；发布产物：win setup exe+便携 zip、Linux deb+rpm；UI 走查修复 5 项（2026-12-19）"

reference:
  - title: "业务概念与模块清单"
    path: "../knowledge/business-concepts/index.md"
  - title: "设计决策"
    path: "../knowledge/design-decisions/index.md"
  - title: "核心服务池"
    path: "../knowledge/service-pool/index.md"
  - title: "架构分层选择"
    path: "../knowledge/architecture-choices/index.md"
  - title: "公共枚举"
    path: "01-solution/common-spec/03-common-enums.md"
  - title: "业务枚举池"
    path: "01-solution/common-spec/04-business-enum.md"
  - title: "选择服务池"
    path: "01-solution/common-spec/05-select-service-pool.md"
  - title: "交叉核对脚本（可复现证据）"
    path: "05-reports/verify-crosscheck.mjs"

modules:
  # tinypost：v0.2.0 Electron 基线，已退役（2026-12-19 由 tinypost-client 双端拆分取代）
  - name: tinypost
    domain: core
    stages:
      requirement: { status: complete, note: "D0-D2（2026-11-11 领域重划分：BA/AA/FL v2.0、PRD/领域模型 v1.2、枚举池/知识库同步）" }
      api: { status: complete, note: "D3 v1.1：27 通道契约与实现对齐" }
      interaction: { status: complete, note: "D4 v1.1 as-built" }
      backend: { status: complete, note: "主进程修复完成：事务化×2/守卫/校验/cancel 语义（2026-10-27）；本项目无独立后端服务" }
      frontend: { status: complete, note: "渲染层修复完成：二次确认×2/insecure 警示条（2026-10-27）；增量 UI 形态待用户决断（Gate1 W-1）" }
      validation: { status: complete, note: "Gate 2 PASS（2026-10-27：TP-BR 全过+对齐全过；E2E/coverage 未配置为披露）" }
    gates:
      gate1: { status: pass, note: "v1.1 重判 PASS；用户已确认（2026-10-27）" }
      gate2: { status: pass, note: "PASS（2026-10-27，附 3 项披露：E2E/coverage/lint 未配置）" }

  - name: tinypost-client
    domain: core
    stages:
      requirement: { status: complete, note: "D0-D2 完成（2026-12-19）：PRD/领域模型 v1.0 通过 G/T/N 检查；3 聚合根 + 2 子流程 + 3 运行态枚举" }
      api: { status: complete, note: "D3 完成（2026-12-19）：tinypost-client-api/ui-contract v1.0，39 方法 + 73 错误码 + M1~M5/逐条核查全过" }
      interaction: { status: complete, note: "D4 完成（2026-12-19）：tinypost-client PageSpec v1.0（P-01~P-05，47 Action 对齐契约，双端映射，FX/输出校验通过）" }
      backend: { status: complete, note: "2026-12-19 TinyPost.Core：8 服务+19 工具+5 表兼容迁移/便携备份；xUnit 112 用例门禁绿（含 TINYPOST_DATA_DIR 覆盖测试）；偏差：备份导入 id 取末项、便携非七值方法拒绝" }
      frontend: { status: complete, note: "2026-12-19 双端 WinUI 3/Avalonia：P-01~P-05、47 Action 双端齐全；构建门禁绿（含 27 测试）；Windows E2E/截图走查通过（e2e 复核报告）" }
      validation: { status: complete, note: "Gate 2 WARN（2026-12-19）：Core 112 测试+Clients 27 测试绿、双端构建绿；CORE/UI/TP-BR/GR 全过；E2E/发布复核见 e2e 报告" }
    gates:
      gate1: { status: pass, note: "WARN：G1-01~G1-11 全过，附 5 项非阻塞建议（2026-12-19）；报告 05-reports/gate1-tinypost-client-2026-12-19.md；待用户确认" }
      gate2: { status: pass, note: "WARN：CRITICAL 全过，附 5 项非阻塞建议（2026-12-19）；报告 05-reports/gate2-tinypost-client-2026-12-19.md；待用户确认" }
