# 内置工具

内置工具按工具路径分组，路径段用 `/` 分隔。模型看到的函数名是路径中的 `/` 换成 `_`，如 `file/read/ReadFile` 对应 `file_read_ReadFile`。

| 路径           | 页面                       | 内容                                                                                                         |
| -------------- | -------------------------- | ------------------------------------------------------------------------------------------------------------ |
| 契约工具       | [契约工具](contract.md)    | 执行节点自动附加的交回、状态与上报工具                                                                       |
| `file`         | [文件](file.md)            | 读取、搜索、列出、取信息与写入、批量文本替换、移动、删除                                                     |
| `git`          | [git](git.md)              | 状态、差异、历史与筛选、路径排除、写操作预演、当前分支的暂存与提交、删除与清理、补丁应用、分支切换与合并变基 |
| `dotnet`       | [dotnet](dotnet.md)        | 环境查询、包查询、格式整理与校验、构建、测试、发布                                                           |
| `KuroeInfo`    | [KuroeInfo](kuroe-info.md) | 任务、执行、流程、目录与配置查询                                                                             |
| `source`       | [导出资料](source.md)      | 随产物导出的源码与文档查询                                                                                   |
| `GetLocalTime` | —                          | 当前系统时区与准确当地时间                                                                                   |

契约工具由引擎自动附加，见[契约工具](contract.md)。路径参数在调用前校验，路径基准与边界都是工具的工作路径；工作路径的模板可含路径变量，节点用 `ToolPorts` 映射这些变量，见[工具变量](../flow-definition.md#工具变量)。

命令模板工具写在 `.kuroe/tools.json`，不属于内置工具，见[工具配置](../tool-configuration.md#命令模板工具)。Console 内置助手的模式白名单见[内置助手](../../console/built-in-assistant.md)。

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
- `data.summary` 是可选的工具结果摘要，供快速阅读；结构化字段才是模型的主要依据。
- `errors` 是失败时的错误列表，保留全部错误。
- 每个工具定义都必须显式给出返回 schema，模型按 schema 读取 `data`。
- 工具成功结果只能是结构化 `data` 对象，文本摘要放在可选的 `data.summary`。
- 缺少返回 schema 的工具不能绑定为可调用函数。

执行过程记录里的工具条目仍给出调用摘要与执行耗时，工具结果部分记录 JSON。执行过程记录只在运行中可见，见[任务与执行](../../usage/tasks-and-execution.md#过程记录)。
