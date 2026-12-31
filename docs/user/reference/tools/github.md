# GitHub

GitHub 工具组按 GitHub App 安装身份调用 GitHub REST API。工具路径为 `github/read/*` 与 `github/write/*`，模型调用名把 `/` 换成 `_`。

## 前置配置

在工作目录 `.kuroe/config/github.json` 声明 GitHub App：

```json
{
  "AppId": "12345",
  "PrivateKeyEnvironment": "KUROE_GITHUB_APP_PRIVATE_KEY",
  "InstallationId": 77,
  "ApiBaseAddress": "https://api.github.com/"
}
```

| 字段 | 类型 | 含义 |
| --- | --- | --- |
| `AppId` | string | GitHub App 的数字标识，必填 |
| `PrivateKeyEnvironment` | string | 保存 PEM 私钥的环境变量名，必填；变量内容在启动时读取，缺私钥时启动失败 |
| `InstallationId` | long | 默认安装标识，可省略；省略时每次调用必须给 `installationId` |
| `ApiBaseAddress` | string | REST API 基础地址，省略时使用 `https://api.github.com/` |
| `Permissions` | object | 可选的 GitHub App 已授予权限，键为 `contents`、`issues`、`pull_requests` 或 `checks`，值为 `read` 或 `write` |

配置缺少 `github.json` 时不注册 GitHub 工具，也不启用 GitHub 节点。`github.json` 可写注释与尾逗号，字段名不区分大小写。

`Permissions` 用于在本地按 GitHub App 实际授予的权限预先裁剪工具与节点操作；省略时不做本地权限限制。声明后：

| 权限 | 级别 | 放行的操作 |
| --- | --- | --- |
| `contents` | `read` 或 `write` | `GetRepository` |
| `issues` | `read` | `ListIssues` |
| `issues` | `write` | `CreateIssue`、`CreateIssueComment` |
| `pull_requests` | `read` 或 `write` | `GetPullRequest` |
| `checks` | `write` | `CreateCheckRun` |

权限外的工具不会注册到工具注册表，`GitHub` 节点也会在描述校验与建立执行参数时拒绝该操作。

私钥与安装令牌只在运行时换取短期安装访问令牌，不写入工作目录配置；不要把私钥内容直接写入配置。见[安全与权限](../../usage/security-and-permissions.md)。

## 工具

| 路径 | 作用 |
| --- | --- |
| `github/read/GetRepository` | 读取仓库信息 |
| `github/read/ListIssues` | 列出仓库 Issue，可按 `state`、`labels`、`perPage` 筛选 |
| `github/read/GetPullRequest` | 读取拉取请求详情，需要 `number` |
| `github/write/CreateIssue` | 创建 Issue，需要 `title`，可选 `body` |
| `github/write/CreateIssueComment` | 在 Issue 或拉取请求上创建评论，需要 `number` 与 `body` |
| `github/write/CreateCheckRun` | 在提交上创建 Check Run，需要 `name`、`headSha`，可选 `status`、`conclusion`、`detailsUrl`、`outputTitle`、`outputSummary`；`status` 为 `completed` 时必须给出 `conclusion`，其他状态不能给出 `conclusion`。`conclusion` 可取 `success`、`failure`、`neutral`、`cancelled`、`skipped`、`stale`、`timed_out` 或 `action_required` |

所有工具都接受 `owner`、`repository` 与可选 `installationId`，输入 schema 按操作列出各自字段、必填项与类型，出现不支持的字段会拒绝。成功时 `data` 给出 `operation`、`repository`、`statusCode` 与 GitHub 返回的 `response` JSON。API 失败返回 `Tool.Execute`；参数缺失或操作字段不合法返回 `Tool.Argument`。API 请求不跟随重定向，收到重定向响应按失败返回，避免安装令牌被带往其他地址。

## GitHub 节点

配置 `github.json` 后同时启用 `GitHub` 节点，见[节点](../nodes/github.md)。
