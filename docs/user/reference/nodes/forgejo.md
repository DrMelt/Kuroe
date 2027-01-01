# Forgejo

`Forgejo` 节点按 Forgejo 访问令牌执行一次 Forgejo API 操作，把返回 JSON 文本写入唯一的输出端口。节点需要先在 `.kuroe/config/forgejo.json` 配置 Forgejo 访问令牌，否则不会注册该节点，见[Forgejo 工具](../tools/forgejo.md)。

在 `forgejo.json` 声明 `Permissions` 时，`Operation` 必须落在已授予的权限范围内，否则描述校验与执行参数建立都会报错。

## 类型参数

| 字段 | 类型 | 说明 |
| --- | --- | --- |
| `Operation` | string | 必填，`GetRepository`、`ListIssues`、`GetIssue`、`GetPullRequest`、`CreateIssue`、`CreateIssueComment`、`CreatePullRequest` 或 `CreateCommitStatus` |
| `Owner` | string | 必填，仓库拥有者 |
| `Repository` | string | 必填，仓库名 |
| `Fields` | object | 操作字段，可含 `{变量}` 占位符；字段名按操作校验 |
| `Variables` | object | 字段变量名到输入端口名的映射 |

不同操作支持的字段与[Forgejo 工具](../tools/forgejo.md)一致。字段占位符必须有对应变量映射，映射端口必须声明为 Text 输入；节点至少需要一个 Signal 输入作为触发，只声明一个输出端口。

## 执行报告

执行器报告给出阶段、操作名、仓库、API 状态码与耗时。失败时报告与过程记录给出失败说明。
