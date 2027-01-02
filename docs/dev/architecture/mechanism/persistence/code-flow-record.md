# 代码流程片段

代码流程片段由 `Kuroe.CodeFlow.Persistence` 编解码，定义与状态分别保存实现标识及流程自有的字符串映射。

`Definition` 由 `Implementation` 与 `Values` 组成；`Implementation` 非空，`Values` 是字符串到字符串的映射，省略时为空映射。

`State` 的字段如下。

| 字段 | 类型 | 说明 |
| --- | --- | --- |
| `Start` | 对象 | 开始状态，必填；`Inputs` 是 `{ Port, Text }` 数组，`StartTexts` 是端口到文本的映射，两者省略时为空 |
| `Values` | 对象 | 流程自有的运行状态值，字符串映射；省略时为空映射 |

当前内置对话流程的 `Kind` 为 `code`，实现标识为 `dialogue`。定义片段的 `Values` 保存 `language`；状态片段的 `Values` 保存 `workspace`、`model`、`language`、`mode` 与 `tools`。`mode` 取 `read` 或 `edit`，缺失或未知时按 `read` 处理；`tools` 是每行一个工具路径的文本，可以为空，缺失时回退到 `mode` 的默认白名单，非法路径使恢复失败。恢复时缺失的 `language` 取当前助手语言设置，缺失的 `model` 取当前模型，缺失的 `workspace` 取工作目录。
