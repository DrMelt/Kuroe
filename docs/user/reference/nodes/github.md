# GitHub

`GitHub` 节点按 GitHub App 安装身份执行一次 GitHub API 操作，把返回 JSON 文本写入唯一的输出端口。节点需要先在 `.kuroe/config/github.json` 配置 GitHub App，否则不会注册该节点，见[GitHub 工具](../tools/github.md)。

在 `github.json` 声明 `Permissions` 时，`Operation` 必须落在已授予的权限范围内，否则描述校验与执行参数建立都会报错。

## 类型参数

| 字段 | 类型 | 说明 |
| --- | --- | --- |
| `Operation` | string | 必填，`GetRepository`、`ListIssues`、`GetPullRequest`、`CreateIssue`、`CreateIssueComment` 或 `CreateCheckRun` |
| `Owner` | string | 必填，仓库拥有者 |
| `Repository` | string | 必填，仓库名 |
| `InstallationId` | long | 可选，覆盖配置里的默认安装标识 |
| `Fields` | object | 操作字段，可含 `{变量}` 占位符；字段名按操作校验 |
| `Variables` | object | 字段变量名到输入端口名的映射 |

不同操作支持的字段与[GitHub 工具](../tools/github.md)一致，Check Run 的 `status` 与 `conclusion` 组合规则同样适用。字段占位符必须有对应变量映射，映射端口必须声明为 Text 输入；节点至少需要一个 Signal 输入作为触发，只声明一个输出端口。

## 执行报告

执行器报告给出阶段、操作名、仓库、API 状态码与耗时。失败时报告与过程记录给出失败说明。
