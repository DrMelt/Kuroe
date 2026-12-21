# 流程记录片段

流程记录片段保存流程身份与两段由流程实现解释的 JSON 片段。片段读写遵循[编解码边界](codec-boundary.md)。

流程片段由流程身份选择编解码器。内置图流程、MAF 流程与代码流程编解码器按 `Kind` 认领；同一个流程身份必须恰有一个编解码器认领，缺少认领或出现多个认领时，写出返回 `Record.Write`，读取按 `Record.Format` 拒绝。读取流程记录要求流程名、种类与实现标识非空。`Implementation` 用于流程实现选择与恢复校验。

| 流程 | `Kind` | `Implementation` | `Definition` 片段 | `State` 片段 | 编解码项目 |
| --- | --- | --- | --- | --- | --- |
| [图流程](graph-flow-record.md) | `graph` | `graph` | `Name`、`Nodes`、`Flow` | `Start`、`Nodes`、`Ports`、`Pending`、`ExecutionInstances` | `Kuroe.Flow.Persistence.Serialization.Graph` |
| [MAF 流程](maf-flow-record.md) | `maf` | `maf` | `Implementation`、`Flow`、`Fingerprint` | `Start`、`Model`、`CheckpointSession`、`CheckpointId`、`CheckpointData`、`PendingSteps`、`ContainerPublications` | `Kuroe.Maf.Persistence` |
| [代码流程](code-flow-record.md) | `code` | 宿主定义，当前内置对话流程为 `dialogue` | `Implementation`、`Values` | `Start`、`Values` | `Kuroe.CodeFlow.Persistence` |
