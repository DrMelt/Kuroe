# Kuroe

Kuroe 是流程驱动的任务运行器。


| 入口          | 用途                                           |
| ------------- | ---------------------------------------------- |
| Kuroe.Console | 交互终端，浏览任务、等待输入与批准，带内置助手 |
| Kuroe.Cli     | 一次性命令，进程退出即结束                     |

## 快速开始

目标机需要 .NET 10 运行时。从 release 下载压缩包解压后，在产物目录执行：

```powershell
dotnet Kuroe.Cli.dll example add 快速开始 -d <工作目录>
dotnet Kuroe.Console.dll -d <工作目录>
```

示例只在工作目录没有 `.kuroe` 配置目录时创建。完整步骤见[快速开始](docs/user/quick-start.md)。

## 文档

- [使用文档](docs/user/index.md)
- [开发文档](docs/dev/index.md)
- [开发规范](docs/standards/index.md)

## 许可

AGPL-3.0-only，见 [LICENSE](LICENSE)。