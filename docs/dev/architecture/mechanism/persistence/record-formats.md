# 记录格式与归属

记录格式按职责分为两层：内核定义存档文档、记录契约与映射，流程实现与执行器项目解释各自的片段与载荷。存档文档与流程片段遵循[编解码边界](codec-boundary.md)的通用约定；执行数据的报告、自定义数据、恢复数据与 MAF 检查点使用各自的 JSON 绑定。

## 内核定义与映射

| 记录部分 | 保存位置 | 定义与映射 | 页面 |
| --- | --- | --- | --- |
| 存档文档 | 文件根对象 | `Kuroe.Kernel.TaskModel.Persistence.Serialization.Contract` 定义形状与映射，`Kuroe.Kernel.TaskModel.Persistence.Serialization.Json` 负责 JSON 文本 | [存档文档](archive-document.md) |
| 流程记录 | `Task.Flow` | `Kuroe.Kernel.TaskModel.Record.Contract` 定义记录契约，`Kuroe.Kernel.TaskModel.Persistence.Serialization.Contract` 定义文档形状 | [流程记录片段](flow-record.md) |
| 执行记录 | `Task.Executions` | `Kuroe.Kernel.Execution.Record.Contract` 定义记录形状，`Kuroe.Kernel.TaskModel.Persistence.Serialization.Contract` 映射文档字段 | [执行记录](execution-record.md) |
| 执行数据 | `Task.Executions[].Data` | `Kuroe.Kernel.Execution.Contract` 定义载荷形状与数据聚合，文档形状由序列化契约给出 | [执行数据](execution-data.md) |
| 任务记录条目 | `Task.RecordEntries` | 条目契约由 `Kuroe.Kernel.Execution.Contract` 给出，记录模型由 `Kuroe.Kernel.TaskModel.Record.Contract` 承载，文档形状由序列化契约定义，格式名与载荷由写入项目给出 | [任务记录条目](task-record-entry.md) |

## 实现自带格式

| 记录部分 | 保存位置 | 格式归属 | 页面 |
| --- | --- | --- | --- |
| 图流程片段 | `Task.Flow.Definition`、`Task.Flow.State` | `Kuroe.Flow.Persistence.Serialization.Graph` | [图流程片段](graph-flow-record.md) |
| MAF 流程片段 | `Task.Flow.Definition`、`Task.Flow.State` | `Kuroe.Maf.Persistence` | [MAF 流程片段](maf-flow-record.md) |
| MAF 运行期检查点 | `Task.Flow.State.CheckpointData` | `Kuroe.Maf.Control` | [MAF 运行期检查点](maf-checkpoint.md) |
| 代码流程片段 | `Task.Flow.Definition`、`Task.Flow.State` | `Kuroe.CodeFlow.Persistence` | [代码流程片段](code-flow-record.md) |
| 执行数据的载荷 | `Task.Executions[].Data.Report`、`Task.Executions[].Data.Custom`、`Task.Executions[].Data.Restore` | 各执行器项目负责格式名与负载编码 | [执行数据](execution-data.md) |
