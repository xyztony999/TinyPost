---
name: core-specs
description: .NET 共享核心栈规约：D3 契约模板、工程架构、代码模板与编码约束（随栈激活挂载）
---

> 📎 全文级参考示例声明（参考实现）：本文中的项目路径、文件名与标识符仅为参考示例，执行以项目实际与激活 profile 槽位为准。

# .NET 共享核心栈 — 规约索引

> **层级**：L2 技术栈 profile skills，随栈激活挂载。

## 分册索引

| 分册 | 用途 | 使用时机 |
|------|------|---------|
| [01-contract.md](01-contract.md) | D3 契约设计模板与必填契约面（C# 进程内 API，非 HTTP REST） | D3 设计阶段（`{stack.api_spec}` 槽位）与代码前对照 |
| [02-architecture.md](02-architecture.md) | 解决方案/项目布局、命名空间、依赖方向、线程与数据路径 | D1 架构与 B02 工程骨架 |
| [03-code-templates.md](03-code-templates.md) | csproj / xUnit / JSON / SQLite 事务 / HTTP 模板 | B02-B06 编码 |
| [04-coding-constraints.md](04-coding-constraints.md) | 编码纪律与三平台约束 | 编码与自检 |

## 使用时机

- D3 设计：design skill 通过 `{stack.api_spec}` 读取 `01-contract.md`，按其中章节模板与必填契约面产出契约文档。
- 代码生成：`agents/backend-orchestrator.md` 在 B01 读全部四册；实现时以 `01-contract.md` 为准。
- 门控：Gate 1 以 `01-contract.md` 的契约自检表作为前后端一致性检查的等价规约；Gate 2 以 `rules/backend-rules.md` 为等价规则集。
