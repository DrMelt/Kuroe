# 契约

上层结构见[内核](../index.md)。

```mermaid
flowchart TD
    Tasks["任务<br>Kuroe/Kernel/Tasks/{Contract,Records,Presentation}"]
    Execution["执行<br>Kuroe/Kernel/Execution/{Contract,Records}"]
    Control["控制<br>Kuroe/Kernel/Control/Contract"]
    Input["输入<br>Kuroe/Kernel/Input/Contract"]
    Presentation["流程表现<br>Kuroe/Kernel/Presentation/Contract"]
    Serialization["序列化<br>Kuroe/Kernel/Serialization/Contract"]
    Tasks --> Execution
    Control --> Tasks
    Control --> Execution
    Control --> Presentation
    Input --> Tasks
    Presentation --> Execution
    Presentation --> Tasks
    Tasks --> Presentation
```

| 子域 | 项目 | 文件 |
| --- | --- | --- |
| 任务 | `Kuroe.Kernel.Tasks.Contract` | [kuroe-kernel-tasks-contract](kuroe-kernel-tasks-contract.md) |
| 任务 | `Kuroe.Kernel.Tasks.Records.Contract` | [kuroe-kernel-tasks-records-contract](kuroe-kernel-tasks-records-contract.md) |
| 任务 | `Kuroe.Kernel.Tasks.Presentation.Contract` | [kuroe-kernel-tasks-presentation-contract](kuroe-kernel-tasks-presentation-contract.md) |
| 执行 | `Kuroe.Kernel.Execution.Contract` | [kuroe-kernel-execution-contract](kuroe-kernel-execution-contract.md) |
| 执行 | `Kuroe.Kernel.Execution.Records.Contract` | [kuroe-kernel-execution-records-contract](kuroe-kernel-execution-records-contract.md) |
| 序列化 | `Kuroe.Kernel.Serialization.Contract` | [kuroe-kernel-serialization-contract](kuroe-kernel-serialization-contract.md) |
| 控制 | `Kuroe.Kernel.Control.Contract` | [kuroe-kernel-control-contract](kuroe-kernel-control-contract.md) |
| 输入 | `Kuroe.Kernel.Input.Contract` | [kuroe-kernel-input-contract](kuroe-kernel-input-contract.md) |
| 流程表现 | `Kuroe.Kernel.Presentation.Contract` | [kuroe-kernel-presentation-contract](kuroe-kernel-presentation-contract.md) |