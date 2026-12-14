# 任务存档

上层结构见[内核](../index.md)。

```mermaid
flowchart TD
    Files["文件<br>Kuroe/Kernel/Tasks/Persistence/Files"]
    Serialization["序列化<br>Kuroe/Kernel/Tasks/Persistence/Serialization"]
    Saving["保存<br>Kuroe/Kernel/Tasks/Persistence/Saving"]
    Restoring["恢复<br>Kuroe/Kernel/Tasks/Persistence/Restoring"]
    Files --> Serialization
    Saving --> Files
    Restoring --> Files
```

| 子域 | 项目 | 文件 |
| --- | --- | --- |
| 文件 | `Kuroe.Kernel.Tasks.Persistence.Files.Contract` | [kuroe-kernel-tasks-persistence-files-contract](kuroe-kernel-tasks-persistence-files-contract.md) |
| 文件 | `Kuroe.Kernel.Tasks.Persistence.Files` | [kuroe-kernel-tasks-persistence-files](kuroe-kernel-tasks-persistence-files.md) |
| 序列化 | `Kuroe.Kernel.Tasks.Persistence.Serialization.Contract` | [kuroe-kernel-tasks-persistence-serialization-contract](kuroe-kernel-tasks-persistence-serialization-contract.md) |
| 序列化 | `Kuroe.Kernel.Tasks.Persistence.Serialization.Json` | [kuroe-kernel-tasks-persistence-serialization-json](kuroe-kernel-tasks-persistence-serialization-json.md) |
| 保存 | `Kuroe.Kernel.Tasks.Persistence.Saving.Contract` | [kuroe-kernel-tasks-persistence-saving-contract](kuroe-kernel-tasks-persistence-saving-contract.md) |
| 保存 | `Kuroe.Kernel.Tasks.Persistence.Saving` | [kuroe-kernel-tasks-persistence-saving](kuroe-kernel-tasks-persistence-saving.md) |
| 恢复 | `Kuroe.Kernel.Tasks.Persistence.Restoring.Contract` | [kuroe-kernel-tasks-persistence-restoring-contract](kuroe-kernel-tasks-persistence-restoring-contract.md) |
| 恢复 | `Kuroe.Kernel.Tasks.Persistence.Restoring` | [kuroe-kernel-tasks-persistence-restoring](kuroe-kernel-tasks-persistence-restoring.md) |