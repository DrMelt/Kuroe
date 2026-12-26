# 快速开始

从安装产物开始，完成第一个任务。本页给出开始所需的全部步骤。

## 环境与安装

- 目标机需要 .NET 10 运行时，Kuroe.Server 还需要 ASP.NET Core 10 运行时。
- 从 release 页面下载 `Kuroe.<版本>.zip`，解压到任意目录。
- 解压目录包含 `Kuroe.Console.dll`、`Kuroe.Cli.dll` 与 `Kuroe.Server.dll`。
- Kuroe.Console 需要可读键盘的交互终端，输入或输出被重定向时拒绝启动。

## 创建示例

工作目录由启动参数 `-d` 给出，是工作区根。示例只在工作目录没有 `.kuroe/config` 配置目录时创建。在解压目录执行：

```powershell
dotnet Kuroe.Cli.dll example add 快速开始 -d <工作目录>
```

命令建立：

```text
<工作目录>/
  .kuroe/
    config/
      flows/
        快速开始.flow.json
      hostStartInputs.json
```

`.kuroe/config` 已存在时命令失败，不修改任何文件。重复执行前需要换一个空工作目录或删除 `.kuroe/config`。

`.kuroe/config` 存放配置，任务数据在 `.kuroe/tasks`，内置助手会话保存在 `.kuroe/assistant`。

示例流程提交时填写 `目标`。`任务目录` 由宿主输入 `TASK_WORK_PATH` 给值，`模型` 由宿主输入 `MODEL` 给值。`撰写` 节点调用模型生成正文，`保存` 节点把正文写入本次任务目录的 `快速开始定稿.md`。宿主输入的规则见[宿主开始输入](reference/host-start-inputs.md)，流程写法见[流程定义](reference/flow-definition.md)。

## 启动

在解压目录执行：

```powershell
dotnet Kuroe.Console.dll -d <工作目录>
```

`-d` 省略且未给出 `-r` 时启动选择页先让选择工作目录或连接服务器；给出 `-r <地址>` 时连接 `Kuroe.Server`。Console 在启动时读取 `.kuroe/config` 下的配置。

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

主菜单正文顶部显示当前模型。提供商与模型保存在 `.kuroe/config/catalog.json`，凭据为明文，不要提交到版本库。

## 提交任务

1. 主菜单进入「任务」，选择「提交任务」
2. 在流程表格中选中 `快速开始 · 图流程` 或 `快速开始 · MAF 流程` 所在行，进入该流程的「开始输入」页。同一流程由两个实现各装配一次，任选其一
3. 在「开始输入」中填写「目标」。`任务目录` 与 `模型` 作为只读项展示，分别显示宿主输入 `TASK_WORK_PATH` 与 `MODEL`
4. 按 `F2` 或 `Ctrl+Enter` 提交

提交成功后回到任务列表，失败停留并保留已填内容。新任务以任务键标识。

## 查看结果

任务状态为已完成时，定稿写入本次任务目录的 `快速开始定稿.md`。任务目录位于 `<工作目录>/.kuroe/tasks/<任务键>/`，任务键见任务概览。

在任务列表选中任务可以查看任务概览、执行详情、节点树与过程记录。
