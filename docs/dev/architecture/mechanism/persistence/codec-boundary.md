# 编解码边界

存档文档由 `Kuroe.Kernel.TaskModel.Persistence.Serialization.Contract` 定义形状、字段映射与格式版本，流程片段由 `IFlowRecordCodec` 解释，中央序列化不按流程种类分支。`Kuroe.Kernel.TaskModel.Persistence.Serialization.Json` 负责文档与 JSON 文本互转。

## 通用读写约定

JSON 绑定对所有存档文档与流程片段使用同一套约定：

- 属性名按 PascalCase 写出，读取不区分大小写。
- 允许注释与尾随逗号，拒绝未定义字段。
- 枚举按字符串读写，写出省略 null 字段。
- 存档文档由 `TaskRecordJson` 写出缩进；流程片段由各流程编解码器写成 `JsonElement`，最终随存档文档一起缩进输出。
- 文本按 UTF-8 无 BOM 写出。最终存档中的非 ASCII 字符、执行数据的载荷文本与流程检查点负载都按原字符写出，读取不受书写形式影响。
- 读取先检查版本，再映射字段并拒绝非法字段。

## 扩展方式

流程片段的选择与认领规则见[流程记录片段](flow-record.md)。新增流程实现提供自己的定义记录、状态记录、种类常量与编解码器即可，不修改中央序列化项目；记录项目与编解码项目注册到宿主时与 `FlowProvider` 并列，需要进入流程目录的实现另注册模板来源，见[新增流程实现与扩展点](../extensions.md)。编解码端口 `IFlowRecordCodec` 与 `FlowRecordData` 位于 `Kuroe.Kernel.TaskModel.Record.Contract`。
