# 模型接入

## 提供商与模型

提供商与模型保存在工作目录 `.kuroe/config/` 的 `catalog.json`，含明文凭据，不要提交。

- 提供商是模型的宿主，有名字、端点与凭据。
- 模型注册到提供商名下，由本地模型名引用。

每条模型有两个名字：

- 本地模型名：目录内的唯一名，`Runtime:Model` 与流程模型输入端口的取值都是它。
- 提供商模型名：请求提供商时实际发送的模型名。

同一提供商模型可以注册到多个提供商下，只要各条记录的本地模型名不同。注册时提供商模型名可以省略，省略时取本地模型名。`Runtime:Model` 选中的模型与流程里固定的模型名都必须是已注册的本地模型名。各入口的模型目录操作作用一致，完整菜单见[操作指南](../console/operation-guide.md)，完整命令见[命令行接口](../cli/command-line-interface.md)，接口见 [HTTP 接口](../server/http-api.md#目录与模型)。

目录文件中的模型条目以 `modelName` 保存本地模型名，以 `providerModelName` 保存提供商模型名，`providerName` 是归属的提供商。`contextLength` 表示模型上下文窗口，读取、导入与导出都保留原值，各入口不提供设置。`requestOptions` 是合并到 OpenAI 兼容请求体的 JSON 对象，读取、导入与导出都保留原值，各入口不提供设置。`tools` 数组并入请求体的现有工具，其余顶层键覆盖同名键或追加到顶层，`model`、`messages`、`stream`、`stream_options` 由客户端控制，出现时目录读取报错。

## 模型来源

Llm 节点的 `Parameters.Model` 写模型输入端口的名字，该端口的值由 `Bindings` 提供。节点必须声明这个输入端口，类型为 `Text`，不能是可选输入。标准写法是在流程里声明一个常量开始端口，在 `.kuroe/config/hostStartInputs.json` 里把它绑定到宿主输入 `MODEL`，表的结构见[宿主开始输入](../reference/host-start-inputs.md)。

```json
"Ports": [
  { "Name": "目标", "Type": "Text", "Mode": "Constant" },
  { "Name": "模型", "Type": "Text", "Mode": "Constant" }
]
```

```json
"Inputs": [{ "Name": "模型", "Type": "Text" }],
"Bindings": { "模型": "@模型" },
"Parameters": {
  "Model": "模型",
  "PromptInputs": []
}
```

`Runtime:Model` 的值在任务启动时写入流程，模型输入端口取到的是实际使用的本地模型名。开始端口名与节点的模型输入端口名不必相同，节点用 `Bindings` 取开始端口。需要在流程里固定模型时，把常量开始端口的 `Value` 写成模型名，该端口不进宿主开始输入表。值不是已注册的本地模型名时提交任务与启动执行时报错。图流程与 MAF 都按节点 `Model` 指定的输入端口取绑定值，MAF 的流程级 `MODEL_NAME` 只在节点模型输入来自它时生效。常量读取的完整来源见[流程定义](../reference/flow-definition.md#常量读取与常量输出)。

任务是模型的作用边界，任务启动后模型不再变化。`Runtime:Model` 的切换影响之后提交的任务。内置对话的模型切换行为见[内置助手](../console/built-in-assistant.md)。Llm 执行记录的请求次数、token 用量与上下文见[任务与执行](tasks-and-execution.md#用量)。

模型请求使用 Kuroe 进程的默认代理，系统代理、直连与自定义代理的配置见[设置](settings.md#网络代理)。