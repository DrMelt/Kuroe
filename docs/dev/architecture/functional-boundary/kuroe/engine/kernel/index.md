# Kuroe/Engine/Kernel

上层结构见[Kuroe/Engine](../index.md)。

```mermaid
flowchart TD
    Control["Control<br>Kuroe/Engine/Kernel/Control"]
    Execution["Execution<br>Kuroe/Engine/Kernel/Execution"]
    Input["Input<br>Kuroe/Engine/Kernel/Input"]
    Presentation["Presentation<br>Kuroe/Engine/Kernel/Presentation"]
    Serialization["Serialization<br>Kuroe/Engine/Kernel/Serialization"]
    TaskModel["TaskModel<br>Kuroe/Engine/Kernel/TaskModel"]

    Control --> Execution
    Control --> Presentation
    Control --> TaskModel
    Input --> TaskModel
    Presentation --> Execution
    Presentation --> TaskModel
    TaskModel --> Control
    TaskModel --> Execution
    TaskModel --> Input
    TaskModel --> Presentation
    TaskModel --> Serialization
```

| 目录 | 项目 | 文件 |
| --- | --- | --- |
| Control |  | [Control](control/index.md) |
| Execution |  | [Execution](execution/index.md) |
| Input |  | [Input](input/index.md) |
| Presentation | `Kuroe.Kernel.Presentation.Contract` | [kuroe-kernel-presentation-contract](presentation/contract/kuroe-kernel-presentation-contract.md) |
| Serialization | `Kuroe.Kernel.Serialization.Contract` | [kuroe-kernel-serialization-contract](serialization/contract/kuroe-kernel-serialization-contract.md) |
| TaskModel |  | [TaskModel](task-model/index.md) |
