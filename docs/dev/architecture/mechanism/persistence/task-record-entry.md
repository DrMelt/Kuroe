# 任务记录条目

`Task.RecordEntries` 保存任务级条目与带执行号的执行过程条目，形状如下。

| 字段 | 类型 | 说明 |
| --- | --- | --- |
| `At` | 时间文本 | 发生时刻 |
| `Level` | 字符串 | 严重程度：`Information`、`Warning` 或 `Error` |
| `Format` | 字符串 | 记录格式名，必填且非空白，最长 128 字符 |
| `Label` | 字符串 | 条目标签，必填且非空白，由写入方给出 |
| `Text` | 字符串 | 记录文本，必填且非空；首行为摘要，其余行为详情 |
| `Payload` | 字符串 | 结构化载荷，写入时为空串或写入方编码文本，上限 16000 字符；读取缺失按空串处理，读取后仍经条目约束校验 |
| `Execution` | 整数 | 所属执行号，任务级条目省略 |

`RecordEntries` 数组必填，空集合写出 `[]`。读取条目时同样按条目约束校验格式、标签、文本与载荷，不合法时返回 `Record.Format`。连续文本追加时从尾部向前查找同执行条目并跳过其他执行条目：若最近一条同执行条目格式与标签相同且合并后文本不超过 4096 字符则合并到该条目，否则新建条目且不再向更早条目查找；新建连续文本条目的级别为 `Information`，载荷为空。记录格式名与载荷由写入方给出，任务模型只保存与转交；展示入口按格式决定输出，Console 展示条目原文，CLI 将回复与命令输出格式写入标准输出，新增的其余 `Warning` 与 `Error` 条目写入标准错误，KuroeInfo 在执行详情中返回格式与按上限截断的文本和载荷。

各项目拥有的记录格式如下。

| 拥有项目 | 格式常量 | 格式名 | 用途 |
| --- | --- | --- | --- |
| `Kuroe.Kernel.TaskModel.Contract` | `TaskRecordFormats.Info` | `kuroe.record.task.info.v1` | 任务级信息条目 |
| `Kuroe.Kernel.TaskModel.Contract` | `TaskRecordFormats.Error` | `kuroe.record.task.error.v1` | 任务级错误条目 |
| `Kuroe.Kernel.Execution.Contract` | `ProcessRecordFormats.Plain` | `kuroe.record.plain.v1` | 普通文本条目 |
| `Kuroe.Host.Ability.Runner.Llm` | `LlmRecordFormats.Reply` | `kuroe.record.assistant.reply.v1` | 助手回复 |
| `Kuroe.Host.Ability.Runner.Llm` | `LlmRecordFormats.Reasoning` | `kuroe.record.assistant.reasoning.v1` | 模型思考 |
| `Kuroe.Host.Ability.Runner.Llm` | `LlmRecordFormats.Tool` | `kuroe.record.tool.call.v1` | 工具调用 |
| `Kuroe.Host.Ability.Runner.Llm` | `LlmRecordFormats.Input` | `kuroe.record.assistant.input.v1` | 发给模型的输入 |
| `Kuroe.Host.Ability.Runner.Llm` | `LlmRecordFormats.Discard` | `kuroe.record.assistant.discard.v1` | 未计入上下文的内容 |
| `Kuroe.Host.Ability.Runner.Llm` | `LlmRecordFormats.Restore` | `kuroe.record.assistant.restore.v1` | 从中断处恢复 |
| `Kuroe.Host.Ability.Runner.Command` | `CommandRecordFormats.Output` | `kuroe.record.command.output.v1` | 命令输出 |
| `Kuroe.Host.Ability.Runner.Command` | `CommandRecordFormats.Problem` | `kuroe.record.command.problem.v1` | 命令问题 |
| `Kuroe.Host.Ability.Runner.File` | `FileRecordFormats.Progress` | `kuroe.record.file.progress.v1` | 文件操作进展 |
| `Kuroe.Host.Ability.Runner.File` | `FileRecordFormats.Problem` | `kuroe.record.file.problem.v1` | 文件操作问题 |
