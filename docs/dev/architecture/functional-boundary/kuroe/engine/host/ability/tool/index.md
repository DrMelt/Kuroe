# Kuroe/Engine/Host/Ability/Tool

上层结构见[Kuroe/Engine/Host/Ability](../index.md)。

```mermaid
flowchart TD
    FileAccess["FileAccess<br>Kuroe/Engine/Host/Ability/Tool/FileAccess"]
    Implementation["Implementation<br>Kuroe/Engine/Host/Ability/Tool/Implementation"]
    Json["Json<br>Kuroe/Engine/Host/Ability/Tool/Json"]
    Surface["Surface<br>Kuroe/Engine/Host/Ability/Tool/Surface"]

    FileAccess --> Surface
    Implementation --> FileAccess
    Implementation --> Json
    Implementation --> Surface
    Json --> Surface
```

| 目录 | 项目 | 文件 |
| --- | --- | --- |
| FileAccess |  | [FileAccess](file-access/index.md) |
| Implementation |  | [Implementation](implementation/index.md) |
| Json | `Kuroe.Host.Ability.Tool.Json` | [kuroe-host-ability-tool-json](json/kuroe-host-ability-tool-json.md) |
| Surface |  | [Surface](surface/index.md) |
