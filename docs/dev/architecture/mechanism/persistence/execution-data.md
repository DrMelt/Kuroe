# 执行数据

执行记录与执行快照中的 `Data` 是执行数据，保存执行器写入的全部载荷：一组载荷条目，每条只有格式名与负载文本 `{ Format, Payload }`，形状由 `ExecutionPayload` 定义。执行数据不预设用途字段；包含哪些格式、何时写入或移除，全部由执行实现决定。内核与存档只保存与转交，不解释负载，也不按格式分支。

| 约束 | 说明 |
| --- | --- |
| 数据形状 | 载荷条目数组；空数组表示没有数据 |
| 格式名 | 必填且非空白；同一执行数据内格式唯一 |
| 负载 | 必填，可为空字符串；编码与解码规则由拥有该格式的执行器项目定义 |
| 执行器身份 | 取自所在执行记录或执行快照请求的 `Executor` 字段，载荷本身不保存身份 |
| 用途 | 存档不区分用途；展示、恢复等读取方按格式取用自己需要的载荷 |

执行数据没有必须存在的载荷。执行器没有写入某格式时，该格式在数据中不存在；读取方按格式查找失败时各自决定如何处理。

## 内置格式

内置执行器项目声明的格式如下。没有列出的格式由执行器项目按需要声明。

| 项目 | 执行器身份 | 载荷格式 | 用途 |
| --- | --- | --- | --- |
| `Kuroe.Host.Ability.Runner.Llm` | `host.ability.runner.llm` | `llm.execution.report.v1` | 供展示侧读取的执行阶段与结果摘要 |
| `Kuroe.Host.Ability.Runner.Llm` | `host.ability.runner.llm` | `llm.execution.data.v1` | 模型请求用量 |
| `Kuroe.Host.Ability.Runner.Llm` | `host.ability.runner.llm` | `llm.agent.session.v1` | 会话快照，供恢复与历史读取 |
| `Kuroe.Host.Ability.Runner.Command` | `host.ability.runner.command` | `command.execution.report.v1` | 供展示侧读取的执行阶段与结果摘要 |
| `Kuroe.Host.Ability.Runner.File` | `host.ability.runner.file.read` | `file.read.execution.report.v1` | 供展示侧读取的执行阶段与结果摘要 |
| `Kuroe.Host.Ability.Runner.File` | `host.ability.runner.file.write` | `file.write.execution.report.v1` | 供展示侧读取的执行阶段与结果摘要 |
| `Kuroe.Host.Ability.Runner.Input` | `host.ability.runner.input` | `input.execution.report.v1` | 供展示侧读取的执行阶段与结果摘要 |
| `Kuroe.Host.Ability.Runner.Approval` | `host.ability.runner.approval` | `approval.execution.report.v1` | 供展示侧读取的执行阶段与结果摘要 |

存档只保存执行器写出的格式与负载，不区分用途。`*.execution.report.v1` 是各执行器项目供展示侧读取载荷的命名约定；展示侧按执行器身份与格式取载荷，找不到或无法解码时按执行契约报错。Llm 另外写入用量载荷与会话载荷，读取方同样按格式取用。

## Llm 用量数据

Llm 按 `llm.execution.data.v1` 保存模型请求用量，负载字段如下。

| 字段 | 类型 | 说明 |
| --- | --- | --- |
| `requestCount` | 整数 | 模型请求次数 |
| `requestsWithoutUsage` | 整数 | 未返回用量的请求数 |
| `tokens` | 对象 | token 用量 |
| `contextTokens` | 整数，可省略 | 最近一次返回用量的请求的输入 token 数 |

`tokens` 的字段为 `input`、`output`、`total`、`cachedInput` 与 `reasoning`，均为可空整数。负载使用 camelCase 属性名并省略 null 字段。用量只属于 Llm 执行器，其他执行器不写入该格式。

## 恢复载荷

恢复载荷是执行数据中的一种格式，由执行器项目定义，并由该执行器的恢复能力选出。`IExecutionRestorer.RestorePayload` 按执行器自己的格式取恢复载荷，没有时为空；`ILlmConversationReader.RestorePayload` 使用同一口径。存档与执行核不识别哪种格式用于恢复。

Llm 的恢复载荷即会话载荷，格式为 `llm.agent.session.v1`，负载是 Microsoft Agent Framework 会话快照，使用 camelCase 属性名并省略 null 字段，字段为 `model` 与 `session`，读取要求 `model` 非空白且 `session` 为对象。捕获与恢复都不按消息尾部或工具调用配对判定可恢复性。恢复是否可用由执行器的恢复实现判断，不由存档判定。

## 负载编码

各执行器项目的载荷由本项目编解码，字段与解码规则见对应边界文档：

- [Llm](../../functional-boundary/kuroe/engine/host/ability/runner/llm/core/kuroe-host-ability-runner-llm.md)
- [命令](../../functional-boundary/kuroe/engine/host/ability/runner/command/core/kuroe-host-ability-runner-command.md)
- [文件](../../functional-boundary/kuroe/engine/host/ability/runner/file/core/kuroe-host-ability-runner-file.md)
- [输入](../../functional-boundary/kuroe/engine/host/ability/runner/input/core/kuroe-host-ability-runner-input.md)
- [审批](../../functional-boundary/kuroe/engine/host/ability/runner/approval/core/kuroe-host-ability-runner-approval.md)

报告负载使用 camelCase 属性名与字符串枚举，省略 null 字段。

## 读取与展示

展示侧从快照的执行数据按格式读取载荷。执行报告解码契约按执行器身份把执行数据交给拥有该格式的执行器项目取出并解码，Llm 解码器另按 `llm.execution.data.v1` 取用量；报告缺失、格式不受支持或负载不可读按格式错误报出，用量载荷缺失或不可读按数据错误报出，不退回空数据，见[执行模型](../execution.md#执行报告解码)与[执行契约](../../functional-boundary/kuroe/engine/kernel/execution/contract/kuroe-kernel-execution-contract.md)。
