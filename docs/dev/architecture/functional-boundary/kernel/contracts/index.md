# 契约

上层结构见[内核](../index.md)。

```mermaid
flowchart TD
    TaskModel["任务<br>Kuroe/Engine/Kernel/TaskModel/{Contract,Record,Presentation}"]
    Execution["执行<br>Kuroe/Engine/Kernel/Execution/{Contract,Record}"]
    Control["控制<br>Kuroe/Engine/Kernel/Control/Contract"]
    Input["输入<br>Kuroe/Engine/Kernel/Input/Contract"]
    Presentation["流程事实<br>Kuroe/Engine/Kernel/Presentation/Contract"]
    Serialization["序列化<br>Kuroe/Engine/Kernel/Serialization/Contract"]
    TaskModel --> Execution
    Control --> TaskModel
    Control --> Execution
    Control --> Presentation
    Input --> TaskModel
    Presentation --> Execution
    Presentation --> TaskModel
    TaskModel --> Presentation
```

| 子域 | 项目 | 文件 |
| --- | --- | --- |
| 任务 | `Kuroe.Kernel.TaskModel.Contract` | [kuroe-kernel-task-model-contract](kuroe-kernel-task-model-contract.md) |
| 任务 | `Kuroe.Kernel.TaskModel.Record.Contract` | [kuroe-kernel-task-model-record-contract](kuroe-kernel-task-model-record-contract.md) |
| 任务 | `Kuroe.Kernel.TaskModel.Presentation.Contract` | [kuroe-kernel-task-model-presentation-contract](kuroe-kernel-task-model-presentation-contract.md) |
| 执行 | `Kuroe.Kernel.Execution.Contract` | [kuroe-kernel-execution-contract](kuroe-kernel-execution-contract.md) |
| 执行 | `Kuroe.Kernel.Execution.Record.Contract` | [kuroe-kernel-execution-record-contract](kuroe-kernel-execution-record-contract.md) |
| 序列化 | `Kuroe.Kernel.Serialization.Contract` | [kuroe-kernel-serialization-contract](kuroe-kernel-serialization-contract.md) |
| 控制 | `Kuroe.Kernel.Control.Contract` | [kuroe-kernel-control-contract](kuroe-kernel-control-contract.md) |
| 输入 | `Kuroe.Kernel.Input.Contract` | [kuroe-kernel-input-contract](kuroe-kernel-input-contract.md) |
| 流程事实 | `Kuroe.Kernel.Presentation.Contract` | [kuroe-kernel-presentation-contract](kuroe-kernel-presentation-contract.md) |