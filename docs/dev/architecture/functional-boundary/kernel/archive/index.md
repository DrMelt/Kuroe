# 任务存档

上层结构见[内核](../index.md)。

```mermaid
flowchart TD
    FileSystem["文件<br>Kuroe/Engine/Kernel/TaskModel/Persistence/FileSystem"]
    Serialization["序列化<br>Kuroe/Engine/Kernel/TaskModel/Persistence/Serialization"]
    Saving["保存<br>Kuroe/Engine/Kernel/TaskModel/Persistence/Saving"]
    Restoring["恢复<br>Kuroe/Engine/Kernel/TaskModel/Persistence/Restoring"]
    FileSystem --> Serialization
    Saving --> FileSystem
    Restoring --> FileSystem
```

| 子域 | 项目 | 文件 |
| --- | --- | --- |
| 文件 | `Kuroe.Kernel.TaskModel.Persistence.FileSystem.Contract` | [kuroe-kernel-task-model-persistence-file-system-contract](kuroe-kernel-task-model-persistence-file-system-contract.md) |
| 文件 | `Kuroe.Kernel.TaskModel.Persistence.FileSystem` | [kuroe-kernel-task-model-persistence-file-system](kuroe-kernel-task-model-persistence-file-system.md) |
| 序列化 | `Kuroe.Kernel.TaskModel.Persistence.Serialization.Contract` | [kuroe-kernel-task-model-persistence-serialization-contract](kuroe-kernel-task-model-persistence-serialization-contract.md) |
| 序列化 | `Kuroe.Kernel.TaskModel.Persistence.Serialization.Json` | [kuroe-kernel-task-model-persistence-serialization-json](kuroe-kernel-task-model-persistence-serialization-json.md) |
| 保存 | `Kuroe.Kernel.TaskModel.Persistence.Saving.Contract` | [kuroe-kernel-task-model-persistence-saving-contract](kuroe-kernel-task-model-persistence-saving-contract.md) |
| 保存 | `Kuroe.Kernel.TaskModel.Persistence.Saving` | [kuroe-kernel-task-model-persistence-saving](kuroe-kernel-task-model-persistence-saving.md) |
| 恢复 | `Kuroe.Kernel.TaskModel.Persistence.Restoring.Contract` | [kuroe-kernel-task-model-persistence-restoring-contract](kuroe-kernel-task-model-persistence-restoring-contract.md) |
| 恢复 | `Kuroe.Kernel.TaskModel.Persistence.Restoring` | [kuroe-kernel-task-model-persistence-restoring](kuroe-kernel-task-model-persistence-restoring.md) |