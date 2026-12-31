# GitLab

GitLab 工具组按 GitLab 访问令牌调用 GitLab REST API。工具路径为 `gitlab/read/*` 与 `gitlab/write/*`，模型调用名把 `/` 换成 `_`。

## 前置配置

在工作目录 `.kuroe/config/gitlab.json` 声明 GitLab 访问配置：

```json
{
  "TokenEnvironment": "KUROE_GITLAB_ACCESS_TOKEN",
  "ApiBaseAddress": "https://gitlab.com/api/v4/"
}
```

| 字段 | 类型 | 含义 |
| --- | --- | --- |
| `TokenEnvironment` | string | 保存 GitLab 访问令牌的环境变量名，必填；变量内容在启动时读取，缺令牌时启动失败 |
| `ApiBaseAddress` | string | REST API 基础地址，省略时使用 `https://gitlab.com/api/v4/`；只写站点根时自动补 `/api/v4/` |
| `Permissions` | object | 可选的 GitLab 权限声明，键为 `read_api` 或 `api`，值为 `read` 或 `write`；`api` 只接受 `write` |

配置缺少 `gitlab.json` 时不注册 GitLab 工具，也不启用 GitLab 节点。`gitlab.json` 可写注释与尾逗号，字段名不区分大小写。

`Permissions` 用于在本地按令牌实际权限预先裁剪工具与节点操作；省略时不做本地权限限制。声明后：

| 权限 | 级别 | 放行的操作 |
| --- | --- | --- |
| `read_api` | `read` 或 `write` | `GetProject`、`ListIssues`、`GetIssue`、`GetMergeRequest` |
| `api` | `write` | `CreateIssue`、`CreateIssueNote`、`CreateMergeRequest` |

权限外的工具不会注册到工具注册表，`GitLab` 节点也会在描述校验与建立执行参数时拒绝该操作。

访问令牌不写入工作目录配置；不要把令牌内容直接写入配置。见[安全与权限](../../usage/security-and-permissions.md)。

## 工具

| 路径 | 作用 |
| --- | --- |
| `gitlab/read/GetProject` | 读取项目信息 |
| `gitlab/read/ListIssues` | 列出项目 Issue，可按 `state`、`labels`、`perPage` 筛选 |
| `gitlab/read/GetIssue` | 读取单个 Issue，需要 `issueIid` |
| `gitlab/read/GetMergeRequest` | 读取合并请求详情，需要 `mergeRequestIid` |
| `gitlab/write/CreateIssue` | 创建 Issue，需要 `title`，可选 `description` |
| `gitlab/write/CreateIssueNote` | 在 Issue 上创建评论，需要 `issueIid` 与 `body` |
| `gitlab/write/CreateMergeRequest` | 创建合并请求，需要 `sourceBranch`、`targetBranch` 与 `title`，可选 `description` |

所有工具都接受 `namespace` 与 `project`（命名空间可含多级，如 `group/subgroup`），输入 schema 按操作列出各自字段、必填项与类型，出现不支持的字段会拒绝。成功时 `data` 给出 `operation`、`project`、`statusCode` 与 GitLab 返回的 `response` JSON。API 失败返回 `Tool.Execute`；参数缺失或操作字段不合法返回 `Tool.Argument`。

## GitLab 节点

配置 `gitlab.json` 后同时启用 `GitLab` 节点，见[节点](../nodes/gitlab.md)。
