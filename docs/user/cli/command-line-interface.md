# 命令行接口

Kuroe.Cli 是一次性命令行入口：每次调用完成一个操作后退出，不保留进程内状态。CLI 不提供内置助手。产物与工作目录见[安装与运行](../usage/install-and-run.md)。

## 运行

在产物目录执行：

```powershell
dotnet Kuroe.Cli.dll <命令> [-d <工作目录>]
```

- `-d` 省略时使用进程当前目录。
- `-h` 打印用法；参数错误以非零退出码结束。
- CLI 不读取 stdin，也不显示交互提示。
- 参数值以连字符开头时用 `--` 结束选项解析，如 `flow add -- -流程.flow.json`，全局选项写在 `--` 之前。
- 解析失败时用法写 stderr，stdout 只承载命令结果。

## 命令

| 命令                                                        | 说明                               |
| ----------------------------------------------------------- | ---------------------------------- |
| `run --flow <流程> [--engine <实现>] [--title <标题>] --input <端口>=<值>...` | 提交任务并在本进程内执行到结束 |
| `flow list`                                                 | 列出流程变体、引擎与规模           |
| `flow show <流程> [--engine <实现>]`                        | 打印流程字段与节点树               |
| `flow add <文件>`                                           | 安装节点库或流程文件到 `.kuroe/config`，同名文件覆盖 |
| `example list`                                              | 列出内置示例                       |
| `example add <示例>`                                        | 在工作目录没有配置时创建示例文件   |
| `model list`                                                | 列出已注册模型并标记当前模型       |
| `model use <模型>`                                          | 切换模型，要求已注册               |
| `model none`                                                | 取消模型选择                       |
| `model add <本地模型名> <提供商> [提供商模型名]`            | 把模型注册到提供商                 |
| `model rm <模型>`                                           | 注销模型，是当前模型时一并取消选择 |
| `provider list`                                             | 列出提供商                         |
| `provider add <名> <端点> [凭据]`                           | 新增提供商                         |
| `provider key <名> [凭据]`                                  | 更换提供商凭据                     |
| `provider rm <名>`                                          | 删除提供商，仍被模型引用时拒绝     |
| `catalog list`                                              | 列出提供商与模型                   |
| `catalog export <文件>`                                     | 导出目录，凭据替换为占位符         |
| `catalog import <文件>`                                     | 合并导入目录，已有条目不受影响     |
| `config list`                                               | 打印生效配置与来源                 |
| `config set <路径> <值>`                                    | 写入用户层设置                     |
| `config unset <路径>`                                       | 删除用户层中的该项                 |

`flow`、`model`、`provider`、`catalog`、`config` 不带子命令时分别列出流程、当前模型、提供商、目录与配置。`example` 不带子命令时列出内置示例。

- `provider add` 与 `provider key` 的凭据参数省略时，读环境变量 `KUROE_PROVIDER_KEY`。
- 凭据写在命令行会进入 shell 历史，脚本与 CI 中优先用环境变量。

## run

`run` 在一个进程内完成提交与推进：

1. 按流程提交任务。开始端口与 `--input` 的对应关系如下。
2. 模型文本与命令输出写 stdout；警告、失败与执行器摘要写 stderr。成功工具调用与信息级过程记录不输出，思考、结构化载荷与记录格式不输出。
3. 等待任务进入完成、阻塞、暂停或终止。暂停时给出失败说明、执行器摘要与恢复提示。
4. 给出退出码。

| 开始端口 | `--input` 规则 |
| --- | --- |
| 需要值、不带 `Value`、不带 `Default` 且不在宿主开始输入表 | 必须给出一项 `--input <端口>=<值>` |
| 带 `Default` | 可以省略，省略时使用默认值 |
| 内容为空 | 不进入提交，不能用 `--input` 给出 |
| 在宿主开始输入表 | 由 Kuroe 提供，不能用 `--input` 给出，见[宿主开始输入](../reference/host-start-inputs.md) |

`run` 不接受 `--answer` 与 `--approve`，这两个选项只用于给出明确错误。

| 码 | 含义 |
| --- | --- |
| 0 | 成功 |
| 1 | 参数、启动或操作失败，含任务终止 |
| 2 | 任务暂停，等待恢复 |
| 3 | 任务阻塞 |

- `run` 生成的任务保留在工作目录。
- CLI 不提供 `task list`、`task show`、`task answer` 这类跨进程任务命令。
- 任务可由 Console 加载：已完成的任务显示为已完成，阻塞与未完成的任务以暂停状态出现，可在 Console 中恢复或终止，见[任务与执行](../usage/tasks-and-execution.md)。

## 流程支持范围

CLI 注册的节点类型为 `Container`、`Llm`、`FileRead`、`FileWrite` 与 `Command`，图流程与 MAF 共用这一份注册。

| 情形 | 表现 |
| --- | --- |
| 流程包含 `Input` 或 `Approval` | 两个实现都装配失败；`flow list` 列入不可用流程并给出原因；`run` 与 `flow show` 无论选哪个引擎都返回 1 |
| 流程由两个实现支持 | `flow list` 显示两行，同一流程出现两个变体 |
| 需要模型的 MAF 流程 | 使用当前模型，`run` 不需要写 `MODEL_NAME` |

CLI 不提供回答与批准，含停驻的流程只能在 Console 或 Server 中运行，见[任务与执行](../usage/tasks-and-execution.md#停驻)。节点库写在 `.kuroe/config/` 下任意层级的 `.node.json` 文件。

流程有多个变体时，`run` 与 `flow show` 用 `--engine graph` 或 `--engine maf` 选择实现。只有一个变体时可以省略。存在多个变体且未给 `--engine` 时，`run` 返回可用实现列表并要求用 `--engine` 选择，`flow show` 依次打印全部变体。

### flow add

- 按文件后缀判定节点库还是流程，源文件必须写成 `.node.json` 或 `.flow.json`。
- 文件在 `.kuroe/config` 内时原地重新读取，其余文件安装到 `.kuroe/config` 根，同名文件覆盖。
- 安装前校验候选文件集：节点名与流程名在整个 `.kuroe/config` 内唯一；导入的流程必须全部可编译；节点文件不能使原本可用的流程不可用。否则整个导入不生效。
- MAF 变体在下次启动重新装配。

## 示例

`example add 快速开始` 创建 `.kuroe/config/flows/快速开始.flow.json` 与 `.kuroe/config/hostStartInputs.json`。

- 命令只在工作目录没有 `.kuroe/config` 配置目录时创建。
- `.kuroe/config` 已存在时返回 1 且不修改任何文件。
- 示例流程与宿主开始输入的含义见[快速开始](../quick-start.md)。

## 输出

| 通道 | 内容 |
| --- | --- |
| stdout | 模型文本与命令输出 |
| stderr | 警告、失败、提示行与错误 |

- 成功工具调用与信息级过程记录不输出；思考、结构化载荷、记录格式、执行号与时间戳不输出。
- `run` 完成或阻塞时按执行给出执行器摘要，Llm 给出请求次数、token 用量与上下文；没有模型请求或没有摘要的执行不输出，规则见[任务与执行](../usage/tasks-and-execution.md#用量)。
- 列表使用制表符分列，表格首行是列名。
- 命令自身返回的错误写成 `错误：<Code>：<Description>`；参数解析错误与用法提示由参数解析器输出。
- CLI 自身输出不添加 ANSI 样式，日志不使用颜色；模型文本与工具输出原样透传，可能包含终端控制字符。