# Kuroe/Engine/Kernel/TaskModel/Persistence

上层结构见[Kuroe/Engine/Kernel/TaskModel](../index.md)。

```mermaid
flowchart TD
    FileSystem["FileSystem<br>Kuroe/Engine/Kernel/TaskModel/Persistence/FileSystem"]
    Restoring["Restoring<br>Kuroe/Engine/Kernel/TaskModel/Persistence/Restoring"]
    Saving["Saving<br>Kuroe/Engine/Kernel/TaskModel/Persistence/Saving"]
    Serialization["Serialization<br>Kuroe/Engine/Kernel/TaskModel/Persistence/Serialization"]

    FileSystem --> Serialization
    Restoring --> FileSystem
    Saving --> FileSystem
```

| 目录 | 项目 | 文件 |
| --- | --- | --- |
| FileSystem |  | [FileSystem](file-system/index.md) |
| Restoring |  | [Restoring](restoring/index.md) |
| Saving |  | [Saving](saving/index.md) |
| Serialization |  | [Serialization](serialization/index.md) |
