# Kuroe.Host.Ability.Tool.Implementation.ToolSchema

工具返回 schema 查询：按当前执行可用工具返回指定工具的返回 JSON Schema，路径与模型调用名都可查询。

## 职责

- 工具返回 schema 查询：按本轮工具面内可用定义查询指定工具的返回 JSON Schema，路径与模型调用名都可匹配，返回规范完整路径与返回 schema。
- schema 查询工具源：按本轮工具面的可用定义创建函数。

## 边界外

- 不含工具函数契约与 schema 角色类型。
- 不含执行上下文与工具源创建。
- 不含宿主装配与工具面附加路径声明。
