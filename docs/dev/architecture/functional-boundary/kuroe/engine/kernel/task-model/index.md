# Kuroe/Engine/Kernel/TaskModel

上层结构见[Kuroe/Engine/Kernel](../index.md)。

```mermaid
flowchart TD
    Contract["Contract<br>Kuroe/Engine/Kernel/TaskModel/Contract"]
    Persistence["Persistence<br>Kuroe/Engine/Kernel/TaskModel/Persistence"]
    Presentation["Presentation<br>Kuroe/Engine/Kernel/TaskModel/Presentation"]
    Record["Record<br>Kuroe/Engine/Kernel/TaskModel/Record"]
    Runtime["Runtime<br>Kuroe/Engine/Kernel/TaskModel/Runtime"]

    Persistence --> Contract
    Persistence --> Presentation
    Persistence --> Record
    Presentation --> Contract
    Record --> Contract
    Runtime --> Contract
    Runtime --> Persistence
    Runtime --> Presentation
    Runtime --> Record
```

| 目录 | 项目 | 文件 |
| --- | --- | --- |
| Contract | `Kuroe.Kernel.TaskModel.Contract` | [kuroe-kernel-task-model-contract](contract/kuroe-kernel-task-model-contract.md) |
| Persistence |  | [Persistence](persistence/index.md) |
| Presentation | `Kuroe.Kernel.TaskModel.Presentation.Contract` | [kuroe-kernel-task-model-presentation-contract](presentation/contract/kuroe-kernel-task-model-presentation-contract.md) |
| Record | `Kuroe.Kernel.TaskModel.Record.Contract` | [kuroe-kernel-task-model-record-contract](record/contract/kuroe-kernel-task-model-record-contract.md) |
| Runtime | `Kuroe.Kernel.TaskModel.Runtime` | [kuroe-kernel-task-model-runtime](runtime/kuroe-kernel-task-model-runtime.md) |
