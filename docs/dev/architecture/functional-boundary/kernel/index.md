# 内核

上层结构见[项目结构](../index.md)。

```mermaid
flowchart TD
    Runtime["运行期<br>Kuroe/Engine/Kernel/{Control,Input}/Runtime<br>Kuroe/Engine/Kernel/Execution/Core<br>Kuroe/Engine/Kernel/TaskModel/Runtime"]
    Archive["任务存档<br>Kuroe/Engine/Kernel/TaskModel/Persistence"]
    Contracts["契约<br>Kuroe/Engine/Kernel/{Control,Input}/Contract<br>Kuroe/Engine/Kernel/Execution/{Contract,Record}<br>Kuroe/Engine/Kernel/Presentation/Contract<br>Kuroe/Engine/Kernel/Serialization/Contract<br>Kuroe/Engine/Kernel/TaskModel/{Contract,Record,Presentation}"]
    Runtime --> Contracts
    Runtime --> Archive
    Archive --> Contracts
```

| 子域 | 项目 | 文件 |
| --- | --- | --- |
| 运行期 | `Kuroe.Kernel.Execution` | [kuroe-kernel-execution](runtime/kuroe-kernel-execution.md) |
| 运行期 | `Kuroe.Kernel.Control.Runtime` | [kuroe-kernel-control-runtime](runtime/kuroe-kernel-control-runtime.md) |
| 运行期 | `Kuroe.Kernel.Input.Runtime` | [kuroe-kernel-input-runtime](runtime/kuroe-kernel-input-runtime.md) |
| 运行期 | `Kuroe.Kernel.TaskModel.Runtime` | [kuroe-kernel-task-model-runtime](runtime/kuroe-kernel-task-model-runtime.md) |
| 任务存档 |  | [archive](archive/index.md) |
| 契约 |  | [contracts](contracts/index.md) |