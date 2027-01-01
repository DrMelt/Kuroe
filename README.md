# Kuroe

Kuroe 是流程驱动的任务运行器。

| 入口 | 用途 |
| --- | --- |
| Kuroe.Console | 交互终端，浏览任务、等待输入与批准，带内置助手 |
| Kuroe.Cli | 一次性命令，进程退出即结束 |
| Kuroe.Server | HTTP JSON 与事件流网络接口，供多端接入 |
| Kuroe.EventGateway | 实验性 GitHub、GitLab、Forgejo 与 Gitea 事件入口，触发任务 |

## 快速开始

目标机需要 .NET 10 运行时，Kuroe.Server 与 Kuroe.EventGateway 还需要 ASP.NET Core 10 运行时。从 release 下载压缩包解压后，在产物目录执行：

```powershell
dotnet Kuroe.Cli.dll example add 快速开始 -d <工作目录>
dotnet Kuroe.Console.dll -d <工作目录>
```

示例只在工作目录没有 `.kuroe/config` 配置目录时创建。完整步骤见[快速开始](docs/user/quick-start.md)。

## 文档

- [使用文档](docs/user/index.md)
- [开发文档](docs/dev/index.md)
- [开发规范](docs/standards/index.md)

## 许可

AGPL-3.0-only，见 [LICENSE](LICENSE)。
