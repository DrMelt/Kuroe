# 宿主入口

上层结构见[项目结构](../index.md)。

```mermaid
flowchart TD
    Console["交互终端<br>Kuroe/Entry/Console"]
    Cli["命令行<br>Kuroe/Entry/Cli"]
    Server["服务端<br>Kuroe/Entry/Server"]
```

| 子域 | 项目 | 文件 |
| --- | --- | --- |
| 交互终端 | `Kuroe.Console` | [kuroe-console](console/kuroe-console.md) |
| 命令行 | `Kuroe.Cli` | [kuroe-cli](cli/kuroe-cli.md) |
| 服务端 | `Kuroe.Server` | [kuroe-server](server/kuroe-server.md) |
