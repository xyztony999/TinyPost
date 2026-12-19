# 架构文档变更日志（00-architecture）

> 记录 BA / AA / FL 三文档的迭代变更摘要；详细版本记录见各文档「更新记录」。

| 日期 | 版本 | 文档 | 变更摘要 |
|------|------|------|---------|
| 2026-10-27 | v1.0 | BA / AA / FL | 初始生成：代码库 v0.2.0 逆向建档（D0 澄清报告驱动） |
| 2026-10-27 | v1.1 | BA / AA / FL | 复核修复：附录 A 与 AA 调用关系双向同步、术语与功能说明补齐 |
| 2026-11-11 | v2.0 | BA / AA / FL | 领域重划分：三段式 L2 骨架；会话保持并入 S-02（环境与执行上下文），S-03 废弃；历史记录移入调试资产 |
| 2026-12-19 | v3.0 | BA / AA / FL | 变更管理（入口 AA，模块 `tinypost-client`）：Electron 单体拆分为 WinUI 3（Windows x64）+ Avalonia UI 11（麒麟 V10 SP3 arm64 / 通用 Linux x64）双端原生客户端，共享 .NET 核心库 `TinyPost.Core` 与共享表现层 `TinyPost.App.Shared`；平台支撑域 P-01~P-04 按新实现形态重述并新增 P-05 共享核心库、P-06 共享表现层；业务功能模块（C-01、C-02、S-01、S-02、S-04、S-05、D-01，共 21 个子模块）语义与菜单不变；三平台行为等价（TP-BR-03）；数据兼容 v0.2.0 SQLite 5 表 schema 与便携备份格式；原 `tinypost` v0.2.0 基线退役 |

## 2026-12-19 变更记录（tinypost-client）

- **变更入口**：AA（应用架构）→ 向下级联 FL；向上校验 BA 范围通过（不涉及新增业务域/L3/L4，平台支撑域不参与 BA 映射）。
- **BA v3.0**：业务语义与 L2/L3/L4、附录 A/B 不变；1.1 背景与 1.4 范围补充三平台覆盖（Windows x64、银河麒麟桌面 V10 SP3 arm64、通用 Linux x64）。
- **AA v3.0**：业务功能模块与调用关系不变；平台支撑域重述（P-01 本地存储引擎 → Microsoft.Data.Sqlite；P-02 HTTP 传输引擎 → .NET HttpClient/SocketsHttpHandler；P-03 系统对话框服务 → 双端注入式文件对话框；P-04 应用外壳 → WinUI 3 / Avalonia 11 双端壳体与三平台打包）；新增 P-05 共享核心库（TinyPost.Core）与 P-06 共享表现层（TinyPost.App.Shared）；新增附录「技术实现约定（tinypost-client）」与「待复核（D1 默认取值）」。
- **FL v3.0**：菜单与功能点不变，双端共用同一清单；请求体编辑去除 CodeMirror 表述；补充三平台覆盖说明。
- **被取代的旧决策**：D-01（Electron 32）、D-02（sql.js WASM）、D-03（Vite 5 + wasm-node）、D-04（主进程 Node http/https）、D-06（contextBridge IPC）、D-07（Electron 麒麟 `--no-sandbox` 启动器）；知识库 design-decisions / architecture-choices / service-pool / business-concepts 与业务知识注入同步更新。
- **验证**：D1 Step 3 逐级验证与 Step 4 全局检查通过（不合规项 0）；`engine-cli doccenter` 再生成 `profiles/tinypost/doc-center.json`。
