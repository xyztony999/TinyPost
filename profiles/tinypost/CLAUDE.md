# TinyPost 业务知识注入

> 本文件由 `/profile use tinypost` 挂载到根 CLAUDE.md「Profile 绑定」区。

## 一句话定位

轻量本地 API 客户端：不上云、可内网离线使用，数据存本机 SQLite，面向 Windows x64、银河麒麟桌面 V10 SP3（arm64）与通用 Linux x64 三平台（行为等价，TP-BR-03）。

## 技术栈事实

- Windows 客户端 WinUI 3（Windows App SDK 1.8，C#/.NET 8，win-x64，非打包自包含）；Linux 客户端 Avalonia UI 11（C#/.NET 8，麒麟 V10 SP3 arm64 / 通用 Linux x64，Skia 渲染，自包含发布 + .deb/.rpm）
- 共享核心库 `TinyPost.Core`（net8.0：Microsoft.Data.Sqlite + HttpClient/SocketsHttpHandler + System.Text.Json；变量渲染/JSONPath/Cookie/导入导出/便携备份/集合运行）；共享表现层 `TinyPost.App.Shared`（MVVM）
- 无后端服务、无云同步——「API」指被调试的目标系统，应用自身的接口面是 `TinyPost.Core` 公开 C# 服务接口（`I*Service` + DTO，D3 契约）
- 数据兼容：直读 v0.2.0 SQLite 5 表 schema（`tinypost.db`）与便携备份 JSON 格式，双端备份/恢复互通
- 旧 Electron 客户端（`tinypost` 模块 v0.2.0）已退役，源码与构建配置已从仓库移除；兼容口径以 v0.2.0 设计档案与数据兼容项为准

## 知识库入口

- 业务概念与模块清单：knowledge/business-concepts/index.md
- 设计决策（含理由）：knowledge/design-decisions/index.md
- 核心服务池：knowledge/service-pool/index.md
- 架构分层选择：knowledge/architecture-choices/index.md

## 槽位速查

| 槽位 | 值 |
|------|-----|
| {ws.architecture} | profiles/tinypost/workspace/00-architecture |
| {ws.prd} | profiles/tinypost/workspace/02-detailed/prd |
| {ws.api} | profiles/tinypost/workspace/02-detailed/api |
| {ws.interaction} | profiles/tinypost/workspace/02-detailed/interaction |
| {ws.reports} | profiles/tinypost/workspace/05-reports |
| {ws.index} | profiles/tinypost/workspace/INDEX.md |
| {conv.enum_pool} | profiles/tinypost/workspace/01-solution/common-spec/04-business-enum.md |
| {conv.common_enums} | profiles/tinypost/workspace/01-solution/common-spec/03-common-enums.md |
| {conv.select_pool} | profiles/tinypost/workspace/01-solution/common-spec/05-select-service-pool.md |
