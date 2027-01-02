# 内置工具

内置工具按工具路径分组，路径段用 `/` 分隔。模型看到的函数名是路径中的 `/` 换成 `_`，如 `file/read/ReadFile` 对应 `file_read_ReadFile`。

| 路径 | 页面 | 内容 |
| --- | --- | --- |
| 契约工具 | [契约工具](contract.md) | 执行节点自动附加的交回、状态与上报工具 |
| `file` | [文件](file.md) | 读取、搜索、列出、取信息与写入、批量文本替换、移动、删除 |
| `git` | [git](git.md) | 状态、差异、历史与筛选、路径排除、写操作预演、当前分支的暂存与提交、删除与清理、补丁应用、分支切换与合并变基 |
| `github` | [GitHub](github.md) | GitHub App 安装身份读写仓库、Issue、拉取请求、评论与 Check Run，按 `github.json` 启用 |
| `gitlab` | [GitLab](gitlab.md) | GitLab 访问令牌读写项目、Issue、评论与合并请求，按 `gitlab.json` 启用 |
| `forgejo` | [Forgejo](forgejo.md) | Forgejo 访问令牌读写仓库、Issue、评论、拉取请求与提交状态，按 `forgejo.json` 启用 |
| `gitea` | [Gitea](gitea.md) | Gitea 访问令牌读写仓库、Issue、评论、拉取请求与提交状态，按 `gitea.json` 启用 |
| `dotnet` | [dotnet](dotnet.md) | 环境查询、包查询、格式整理与校验、构建、测试与覆盖率、发布 |
| `KuroeInfo` | [KuroeInfo](kuroe-info.md) | 任务、执行、流程、目录与配置查询 |
| `source` | [导出资料](source.md) | 随产物导出的源码与文档查询 |
| `GetLocalTime` | — | 当前系统时区与准确当地时间 |
| `GetToolSchema` | — | 查询当前执行可用工具的返回 JSON Schema |
| `ListAvailableTools` | — | 列出当前执行可调用工具：路径、调用名、说明与输入参数名 |

契约工具由引擎自动附加，见[契约工具](contract.md)。路径参数在调用前校验，路径基准与边界都是工具的工作路径；工作路径的模板可含路径变量，节点用 `ToolPorts` 映射这些变量，见[工具变量](../flow-definition.md#工具变量)。

命令模板工具写在 `.kuroe/config/tools.json`，不属于内置工具，见[工具配置](../tool-configuration.md#命令模板工具)。MCP 服务写在 `.kuroe/config/mcp.json`，工具路径为 `mcp/<服务名>/<工具名>`，由 Llm 节点按白名单在执行时动态发现，不在内置工具列表中显示，见[工具配置](../tool-configuration.md#mcp-服务)。内置助手的模式与工具清单见[内置助手](../../console/built-in-assistant.md#工具白名单与工具清单)。

## 返回 JSON

每次工具执行完成并交回结果时，结果是一个 JSON 对象。

成功：

```json
{
  "ok": true,
  "elapsedSeconds": 0.82,
  "data": {}
}
```

失败：

```json
{
  "ok": false,
  "elapsedSeconds": 0.82,
  "errors": [
    {
      "code": "Tool.Argument",
      "message": "缺少参数 path。"
    }
  ]
}
```

| 字段 | 含义 |
| --- | --- |
| `ok` | 调用是否成功 |
| `elapsedSeconds` | 工具调用的执行耗时，单位为秒 |
| `data` | 工具的业务数据，形状由该工具的返回 schema 描述 |
| `errors` | 失败时的错误列表，保留全部错误 |

- 每个工具定义都必须显式给出返回 schema，缺少返回 schema 的工具不能绑定为可调用函数。
- 工具成功结果只有结构化 `data` 对象，不存在独立的文本摘要字段。
- 模型侧工具声明提供自身的返回 JSON Schema。模型也可调用 `GetToolSchema` 按工具路径或模型调用名查询指定工具的返回 JSON Schema。
- `GetToolSchema` 与 `ListAvailableTools` 由 Llm 节点自动附上，不受节点 `Tools` 白名单限制，只能读取当前执行可用的工具。

执行过程记录里的工具条目给出调用摘要，工具结果作为结构化载荷记录。执行过程记录随任务存档保留，Console 与 KuroeInfo 可查，CLI 只输出警告与错误级条目，见[任务与执行](../../usage/tasks-and-execution.md#过程记录)。
