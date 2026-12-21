# 存档文档

存档文档由通用任务字段、任务记录条目、流程记录与执行记录组成。通用文档由内核定义并映射，流程实现只提供自有的定义与状态片段，执行器只提供执行数据中报告、自定义数据与恢复数据的格式与负载。字段形状、记录格式与负责项目见[记录格式与归属](record-formats.md)；字段读写遵循[编解码边界](codec-boundary.md)。

## 存档内容

- 通用任务字段：任务身份、保存时刻、生命周期与完成事实。
- 任务记录条目：`Task.RecordEntries` 保存任务级与执行级过程记录，是过程记录的唯一持久化来源，恢复后仍可查看，见[任务记录条目](task-record-entry.md)。
- 流程记录：`Task.Flow` 保存流程身份、流程定义记录与流程状态记录，写入时映射为 `Name`、`Kind`、`Implementation` 与 `Definition`、`State` 两段 JSON 片段。流程身份在 `Kuroe.Kernel.TaskModel.Contract` 定义，决定恢复时选中的流程实现；流程片段由认领身份的流程编解码器解释，见[流程记录片段](flow-record.md)。
- 执行记录：由任务域从执行快照捕获，流程实现不捕获执行记录，见[执行记录](execution-record.md)。最终产出不落存档，按执行输出状态与执行请求的输出端口计算，见[执行模型](../execution.md#执行结果)。

## 根对象

| 字段 | 类型 | 说明 |
| --- | --- | --- |
| `Version` | 整数 | 当前为 30，读取只接受当前版本，其他版本返回 `Record.Version` |
| `Task` | 对象 | 任务存档主体，必填 |

## 任务字段

| 字段 | 类型 | 说明 |
| --- | --- | --- |
| `Identity` | 对象 | 任务身份，必填 |
| `SavedAt` | 时间文本 | 保存时刻；省略或为 null 时读取取 `Identity.LastActivityAt` |
| `Lifecycle` | 字符串 | 任务控制状态：`Active`、`Paused` 或 `Terminated` |
| `Completed` | 布尔 | 是否已完成 |
| `RecordEntries` | 数组 | 任务记录条目，必填，空集合写出 `[]` |
| `Flow` | 对象 | 流程记录，必填 |
| `Executions` | 数组 | 执行记录，见[执行记录](execution-record.md)；写出始终为数组，空集合写出 `[]`；读取省略或为 null 时为空集合 |

`Identity` 由 `Id`、`Title`、`CreatedAt` 与 `LastActivityAt` 组成。`Id` 是 32 位十六进制任务键，`Title` 是非空白标题，两个时刻字段使用时间文本。

`Flow` 由 `Name`、`Kind`、`Implementation`、`Definition` 与 `State` 五个必填字段组成。`Name` 是流程名，`Kind` 是流程种类，`Implementation` 是实现标识，读取时三者都要求非空白；`Definition` 与 `State` 是流程实现写出的两段 JSON 片段，读取时交给认领该身份的流程记录编解码器解释。流程片段规则见[流程记录片段](flow-record.md)。

## 读取规则

读取先检查版本，版本不符返回 `Record.Version`。JSON 文本错误、缺少版本、缺少必需字段或出现未定义字段都返回 `Record.Format`。编解码错误经返回值报告，不穿透 `FormatException`。
