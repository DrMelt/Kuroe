# 快速开始

从安装产物开始，完成第一个任务。本页给出开始所需的全部文件与步骤。

## 环境与安装

- 目标机需要 .NET 10 运行时。
- 从 release 页面下载 `Kuroe.<版本>.zip`，解压到任意目录。
- 解压目录包含 `Kuroe.Console.dll`。
- Kuroe.Console 需要可读键盘的交互终端，输入或输出被重定向时拒绝启动。

## 建立工作目录

工作目录由启动参数 `-d` 给出，是工作区根。首次使用先建立以下结构：

```text
<工作目录>/
  .kuroe/
    flows/
      快速开始.flow.json
    hostStartInputs.json
```

`.kuroe` 存放配置，任务数据在 `.kuroe_tasks`。

### hostStartInputs.json

`.kuroe/hostStartInputs.json` 把流程开始端口绑定到宿主输入。顶层只写 `HostStartInputs`，键是流程名，值是开始端口名到宿主输入名的映射：

```json
{
  "HostStartInputs": {
    "快速开始": {
      "任务目录": "TASK_WORK_PATH",
      "模型": "MODEL"
    }
  }
}
```

本页使用两个宿主输入：

| 宿主输入         | 值                             |
| ---------------- | ------------------------------ |
| `TASK_WORK_PATH` | 本次任务目录的绝对路径         |
| `MODEL`          | 任务启动时选中的本地模型名     |

### 快速开始.flow.json

`.kuroe/flows/快速开始.flow.json` 定义一个流程。流程名必须与 `hostStartInputs.json` 的键一致：

```json
{
  "Flows": [
    {
      "Name": "快速开始",
      "Description": "按目标撰写一篇短文并保存到本次任务目录",
      "Ports": [
        { "Name": "目标", "Type": "Text", "Mode": "Constant" },
        { "Name": "任务目录", "Type": "Text", "Mode": "Constant" },
        { "Name": "模型", "Type": "Text", "Mode": "Constant" }
      ],
      "Root": {
        "Name": "整体",
        "Kind": "Container",
        "Inputs": [
          { "Name": "目标", "Type": "Text" },
          { "Name": "任务目录", "Type": "Text" },
          { "Name": "模型", "Type": "Text" }
        ],
        "Forwarding": {
          "目标": "Constant",
          "任务目录": "Constant",
          "模型": "Constant"
        },
        "Bindings": {
          "目标": "@目标",
          "任务目录": "@任务目录",
          "模型": "@模型"
        },
        "Nodes": [
          {
            "Name": "撰写",
            "Kind": "Llm",
            "Emission": "Once",
            "Parameters": {
              "Model": "模型",
              "PromptInputs": ["目标"],
              "Prompt": "按目标撰写一篇短文。"
            },
            "Inputs": [
              { "Name": "目标", "Type": "Text" },
              { "Name": "模型", "Type": "Text" }
            ],
            "Bindings": { "目标": "@目标", "模型": "@模型" },
            "Outputs": [{ "Name": "正文", "Type": "Text", "Mode": "Constant" }]
          },
          {
            "Name": "保存",
            "Kind": "FileWrite",
            "Parameters": {
              "Path": "{root}/快速开始定稿.md",
              "Variables": { "root": "任务目录" }
            },
            "Inputs": [
              { "Name": "正文", "Type": "Text" },
              { "Name": "任务目录", "Type": "Text" }
            ],
            "Bindings": {
              "正文": "撰写@正文",
              "任务目录": "@任务目录"
            },
            "Outputs": [{ "Name": "完成", "Type": "Signal" }]
          }
        ]
      }
    }
  ]
}
```

流程行为：

- 提交任务时填写 `目标`
- `任务目录` 由宿主输入 `TASK_WORK_PATH` 给值
- `模型` 由宿主输入 `MODEL` 给值
- `撰写` 节点调用模型生成正文
- `保存` 节点把正文写入任务目录的 `快速开始定稿.md`

## 启动

在解压目录执行：

```powershell
dotnet Kuroe.Console.dll -d <工作目录>
```

`-d` 省略时使用启动进程的当前目录。Console 在启动时读取 `.kuroe` 下的配置。

## 注册模型

主菜单进入「模型与提供商」，依次：

1. 选择「添加提供商」，在表单中填写名称、端点与凭据
   - 端点填写 OpenAI 兼容接口的绝对地址，例如 `https://api.openai.com/v1`
   - 凭据填写提供商 API 密钥
2. 回到目录页，在提供商表打开刚添加的提供商，选择「注册模型」，填写本地模型名与提供商模型名
   - 本地模型名是 Kuroe 内引用模型使用的名字，可自取
   - 提供商模型名是实际发送给提供商的模型名，例如 `gpt-4o-mini`
   - 提供商模型名留空时使用本地模型名
3. 返回目录页，选择「选择模型」，选中刚注册的模型

主菜单正文顶部显示当前模型。提供商与模型保存在 `.kuroe/catalog.json`，凭据为明文，不要提交到版本库。

## 提交任务

1. 主菜单进入「任务」，选择「提交任务」
2. 在流程表格中选中 `快速开始 · 图流程` 或 `快速开始 · MAF 流程` 所在行，进入该流程的「开始输入」页。同一流程由两个实现各装配一次，任选其一
3. 在「开始输入」中填写「目标」。`任务目录` 与 `模型` 作为只读项展示，分别显示宿主输入 `TASK_WORK_PATH` 与 `MODEL`
4. 按 `F2` 或 `Ctrl+Enter` 提交

提交成功后回到任务列表，失败停留并保留已填内容。新任务以任务键标识。

## 查看结果

任务状态为已完成时，定稿写入本次任务目录的 `快速开始定稿.md`。任务目录位于 `<工作目录>/.kuroe_tasks/<任务键>/`，任务键见任务概览。

在任务列表选中任务可以查看任务概览、执行详情、节点树与过程记录。
