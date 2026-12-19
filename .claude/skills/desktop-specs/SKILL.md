---
name: desktop-specs
description: .NET 双端桌面栈规约：PageSpec 组件映射、工程模板与 UI 约定（随栈激活挂载）
---

> 📎 全文级参考示例声明（参考实现）：本文中的项目路径、文件名与标识符仅为参考示例，执行以项目实际与激活 profile 槽位为准。

# .NET 双端桌面栈 — 规约索引

> **层级**：L2 技术栈 profile skills，随栈激活挂载。

## 分册索引

| 分册 | 用途 | 使用时机 |
|------|------|---------|
| [01-component-mapping.md](01-component-mapping.md) | PageSpec 概念到 WinUI 3 / Avalonia 控件的双端映射与 PageSpec 双端写法 | D4 交互设计（`{stack.specs}` 槽位）与 F01/F04/F05 |
| [02-code-templates.md](02-code-templates.md) | 解决方案/项目模板、WinUI 3 与 Avalonia 配置、表现层模式、发布命令 | F02-F05 编码 |
| [03-ui-conventions.md](03-ui-conventions.md) | 墨水与纸设计令牌、字体/布局/快捷键/可达性/离线纪律 | D4、F04、F05、F07 |

## 使用时机

- D4 交互设计：design skill 通过 `{stack.specs}` 读取 `SKILL.md` 与 `01-component-mapping.md`，按双端映射写出 PageSpec（同一套交互同时标注 WinUI 3 与 Avalonia 组件）。
- 代码生成：`agents/frontend-orchestrator.md` 在 F01 读全部三册；按 PageSpec 与 D3 契约实现双端。
- 门控：Gate 1 以组件映射与双端 PageSpec 完整性作等价检查；Gate 2 以 `rules/desktop-frontend-rules.md` 为等价规则集。
