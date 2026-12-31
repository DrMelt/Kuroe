# GitLab

`GitLab` 节点按 GitLab 访问令牌执行一次 GitLab API 操作，把返回 JSON 文本写入唯一的输出端口。节点需要先在 `.kuroe/config/gitlab.json` 配置 GitLab 访问令牌，否则不会注册该节点，见[GitLab 工具](../tools/gitlab.md)。

在 `gitlab.json` 声明 `Permissions` 时，`Operation` 必须落在已授予的权限范围内，否则描述校验与执行参数建立都会报错。

## 类型参数

| 字段 | 类型 | 说明 |
| --- | --- | --- |
| `Operation` | string | 必填，`GetProject`、`ListIssues`、`GetIssue`、`CreateIssue`、`CreateIssueNote`、`GetMergeRequest` 或 `CreateMergeRequest` |
| `Namespace` | string | 必填，项目命名空间，可含多级 |
| `Project` | string | 必填，项目名 |
| `Fields` | object | 操作字段，可含 `{变量}` 占位符；字段名按操作校验 |
| `Variables` | object | 字段变量名到输入端口名的映射 |

不同操作支持的字段与[GitLab 工具](../tools/gitlab.md)一致。字段占位符必须有对应变量映射，映射端口必须声明为 Text 输入；节点至少需要一个 Signal 输入作为触发，只声明一个输出端口。

## 执行报告

执行器报告给出阶段、操作名、项目、API 状态码与耗时。失败时报告与过程记录给出失败说明。
