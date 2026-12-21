# MAF 运行期检查点

MAF 运行期检查点保存在 MAF 流程状态片段的 `CheckpointSession`、`CheckpointId` 与 `CheckpointData` 中。检查点存储只保留最新检查点，任务存档保存最新检查点；暂停与中断时冻结写入，恢复从最近检查点继续。

`CheckpointData` 字段保存紧凑 JSON 文本，由 MAF 的 `CheckpointManager` 通过 `MafCheckpointJson` 序列化。序列化使用 Web 默认选项，属性名为 camelCase，读取不区分大小写，null 字段照样写出，类型通过源生成类型信息覆盖，不依赖反射；写侧选项由 `JsonWriting.For` 生成，非 ASCII 字符按原字符写出。上下文源码显式登记 `MafStartMessage`、`MafStepMessage`、`MafInstanceId`、`MafInstanceId[]`、`MafNodeId`、`PublicationRevision`、`MafContextValue[]`、`bool`、`int`、`long`、`string` 与 `JsonElement`，源生成可达类型还包括 `MafStepOutput`、`MafContextValue`、`PortName`、`MafNodeId?`、`IReadOnlyList<MafStepOutput>` 与 `IReadOnlyList<MafContextValue>`。

单值 record struct 没有自定义转换器，序列化为带 `value` 字段的对象：`MafNodeId` 为 `{"value":"..."}`，`PublicationRevision` 为 `{"value":7}`，`PortName` 为 `{"value":"..."}`。`MafStartMessage` 为空对象 `{}`。`MafStepMessage` 的字段为 `step`、`outputs`、`revision` 与 `instance`；输出项 `MafStepOutput` 的字段为 `step`、`port`、`text`、`fires`、`context` 与 `revision`，Context 项 `MafContextValue` 的字段为 `port`、`text` 与 `source`。`MafInstanceId` 的字段为 `parent`、`container` 与 `version`，`parent` 为递归实例对象或 null，`container` 为节点标识对象或 null，`version` 为版本对象；根实例序列化为 `{"parent":null,"container":null,"version":{"value":0}}`。

工作流状态键由作用域与名称组成。作用域文本为 `maf:{节点}:meta` 或 `maf:{节点}:instance:{实例键}`，节点段使用原始节点标识；实例键根为 `root`，子实例为 `{父实例键}/{容器标识}#{版本}`，其中容器标识段经 `Uri.EscapeDataString` 转义。步骤与容器运行状态按所属实例作用域读写，容器实例表与当前实例按元状态作用域读写；容器在父实例中的发布版本在容器有实例边界时写入父实例作用域，根级容器没有实例边界，写入容器自身的元状态作用域。名称编码与值类型如下表。

| 状态 | 名称编码 | 值类型 |
| --- | --- | --- |
| 步骤执行次数 | `count` | `int` |
| 步骤发布标记 | `published` | `bool` |
| 外部激活标记 | `activated` | `bool` |
| 步骤输出发布版本 | `output-revision` | `PublicationRevision` |
| 步骤输入绑定文本 | `text:{输入绑定}` | `string` |
| 步骤输入绑定触发位 | `fires:{输入绑定}` | `bool` |
| 步骤输入绑定 Context 内容 | `context:{输入绑定}` | `MafContextValue[]` |
| 步骤输入绑定来源版本 | `rev:{输入绑定}` | `PublicationRevision` |
| 步骤输入绑定已见标记 | `seen:{输入绑定}` | `bool` |
| 步骤输入绑定已消费版本 | `use:{输入绑定}` | `PublicationRevision` |
| 容器实例表 | `instances` | `MafInstanceId[]` |
| 容器当前实例 | `current-instance` | `MafInstanceId` |
| 容器实例发布次数 | `publications` | `int` |
| 容器来源已见标记 | `seen:{来源节点}` | `bool` |
| 容器来源发布版本 | `rev:{来源节点}` | `PublicationRevision` |
| 容器来源已消费版本 | `use:{来源节点}` | `PublicationRevision` |
| 容器成员输出文本 | `text:{容器端口绑定}` | `string` |
| 容器成员输出触发位 | `fires:{容器端口绑定}` | `bool` |
| 容器成员输出 Context | `context:{容器端口绑定}` | `MafContextValue[]` |
| 容器输出发布版本 | `container-output-revision:{转义容器节点}` | `PublicationRevision` |

输入绑定由目标端口、来源节点与来源端口三段组成，容器端口绑定由来源节点与来源端口两段组成；各段分别经 `Uri.EscapeDataString` 转义后以 `|` 连接，避免分隔符碰撞。`container-output-revision` 的容器节点段经 `Uri.EscapeDataString` 转义；容器来源的 `seen`、`rev` 与 `use` 名称以及状态作用域中的节点段使用原始节点标识，不额外转义。状态名称与作用域的编码由 `MafStateKey` 与 `MafStateName` 集中给出。
