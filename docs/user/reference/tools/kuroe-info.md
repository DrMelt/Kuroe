# KuroeInfo

`KuroeInfo` 是只读查询工具组，读取当前状态并交回结构化 JSON，不产生状态改动。凭据不交给模型，目录工具只报凭据是否已设置。

## 函数

| 函数 | 参数 | 作用 |
| --- | --- | --- |
| `KuroeInfo/ListTasks` | 无 | 列出最近 50 个用户任务：编号、标题、状态、节点进度、执行数与最近活动时间 |
| `KuroeInfo/GetTask` | `taskId` 必填 | 查看任务详情：标题、状态、流程信息、开始输入、待处理步骤与最近 20 个执行概况 |
| `KuroeInfo/GetExecution` | `executionId` 必填 | 查看执行详情：步骤、状态、时间、执行器摘要字段、输入、失败说明与最近 10 条过程记录 |
| `KuroeInfo/GetCatalog` | 无 | 查看提供商、端点、凭据是否已设置、已注册模型的本地名与提供商模型名、当前模型 |
| `KuroeInfo/ListFlows` | 无 | 列出全部已注册流程模板：流程名、引擎、执行节点标签与说明 |
| `KuroeInfo/GetFlow` | `flowName` 必填，`engine` 可选 | 查看指定流程的展开节点表：开始端口、分组与步骤（含模型、节点类型、属性、来源绑定与输入输出）；未给 `engine` 时列出全部实现 |
| `KuroeInfo/GetConfig` | 无 | 查看生效配置：各节设置项的生效值与来源标记 |
| `KuroeInfo/ListTools` | 无 | 列出内置助手各模式放行的路径前缀与配置的命令工具 |

## 行为

- 任务与执行查询只覆盖用户任务，内置助手的会话不出现。
- `GetTask` 的任务键可用完整键或唯一匹配的末尾短键；`GetExecution` 的执行号是正整数。
- 执行详情给出执行器摘要字段，当前 Llm 为请求次数、token 用量与上下文，含义与展示规则见[任务与执行](../../usage/tasks-and-execution.md#用量)。
- 过程记录的条数与可见范围见[任务与执行](../../usage/tasks-and-execution.md#过程记录)。

## 输出上限

| 对象 | 上限与截断标记 |
| --- | --- |
| 任务列表 | 最多返回最近 50 个任务；`totalTasks` 与 `truncated` 给出截断前总数与截断标记 |
| 任务详情 | 最多返回最近 20 个执行；`totalExecutions` 与 `executionsTruncated` 给出截断前总数与截断标记 |
| 开始输入与执行输入 | 超过长度上限时截断并带 `truncated` |
| 待处理提问 | 截断时带 `questionTruncated` |
| 失败说明 | 截断时带 `failureTruncated` |
| 过程记录条目 | 截断时带 `truncated`；`payload` 截断时带 `payloadTruncated` |
| 过程记录 | `dropped` 给出未返回的较早条目数 |

每条过程记录给出 `format` 与 `payload`，载荷可能包含敏感数据。

`ListTools` 随内置助手装配加入工具注册表，Console 与 Server 都装配内置助手，CLI 不装配。它列出助手各模式的白名单与 `.kuroe/config/tools.json` 声明的命令工具；MCP 服务声明的工具只在执行时动态发现，不在列表中显示。工具注册后，任何放行 `KuroeInfo` 路径的执行都可能调用它，不只限助手会话。见[内置助手](../../console/built-in-assistant.md#工具白名单)与[工具配置](../tool-configuration.md#mcp-服务)。