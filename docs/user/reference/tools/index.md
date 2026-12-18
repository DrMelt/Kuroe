# 内置工具

内置工具按工具路径分组，路径段用 `/` 分隔。模型看到的函数名是路径中的 `/` 换成 `_`，如 `file/read/ReadFile` 对应 `file_read_ReadFile`。

| 路径           | 页面                       | 内容                                                                                                         |
| -------------- | -------------------------- | ------------------------------------------------------------------------------------------------------------ |
| 契约工具       | [契约工具](contract.md)    | 执行节点自动附加的交回、状态与上报工具                                                                       |
| `file`         | [文件](file.md)            | 读取、搜索、列出、取信息与写入、批量文本替换、移动、删除                                                     |
| `git`          | [git](git.md)              | 状态、差异、历史与筛选、路径排除、写操作预演、当前分支的暂存与提交、删除与清理、补丁应用、分支切换与合并变基 |
| `dotnet`       | [dotnet](dotnet.md)        | 环境查询、包查询、格式整理与校验、构建、测试与覆盖率、发布                                                   |
| `KuroeInfo`    | [KuroeInfo](kuroe-info.md) | 任务、执行、流程、目录、配置与工具面查询                                                                     |
| `source`       | [导出资料](source.md)      | 随产物导出的源码与文档查询                                                                                   |
| `GetLocalTime` | —                          | 当前系统时区与准确当地时间                                                                                   |
| `GetToolSchema` | —                         | 查询当前执行可用工具的返回 JSON Schema                                                                       |

契约工具由引擎自动附加，见[契约工具](contract.md)。路径参数在调用前校验，路径基准与边界都是工具的工作路径；工作路径的模板可含路径变量，节点用 `ToolPorts` 映射这些变量，见[工具变量](../flow-definition.md#工具变量)。

命令模板工具写在 `.kuroe/config/tools.json`，不属于内置工具，见[工具配置](../tool-configuration.md#命令模板工具)。Console 内置助手的模式白名单见[内置助手](../../console/built-in-assistant.md)。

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

- `ok` 表示调用是否成功。
- `elapsedSeconds` 是工具调用体的执行耗时，单位为秒。
- `data` 是工具的业务数据，形状由该工具的返回 schema 描述。
- `errors` 是失败时的错误列表，保留全部错误。
- 每个工具定义都必须显式给出返回 schema，缺少返回 schema 的工具不能绑定为可调用函数。
- 工具成功结果只有结构化 `data` 对象，不存在独立的文本摘要字段。
- 模型侧工具声明提供自身的返回 JSON Schema。模型也可调用 `GetToolSchema` 按工具路径或模型调用名查询指定工具的返回 JSON Schema。
- `GetToolSchema` 由 Llm 节点自动附上，不受节点 `Tools` 白名单限制，只能查询当前执行可用的工具。

执行过程记录里的工具条目给出调用摘要，工具结果作为结构化载荷记录。执行过程记录随任务存档保留，Console 与 KuroeInfo 可查，CLI 只输出警告与错误级条目，见[任务与执行](../../usage/tasks-and-execution.md#过程记录)。
