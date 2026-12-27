# 模型接入

本文说明模型目录、模型在流程中的取值来源与模型的作用边界。模型目录的操作入口见[操作指南](../console/operation-guide.md#模型与提供商)、[命令行接口](../cli/command-line-interface.md)与 [HTTP 接口](../server/http-api.md#目录与模型)。

## 提供商与模型

提供商与模型保存在工作目录 `.kuroe/config/catalog.json`，含明文凭据，不要提交。

- 提供商是模型的宿主，有名称、端点与凭据。
- 模型注册到提供商名下，由本地模型名引用。
- 同一提供商模型可以注册到多个提供商下，只要各条记录的本地模型名不同。
- 注册时提供商模型名可以省略，省略时取本地模型名。

| 名称 | 含义 |
| --- | --- |
| 本地模型名 | 目录内的唯一名，`Runtime:Model` 与流程模型输入端口的取值都是它 |
| 提供商模型名 | 请求提供商时实际发送的模型名 |

### 目录文件字段

| 字段 | 含义 |
| --- | --- |
| `modelName` | 本地模型名 |
| `providerModelName` | 提供商模型名 |
| `providerName` | 归属的提供商 |
| `contextLength` | 模型上下文窗口，读取、导入与导出都保留原值，各入口不提供设置 |
| `requestOptions` | 合并到 OpenAI 兼容请求体的 JSON 对象，读取、导入与导出都保留原值，各入口不提供设置 |

`requestOptions` 中的 `tools` 数组并入请求体的现有工具，其余顶层键覆盖同名键或追加到顶层。`model`、`messages`、`stream` 与 `stream_options` 由客户端控制，出现时目录读取报错。

## 流程中的模型

Llm 节点的 `Parameters.Model` 写模型输入端口的名字，该端口的值由 `Bindings` 提供。节点必须声明这个输入端口，类型为 `Text`，不能是可选输入。标准写法是在流程里声明常量开始端口，在 `.kuroe/config/hostStartInputs.json` 里绑定到宿主输入 `MODEL`，表的结构见[宿主开始输入](../reference/host-start-inputs.md)。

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

- `Runtime:Model` 的值在任务启动时通过宿主开始输入 `MODEL` 提供给绑定端口，模型输入端口取到实际使用的本地模型名；未绑定 `MODEL` 的图流程不会自动取得当前模型。
- 开始端口名与节点的模型输入端口名不必相同，节点用 `Bindings` 取开始端口。
- 需要在流程里固定模型时，把常量开始端口的 `Value` 写成模型名，该端口不进宿主开始输入表。
- 值不是已注册的本地模型名时，提交任务与启动执行时报错。
- 图流程与 MAF 都按节点 `Model` 指定的输入端口取绑定值，MAF 的流程级 `MODEL_NAME` 只在节点模型输入来自它时生效，需要模型且未给值时由当前模型补齐；未选择模型时提交失败。
- 常量读取的完整来源见[流程定义](../reference/flow-definition.md#常量读取与常量输出)。

## 模型边界

任务是模型的作用边界，任务启动后模型不再变化。`Runtime:Model` 的切换只影响之后提交的任务与之后新建的内置助手会话，已有助手会话保持建立时的模型，见[内置助手](../console/built-in-assistant.md#会话)。

模型请求使用 Kuroe 进程的默认代理，系统代理、直连与自定义代理的配置见[设置](settings.md#网络代理)。Llm 执行记录的请求次数、token 用量与上下文见[任务与执行](tasks-and-execution.md#用量)。