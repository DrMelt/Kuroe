# Kuroe.Host.Ability.Tool.Parameters.Shared

工具参数的标准化值形态与构造：文本、文本列表、布尔开关、JSON 类型与完整 schema，按形态创建参数声明。

## 职责

- 值形态：每种形态负责 schema、实参取值、出现判断与默认值。
- 参数构造：`ToolParameterFactory` 按值形态与使用规则创建 `ToolParameter`，布尔开关不能必填。
- 能力实现：文本与布尔形态实现参数契约的读取与默认值能力，供路径绑定、命令模板与参数展示复用。
- schema 角色：JSON 类型与完整 schema 形态使用 `ToolParameterSchema`，输入 schema 由参数契约的 `ToolInputSchema` 按声明拼装。

## 边界外

- 不含参数契约、调用校验与路径规则。
- 不含具体工具实现。
- 不含工具载体与调用上下文。