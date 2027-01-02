# Llm

`Kind: Llm` 是唯一调用模型的节点类型，派发执行，契约端口由模型交回，`Context` 输出由执行器产出。

## 端口

| 端口 | 规则 |
| --- | --- |
| `Model` 输入 | 在 `Inputs` 中声明，类型 `Text`，不能是可选输入，值由 `Bindings` 提供；只用于本次执行配置，不进入输入消息 |
| `Text`、`Context`、`Signal` | 输入与输出端口可取的种类；模式取值与默认值见[端口与模式](../flow-definition.md#端口与模式) |
| `Context` 输入与输出 | 必须显式声明并由 `ContextInputs` 与 `ContextOutput` 显式绑定；Llm 不自动排序 Context 输入，也不自动透传 Context 输出 |
| `From` | 所有目标必须在 `Inputs` 中声明 |

开始端口与宿主绑定的写法见[模型接入](../../usage/model-integration.md)。

## 类型参数

| 参数 | 类型 | 含义 |
| --- | --- | --- |
| `Model` | string | 模型输入端口的名字，必须由 `Bindings` 提供 |
| `PromptInputs` | string[] | 进入模型上下文的普通消息输入端口，按声明顺序生成消息；空数组表示没有普通消息输入 |
| `ContextInputs` | string[] | 作为上下文的消息输入端口，按声明顺序生成前置消息；空数组表示没有上下文输入 |
| `ContextOutput` | string | 承载上下文转发的输出端口，声明了 Context 输出时必须写出 |
| `Prompt` | string | 本次执行的要求，与轮次一起构成本轮指令 |
| `Tools` | string[] | 工具白名单，按工具路径前缀匹配，见[工具配置](../tool-configuration.md#工具白名单) |
| `SystemPrompt` | string[] | 恒定系统指令块，按序拼接置于请求最前，不包含输出端口说明 |
| `ToolPorts` | object | 工具路径变量到输入端口的映射，见[工具变量](../flow-definition.md#工具变量) |

- `Model` 与 `PromptInputs` 必须写出。
- `PromptInputs` 的端口必须在 `Inputs` 中声明为 `Text`，端口名不能重复。
- `ContextInputs` 与 `ContextOutput` 只在流程显式使用 Context 时写出。
- `ContextInputs` 的端口必须在 `Inputs` 中声明为 `Context`，并必须由 `Bindings` 或 `From` 提供来源。
- 声明了 `Context` 输出时必须写 `ContextOutput`，指向同名输出端口；Context 输出由 Llm 从 `ContextInputs` 产出，不要求模型交回。
- `ContextInputs` 的消息排在 `PromptInputs` 之前；`PromptInputs` 只按端口名匹配本轮有值的输入。
- 端口说明取自输入端口声明的 `Description`，消息格式为：

```text
输入端口「实施要求」：整体背景与本次范围
整体背景与本次范围
```

- 没有说明时只写内容，消息不包含来源，说明中的换行压成空格。
- 契约输出端口说明只出现在 `SubmitPortValues` 的 `valuesJson` schema，不进入 `SystemPrompt` 或 `Prompt`。
- `SystemPrompt` 的内容必须恒定，才能命中服务商前缀缓存；空白块在导入时报错。

## 执行

- 节点在静态输入就绪或有 `From` 新产出时启动。
- `Prompt` 写在指令最前，第 2 轮起追加轮次说明。
- `Emission: Once` 的节点首次成功发布后冻结，`Repeated` 节点逐次发布；`MaxExecutions` 未写时为 100。
- 执行上限的计数规则见[流程定义](../flow-definition.md#可达性环与执行上限)。
- 每次请求都带完整工具面。模型请求工具时，节点在同一执行内执行工具并把结果交回模型，直到模型不再请求工具；工具调用轮次不设上限，终止、停止与暂停仍会中断执行。
- 模型侧工具声明提供自身的返回 JSON Schema；模型也可调用自动附上的 `ListAvailableTools` 查看当前可调用的工具，或用 `GetToolSchema` 按需查询指定工具的返回 JSON Schema。
- 模型请求以流式进行，思考与回复边到达边写入过程记录，二者使用不同记录格式；服务调用完成且收到完整响应后才把助手消息写入会话历史。
- 助手页逐字显示回复，并把思考与工具调用以默认折叠的块显示。
- 节点结束时经契约工具 `SubmitPortValues` 交回契约端口；Context 输出由执行器从 `ContextInputs` 产出，不出现在提交 schema。
- 同一执行内可以多次提交，单次可以只提交部分端口，未提交的端口保留先前的值。
- 节点声明了输出规则时规则不改变交回要求，全部输出端口仍需产出；规则对触发位的最终要求写在 `SubmitPortValues` 的 `valuesJson` schema 里，见[契约工具](../tools/contract.md#submitportvalues)。规则的写法见[流程定义](../flow-definition.md#输出校验)。
- 未交回全部端口时的处理与 `GetStatus`、`ReportCannotComplete`、`WithdrawCannotComplete` 见[契约工具](../tools/contract.md)。

## 中断与恢复

模型请求因暂停任务、停止执行、任务终止、进程退出、超时或传输中断而结束时，本次请求的输入仍写入会话历史，执行器写入的会话载荷取该会话历史。请求失败时 SDK 先按自身策略重试，仍失败才收口；正常完成的执行保留最终会话历史。

执行数据中的会话载荷是会话快照，捕获与恢复不按消息尾部或工具调用配对判定可恢复性。满足以下条件即可尝试恢复：

| 条件 | 说明 |
| --- | --- |
| 会话载荷可读 | 执行数据中 Llm 的会话载荷格式可读，模型与当前声明一致 |
| 未上报无法完成 | 来源执行未上报无法完成 |
| 会话历史非空 | 会话历史不为空 |

会话载荷是 Agent Framework 的会话快照，框架升级后旧快照可能不可读。

- 可恢复的中断收口后任务自动暂停。
- 恢复时沿用来源执行的输入、工具面与已交回端口，以保存的会话历史继续同一轮对话，不重新发送节点指令。
- 执行详情的 LLM 执行信息里的请求次数只统计本次执行。
- 执行数据作为执行历史保留在执行记录上，不因恢复失败或上游产出变化删除。
- 没有可读会话载荷的中断在恢复时重新派发该节点执行，不继承原会话历史。
- 恢复时原样发送保存的上下文；上下文以未回填的工具调用结尾或包含其他不被服务端接受的内容时，该次恢复请求失败，节点重新停在阻塞，可以再次恢复。
- 暂停与恢复的操作后果见[任务与执行](../../usage/tasks-and-execution.md#暂停与恢复)。

## 请求与用量

一次执行内的模型请求次数、token 用量与上下文保存在执行记录中 Llm 执行数据的用量载荷里，执行详情的 LLM 执行信息与 `KuroeInfo/GetExecution` 可查。LLM 执行信息里的请求次数只统计本次执行。含义与展示规则见[任务与执行](../../usage/tasks-and-execution.md#用量)。

## 工具

`Tools` 只放行写出的路径子树，未写时不给出白名单内的工具，契约工具、`GetToolSchema` 与 `ListAvailableTools` 仍会附上。被放行且带路径变量的工具必须用 `ToolPorts` 完整映射，否则导入报错。工具分组与函数见[内置工具](../tools/index.md)。MCP 工具的路径为 `mcp/<服务名>/<工具名>`，写 `mcp`、`mcp/<服务名>` 或完整路径放行；每次执行连接白名单涉及的服务并发现工具，执行结束释放连接，见[工具配置](../tool-configuration.md#mcp-服务)。MCP stdio 服务工作目录默认取任务工作目录，可用 `ToolPorts` 映射 `mcp` 或 `mcp/<服务名>` 的 `root` 覆盖；工作目录模板中的其他占位符必须映射。

```json
"Inputs": [
  { "Name": "任务路径", "Type": "Text" },
  { "Name": "MODEL_NAME", "Type": "Text" }
],
"Bindings": { "任务路径": "@任务路径", "MODEL_NAME": "@MODEL_NAME" },
"Parameters": {
  "Model": "MODEL_NAME",
  "PromptInputs": [],
  "Tools": ["file/read", "GetLocalTime"],
  "ToolPorts": { "file/read": { "root": "任务路径" } }
}
```

## 示例

```json
{
  "Name": "撰写",
  "Kind": "Llm",
  "Emission": "Once",
  "Parameters": {
    "Model": "MODEL_NAME",
    "PromptInputs": ["目标"],
    "Prompt": "按目标撰写正文。",
    "SystemPrompt": ["回答使用简体中文。"]
  },
  "Inputs": [
    { "Name": "目标", "Type": "Text" },
    { "Name": "MODEL_NAME", "Type": "Text" }
  ],
  "Bindings": { "目标": "@目标", "MODEL_NAME": "@MODEL_NAME" },
  "Outputs": [{ "Name": "正文", "Type": "Text", "Mode": "Constant" }]
}
```
