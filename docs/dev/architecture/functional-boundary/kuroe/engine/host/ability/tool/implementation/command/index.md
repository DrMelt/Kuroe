# Kuroe/Engine/Host/Ability/Tool/Implementation/Command

上层结构见[Kuroe/Engine/Host/Ability/Tool/Implementation](../index.md)。

```mermaid
flowchart TD
    Contract["Contract<br>Kuroe/Engine/Host/Ability/Tool/Implementation/Command/Contract"]
    Core["Core<br>Kuroe/Engine/Host/Ability/Tool/Implementation/Command/Core"]
    Json["Json<br>Kuroe/Engine/Host/Ability/Tool/Implementation/Command/Json"]

    Core --> Contract
    Json --> Contract
    Json --> Core
```

| 目录 | 项目 | 文件 |
| --- | --- | --- |
| Contract | `Kuroe.Host.Ability.Tool.Implementation.Command.Contract` | [kuroe-host-ability-tool-implementation-command-contract](contract/kuroe-host-ability-tool-implementation-command-contract.md) |
| Core | `Kuroe.Host.Ability.Tool.Implementation.Command` | [kuroe-host-ability-tool-implementation-command](core/kuroe-host-ability-tool-implementation-command.md) |
| Json | `Kuroe.Host.Ability.Tool.Implementation.Command.Json` | [kuroe-host-ability-tool-implementation-command-json](json/kuroe-host-ability-tool-implementation-command-json.md) |
