# FileSystem

上层结构见[项目结构](../index.md)。

```mermaid
flowchart TD
    Contract["Contract<br>FileSystem/Contract"]
    Core["Core<br>FileSystem/Core"]

    Core --> Contract
```

| 目录 | 项目 | 文件 |
| --- | --- | --- |
| Contract | `FileSystem.Contract` | [file-system-contract](contract/file-system-contract.md) |
| Core | `FileSystem` | [file-system](core/file-system.md) |
