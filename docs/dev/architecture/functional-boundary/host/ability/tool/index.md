# 工具

上层结构见[执行能力](../index.md)。

```mermaid
flowchart TD
    Surface["工具面与工具配置<br>Kuroe/Engine/Host/Ability/Tool/{Surface,Json}"]
    FileAccess["文件访问<br>Kuroe/Engine/Host/Ability/Tool/FileAccess"]
    CommandTools["命令工具<br>Kuroe/Engine/Host/Ability/Tool/Implementation/{Command,Dotnet,Git}"]
    Implementation["工具实现<br>Kuroe/Engine/Host/Ability/Tool/Implementation/{ContractTool,File,KuroeInfo,Source,Time,ToolSchema}"]
    FileAccess --> Surface
    CommandTools --> Surface
    CommandTools --> FileAccess
    Implementation --> Surface
    Implementation --> FileAccess
```

| 子域 | 项目 | 文件 |
| --- | --- | --- |
| 工具面契约 | `Kuroe.Host.Ability.Tool.Surface.Contract` | [kuroe-host-ability-tool-surface-contract](kuroe-host-ability-tool-surface-contract.md) |
| 工具面装配 | `Kuroe.Host.Ability.Tool.Surface` | [kuroe-host-ability-tool-surface](kuroe-host-ability-tool-surface.md) |
| 工具配置 | `Kuroe.Host.Ability.Tool.Json` | [kuroe-host-ability-tool-json](kuroe-host-ability-tool-json.md) |
| 文件访问 | `Kuroe.Host.Ability.Tool.FileAccess.Contract` | [kuroe-host-ability-tool-file-access-contract](kuroe-host-ability-tool-file-access-contract.md) |
| 文件访问 | `Kuroe.Host.Ability.Tool.FileAccess` | [kuroe-host-ability-tool-file-access](kuroe-host-ability-tool-file-access.md) |
| 命令工具 | `Kuroe.Host.Ability.Tool.Implementation.Command.Contract` | [kuroe-host-ability-tool-implementation-command-contract](kuroe-host-ability-tool-implementation-command-contract.md) |
| 命令工具 | `Kuroe.Host.Ability.Tool.Implementation.Command` | [kuroe-host-ability-tool-implementation-command](kuroe-host-ability-tool-implementation-command.md) |
| 命令工具 | `Kuroe.Host.Ability.Tool.Implementation.Command.Json` | [kuroe-host-ability-tool-implementation-command-json](kuroe-host-ability-tool-implementation-command-json.md) |
| 命令工具 | `Kuroe.Host.Ability.Tool.Implementation.Dotnet` | [kuroe-host-ability-tool-implementation-dotnet](kuroe-host-ability-tool-implementation-dotnet.md) |
| 命令工具 | `Kuroe.Host.Ability.Tool.Implementation.Git` | [kuroe-host-ability-tool-implementation-git](kuroe-host-ability-tool-implementation-git.md) |
| 工具实现 | `Kuroe.Host.Ability.Tool.Implementation.ContractTool` | [kuroe-host-ability-tool-implementation-contract-tool](kuroe-host-ability-tool-implementation-contract-tool.md) |
| 工具实现 | `Kuroe.Host.Ability.Tool.Implementation.File` | [kuroe-host-ability-tool-implementation-file](kuroe-host-ability-tool-implementation-file.md) |
| 工具实现 | `Kuroe.Host.Ability.Tool.Implementation.KuroeInfo` | [kuroe-host-ability-tool-implementation-kuroe-info](kuroe-host-ability-tool-implementation-kuroe-info.md) |
| 工具实现 | `Kuroe.Host.Ability.Tool.Implementation.Source` | [kuroe-host-ability-tool-implementation-source](kuroe-host-ability-tool-implementation-source.md) |
| 工具实现 | `Kuroe.Host.Ability.Tool.Implementation.Time` | [kuroe-host-ability-tool-implementation-time](kuroe-host-ability-tool-implementation-time.md) |
| 工具实现 | `Kuroe.Host.Ability.Tool.Implementation.ToolSchema` | [kuroe-host-ability-tool-implementation-tool-schema](kuroe-host-ability-tool-implementation-tool-schema.md) |