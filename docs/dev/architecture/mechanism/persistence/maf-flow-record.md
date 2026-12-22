# MAF 流程片段

MAF 流程片段由 `Kuroe.Maf.Persistence` 编解码，定义保存实现标识、流程名与定义指纹，状态保存开始状态、模型、运行期检查点、未走完步骤与容器发布次数。

`Definition` 保存实现标识、流程名与定义指纹：`Implementation` 与 `Flow` 非空，`Fingerprint` 可省略。定义指纹由文档装配计算，当前为 SHA-256 大写十六进制文本，涵盖流程名与说明、开始端口、步骤结构与输入输出、展示属性、输出校验规则、容器结构与连接；恢复时存档指纹非空且与当前定义不一致即按 `Record.Format` 拒绝。

`State` 的字段如下。

| 字段 | 类型 | 说明 |
| --- | --- | --- |
| `Start` | 对象 | 开始状态，必填；`Inputs` 是 `{ Port, Text }` 数组，`StartTexts` 是端口到文本的映射，两者省略时为空 |
| `Model` | 字符串 | 执行使用的模型名，可省略；流程要求模型时恢复阶段必须非空 |
| `CheckpointSession` | 字符串 | 运行期检查点会话标识，可省略 |
| `CheckpointId` | 字符串 | 运行期检查点标识，可省略 |
| `CheckpointData` | 字符串 | 运行期检查点 JSON 文本，可省略 |
| `PendingSteps` | 字符串数组 | 尚未走完的步骤节点标识；省略时为空集合 |
| `ContainerPublications` | 数组 | 容器发布次数，每项为 `{ Node, Count }`；省略时为空集合 |

检查点三个字段 `CheckpointSession`、`CheckpointId` 与 `CheckpointData` 同时非 null 时才构成检查点，否则视为没有检查点；存在检查点时 `CheckpointData` 必须是可解析的 JSON 文本，否则按 `Record.Format` 拒绝。恢复时 `PendingSteps` 中不合法的节点标识被过滤，同时把状态为 `Queued`、`Running` 或 `Interrupted` 的执行记录对应步骤并入待执行集合；`ContainerPublications` 中节点标识合法的项按节点标识还原发布次数，不合法的项跳过。

步骤与容器节点标识由流程路径各段转义后以 `·` 连接，不能为空白，也不能含 `/`，不能使用保留标识 `__maf_start`；`PendingSteps` 与 `ContainerPublications` 的节点字段使用该标识。运行期检查点的 JSON 形状与状态键见[MAF 运行期检查点](maf-checkpoint.md)。
