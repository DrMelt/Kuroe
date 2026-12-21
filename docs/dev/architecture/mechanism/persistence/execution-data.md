# 执行数据

执行记录与执行快照中的 `Data` 是执行数据，统一承载三部分载荷：自定义数据 `Custom`、恢复数据 `Restore` 与执行器报告 `Report`。三部分共用 `ExecutionPayload` 的两字段形状 `{ Format, Payload }`。

| 部分 | 字段 | 作用 | 约束 |
| --- | --- | --- | --- |
| 自定义数据 | `Custom` | 执行器自有数据，如 Llm 的请求用量 | 可省略；出现时格式非空白且负载非 null |
| 恢复数据 | `Restore` | 中断后继续所需状态 | 可省略；出现时格式非空白且负载非 null |
| 执行器报告 | `Report` | 阶段与结果摘要，用于展示与检查 | 必填；格式非空白且负载非 null；未记录时为未记录报告 |

`Format` 是格式名，`Payload` 是执行器项目编码的负载文本。内核只保存与转交，不解释负载，不按格式分支。执行器身份取自所在执行记录或快照请求的 `Executor` 字段，载荷对象本身不保存身份。

未给出报告时使用格式 `execution.report.not-recorded.v1` 与空负载，仍保留执行器身份。执行数据始终带报告；缺失报告时由数据归一化补上未记录报告。

## 内置格式

内置执行器项目声明的格式如下。表中没有自定义数据或恢复数据格式的执行器不写入对应载荷。

| 项目 | 执行器身份 | 报告格式 | 自定义数据格式 | 恢复数据格式 |
| --- | --- | --- | --- | --- |
| `Kuroe.Host.Ability.Runner.Llm` | `host.ability.runner.llm` | `llm.execution.report.v1` | `llm.execution.data.v1` | `llm.agent.session.v1` |
| `Kuroe.Host.Ability.Runner.Command` | `host.ability.runner.command` | `command.execution.report.v1` | 无 | 无 |
| `Kuroe.Host.Ability.Runner.File` | `host.ability.runner.file.read` | `file.read.execution.report.v1` | 无 | 无 |
| `Kuroe.Host.Ability.Runner.File` | `host.ability.runner.file.write` | `file.write.execution.report.v1` | 无 | 无 |
| `Kuroe.Host.Ability.Runner.Input` | `host.ability.runner.input` | `input.execution.report.v1` | 无 | 无 |
| `Kuroe.Host.Ability.Runner.Approval` | `host.ability.runner.approval` | `approval.execution.report.v1` | 无 | 无 |

## Llm 用量数据

Llm 的自定义数据按 `llm.execution.data.v1` 保存模型请求用量，负载字段如下。

| 字段 | 类型 | 说明 |
| --- | --- | --- |
| `requestCount` | 整数 | 模型请求次数 |
| `requestsWithoutUsage` | 整数 | 未返回用量的请求数 |
| `tokens` | 对象 | token 用量 |
| `contextTokens` | 整数，可省略 | 最近一次返回用量的请求的输入 token 数 |

`tokens` 的字段为 `input`、`output`、`total`、`cachedInput` 与 `reasoning`，均为可空整数。

负载使用 camelCase 属性名并省略 null 字段。用量只属于 Llm 执行器，其他执行器的执行记录没有 `Custom`。

## 负载编码

报告、自定义数据与恢复数据的负载由各执行器项目编解码，字段与解码规则见对应边界文档：

- [Llm](../../functional-boundary/host/ability/runner/kuroe-host-ability-runner-llm.md)
- [命令](../../functional-boundary/host/ability/runner/kuroe-host-ability-runner-command.md)
- [文件](../../functional-boundary/host/ability/runner/kuroe-host-ability-runner-file.md)
- [输入](../../functional-boundary/host/ability/runner/kuroe-host-ability-runner-input.md)
- [审批](../../functional-boundary/host/ability/runner/kuroe-host-ability-runner-approval.md)

报告负载使用 camelCase 属性名与字符串枚举，省略 null 字段。Llm 的恢复数据使用 Microsoft Agent Framework 会话快照，负载使用 camelCase 属性名并省略 null 字段，字段为 `model` 与 `session`，读取要求 `model` 非空白且 `session` 为对象。

## 读取与展示

执行表现提供者从快照读取执行数据。报告经执行表现契约核对快照的执行器身份与报告格式后解码，Llm 表现提供者另从自定义数据解码用量。报告未记录、格式不受支持、负载不可读或自定义数据缺失都按格式错误报出，不退回空表现，见[执行模型](../execution.md#表现段)与[表现契约](../../functional-boundary/kernel/contracts/kuroe-kernel-presentation-contract.md)。
