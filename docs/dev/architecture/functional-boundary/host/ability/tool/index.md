# 工具

上层结构见[执行能力](../index.md)。

```mermaid
flowchart TD
    Contract["工具契约与工具配置<br>Kuroe/Host/Ability/Tool/{Contract,Json}"]
    Parameters["参数形态<br>Kuroe/Host/Ability/Tool/Parameters"]
    FileAccess["文件访问<br>Kuroe/Host/Ability/Tool/FileAccess"]
    CommandTools["命令工具<br>Kuroe/Host/Ability/Tool/Implementation/{Command,Dotnet,Git}"]
    Implementation["工具实现<br>Kuroe/Host/Ability/Tool/Implementation/{ContractTools,File,KuroeInfo,Source,Time}"]
    Parameters --> Contract
    FileAccess --> Contract
    CommandTools --> Contract
    CommandTools --> Parameters
    Implementation --> Contract
    Implementation --> Parameters
    Implementation --> FileAccess
```

| 子域 | 项目 | 文件 |
| --- | --- | --- |
| 工具契约 | `Kuroe.Host.Ability.Tool.Contract.Shared` | [kuroe-host-ability-tool-contract-shared](kuroe-host-ability-tool-contract-shared.md) |
| 工具契约 | `Kuroe.Host.Ability.Tool.Contract` | [kuroe-host-ability-tool-contract](kuroe-host-ability-tool-contract.md) |
| 参数形态 | `Kuroe.Host.Ability.Tool.Parameters.Shared` | [kuroe-host-ability-tool-parameters-shared](kuroe-host-ability-tool-parameters-shared.md) |
| 工具配置 | `Kuroe.Host.Ability.Tool.Json` | [kuroe-host-ability-tool-json](kuroe-host-ability-tool-json.md) |
| 文件访问 | `Kuroe.Host.Ability.Tool.FileAccess.Shared` | [kuroe-host-ability-tool-file-access-shared](kuroe-host-ability-tool-file-access-shared.md) |
| 文件访问 | `Kuroe.Host.Ability.Tool.FileAccess` | [kuroe-host-ability-tool-file-access](kuroe-host-ability-tool-file-access.md) |
| 命令工具 | `Kuroe.Host.Ability.Tool.Implementation.Command.Shared` | [kuroe-host-ability-tool-implementation-command-shared](kuroe-host-ability-tool-implementation-command-shared.md) |
| 命令工具 | `Kuroe.Host.Ability.Tool.Implementation.Command` | [kuroe-host-ability-tool-implementation-command](kuroe-host-ability-tool-implementation-command.md) |
| 命令工具 | `Kuroe.Host.Ability.Tool.Implementation.Command.Json` | [kuroe-host-ability-tool-implementation-command-json](kuroe-host-ability-tool-implementation-command-json.md) |
| 命令工具 | `Kuroe.Host.Ability.Tool.Implementation.Dotnet` | [kuroe-host-ability-tool-implementation-dotnet](kuroe-host-ability-tool-implementation-dotnet.md) |
| 命令工具 | `Kuroe.Host.Ability.Tool.Implementation.Git` | [kuroe-host-ability-tool-implementation-git](kuroe-host-ability-tool-implementation-git.md) |
| 工具实现 | `Kuroe.Host.Ability.Tool.Implementation.ContractTools` | [kuroe-host-ability-tool-implementation-contract-tools](kuroe-host-ability-tool-implementation-contract-tools.md) |
| 工具实现 | `Kuroe.Host.Ability.Tool.Implementation.File` | [kuroe-host-ability-tool-implementation-file](kuroe-host-ability-tool-implementation-file.md) |
| 工具实现 | `Kuroe.Host.Ability.Tool.Implementation.KuroeInfo` | [kuroe-host-ability-tool-implementation-kuroe-info](kuroe-host-ability-tool-implementation-kuroe-info.md) |
| 工具实现 | `Kuroe.Host.Ability.Tool.Implementation.Source` | [kuroe-host-ability-tool-implementation-source](kuroe-host-ability-tool-implementation-source.md) |
| 工具实现 | `Kuroe.Host.Ability.Tool.Implementation.Time` | [kuroe-host-ability-tool-implementation-time](kuroe-host-ability-tool-implementation-time.md) |