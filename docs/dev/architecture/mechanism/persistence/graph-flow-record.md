# 图流程片段

图流程片段由 `Kuroe.Flow.Persistence.Serialization.Graph` 编解码，定义保存流程文档，状态保存开始快照、节点状态、端口发布历史、调度种子与执行实例归属。

`Definition` 保存流程名、节点库文本与流程文本，`Name`、`Nodes` 与 `Flow` 三个字段都必须非空。

`State` 的字段如下。

| 字段 | 形状 | 说明 |
| --- | --- | --- |
| `Start` | `{ Inputs: [{ Port, Text }], StartTexts: { 端口名: 文本 } }` | 开始快照，必填；`Inputs` 与 `StartTexts` 省略时为空 |
| `Nodes` | 节点记录数组 | 节点状态，可省略；每项含 `Kind`、`Path` 与 `Common`，容器另含 `Instances` 与 `CurrentInstance` |
| `Ports` | 端口发布数组 | 顶层端口发布历史，可省略 |
| `Pending` | `{ Targets: [{ Levels: [文本] }] }` | 调度种子，必填；`Targets` 省略时为空 |
| `ExecutionInstances` | `[{ Execution, Instance }]` | 执行与实例归属，必填 |

`Nodes` 每项的 `Kind` 取 `Executable` 或 `Container`，`Path` 是 `{ Levels }`。`Common` 保存 `Revision`、`Executions`、`LastInputGroup`、`Consumed`、`ActivePublicationRevision`、`ResumePending`、`Instance` 与可选 `Block`。`Consumed` 每项为 `{ Source?, Port?, Revision }`，`Source` 是来源节点路径；`Block` 为 `{ Summary, Execution?, At }`。节点状态只保存当前活动发布版本，端口发布历史保存在顶层 `Ports`。

`Instance` 是 `{ Parent?, ContainerPath?, Sequence }`。根实例的 `Parent` 与 `ContainerPath` 为空且 `Sequence` 为 `0`；子实例保存父实例、容器路径 `{ Levels }` 与正数序号，读取时校验这些关系。

容器节点的 `Instances` 保存旧实例，每项为 `{ Id, Nodes, InputTexts? }`。`Id` 是实例标识，`Nodes` 每项保存 `Path`、`Common` 与 `Ports`，`InputTexts` 保存 Constant 转发输入在实例建立时取定的文本，恢复后成员继续按同一文本读取。

`Ports` 每项为 `{ Node: { Levels }, Port, Revision, At, Trigger, Values }`，`Values` 每项为 `{ Origin, Text }`。`Origin` 为 `{ Kind, Execution?, Node?, Port? }`，`Kind` 取 `Execution`、`Input`、`Start`、`ContainerPort`、`Default`、`Constant` 或 `Node`，具体字段按来源种类使用。
