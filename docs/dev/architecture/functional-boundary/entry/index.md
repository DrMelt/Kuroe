# 宿主入口

上层结构见[项目结构](../index.md)。

```mermaid
flowchart TD
    Console["交互终端<br>Kuroe.Console"]
    ConsoleTui["全屏交互终端<br>Kuroe.ConsoleTui"]
    Cli["命令行<br>Kuroe.Cli"]
```

| 子域 | 项目 | 文件 |
| --- | --- | --- |
| 交互终端 | `Kuroe.Console` | [kuroe-console](console/kuroe-console.md) |
| 全屏交互终端 | `Kuroe.ConsoleTui` | [kuroe-console-tui](console-tui/kuroe-console-tui.md) |
| 命令行 | `Kuroe.Cli` | [kuroe-cli](cli/kuroe-cli.md) |