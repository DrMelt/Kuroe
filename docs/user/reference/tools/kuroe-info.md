# KuroeInfo

`KuroeInfo` 是只读查询工具组，读取当前状态并交回结构化 JSON，不产生状态改动。凭据不交给模型，目录工具只报凭据是否已设置。

## 函数

| 函数                     | 参数               | 作用                                                                         |
| ------------------------ | ------------------ | ---------------------------------------------------------------------------- |
| `KuroeInfo/ListTasks`    | 无                 | 列出最近 50 个用户任务：编号、标题、状态、节点进度与执行数                   |
| `KuroeInfo/GetTask`      | `taskId` 必填      | 查看任务详情：目标、流程、执行节点状态、可恢复标记与最近 20 个执行           |
| `KuroeInfo/GetExecution` | `executionId` 必填 | 查看执行详情：请求次数、token 用量、上下文、恢复数据与最近 10 条过程记录     |
| `KuroeInfo/GetCatalog`   | 无                 | 查看提供商、端点、凭据是否已设置、已注册模型的本地名与提供商模型名、当前模型 |
| `KuroeInfo/ListFlows`    | 无                 | 列出全部已注册流程模板：流程名、引擎、执行节点路径与说明                           |
| `KuroeInfo/GetFlow`      | `flowName` 必填，`engine` 可选 | 查看指定流程的展开节点表：模型、节点类型名与要求。未给 `engine` 时列出全部实现 |
| `KuroeInfo/GetConfig`    | 无                 | 查看生效配置：各节设置项的生效值与来源标记                                   |
| `KuroeInfo/ListTools`    | 无                 | 列出内置对话各模式放行的路径前缀与配置的命令工具                             |

## 行为

任务与执行查询只覆盖用户任务，内置助手的会话不出现。`GetTask` 的任务键可用完整键或末尾 8 位。`GetExecution` 的执行号是正整数。执行详情给出请求次数、token 用量、上下文、恢复数据与继续来源，含义与展示规则见[任务与执行](../../usage/tasks-and-execution.md#用量)。过程记录的条数与可见范围见[任务与执行](../../usage/tasks-and-execution.md#过程记录)。

`ListTasks` 最多返回最近 50 个任务，`GetTask` 最多返回最近 20 个执行。任务列表的 `totalTasks` 与 `truncated`、任务详情的 `totalExecutions` 与 `executionsTruncated` 给出截断前总数与截断标记。开始输入与执行输入超过长度上限时截断并带 `truncated`，待处理提问截断时带 `questionTruncated`，失败说明截断时带 `failureTruncated`，过程记录条目截断时带 `truncated`，载荷截断时带 `payloadTruncated`。每条过程记录给出 `format` 与 `payload`，载荷可能包含敏感数据。过程记录的 `dropped` 给出未返回的较早条目数。

`ListTools` 只在 Console 内置助手中提供，列出对话各模式的白名单与 `.kuroe/config/tools.json` 声明的命令工具，见[内置助手](../../console/built-in-assistant.md)。