# 安装与运行

## 环境要求

目标机需要 .NET 10 运行时，Kuroe.Server 还需要 ASP.NET Core 10 运行时。Kuroe.Console 要求可读键盘的交互终端，输入或输出被重定向时拒绝启动。

## 安装

从 release 页面下载编译产物压缩包，解压到任意目录。压缩包内含 `Kuroe.Console.dll`、`Kuroe.Cli.dll` 与 `Kuroe.Server.dll`。

## 运行入口

| 入口          | 用途                               |
| ------------- | ---------------------------------- |
| Kuroe.Console | 交互终端、内置助手与任务浏览       |
| Kuroe.Cli     | 脚本与 CI 的一次性调用             |
| Kuroe.Server  | HTTP JSON 接口与 SSE 事件流，供多端接入 |

Console 的页面与操作见[操作指南](../console/operation-guide.md)，CLI 的命令见[命令行接口](../cli/command-line-interface.md)，Server 的入口与日志见 [Kuroe.Server](../server/index.md)，接口见 [HTTP 接口](../server/http-api.md)。

三个入口都支持 `-d` 与 `-h`，`-h` 打印用法，参数错误以非零退出码结束。CLI 与 Server 省略 `-d` 时用启动进程的当前目录；Console 给出 `-r` 时连接远程服务端地址，否则给出 `-d` 时使用该工作目录，`-d` 与 `-r` 都省略时启动选择页先让选择工作目录或连接服务器。Server 另有 `--url` 指定监听地址，省略时取环境变量 `KUROE_SERVER_URL`，再缺省为 `http://127.0.0.1:9680`。

## 工作目录

`-d` 给出工作目录，其下的 `.kuroe/config/` 存放以下配置文件：

| 文件                   | 内容                                                                 |
| ---------------------- | -------------------------------------------------------------------- |
| `settings.json`        | 偏好设置，见[设置](settings.md)                                          |
| `catalog.json`         | 提供商、模型及其凭据，含明文凭据，不要提交                           |
| `*.node.json`          | 节点库，可在任意层级，见[流程定义](../reference/flow-definition.md)       |
| `*.flow.json`          | 任务流程模板，可在任意层级，见[流程定义](../reference/flow-definition.md) |
| `hostStartInputs.json` | 宿主开始输入表，见[宿主开始输入](../reference/host-start-inputs.md)       |
| `tools.json`           | 命令模板工具，见[工具配置](../reference/tool-configuration.md#命令模板工具)    |

三个入口的命令与接口里的文件参数相对该工作目录解析，与启动时的进程当前目录无关。

每次提交任务在工作目录的 `.kuroe/tasks/` 下建立任务目录，任务数据的保存与多实例行为见[任务与执行](tasks-and-execution.md)。

内置助手的会话保存在工作目录的 `.kuroe/assistant/records/` 下，与用户任务分开存档并各自持有租约，见[任务与执行](tasks-and-execution.md#助手会话)。

Kuroe.Server 的运行日志在 `.kuroe/logs/server.log`，见 [Kuroe.Server](../server/index.md#日志)。

`.kuroe/config/` 下任意层级的 `.node.json` 与 `.flow.json` 以及 `tools.json` 含命令执行声明，来源不可信的工作目录不要直接运行，见[安全与权限](security-and-permissions.md)。
