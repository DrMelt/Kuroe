# Forgejo

Forgejo 工具组按 Forgejo 访问令牌调用 Forgejo REST API。工具路径为 `forgejo/read/*` 与 `forgejo/write/*`，模型调用名把 `/` 换成 `_`。

## 前置配置

在工作目录 `.kuroe/config/forgejo.json` 声明 Forgejo 访问配置：

```json
{
  "TokenEnvironment": "KUROE_FORGEJO_ACCESS_TOKEN",
  "ApiBaseAddress": "https://codeberg.org/api/v1/"
}
```

| 字段 | 类型 | 含义 |
| --- | --- | --- |
| `TokenEnvironment` | string | 保存 Forgejo 访问令牌的环境变量名，必填；变量内容在启动时读取，缺令牌时启动失败 |
| `ApiBaseAddress` | string | Forgejo REST API 基础地址，必填；只写站点根时自动补 `/api/v1/` |
| `Permissions` | object | 可选的 Forgejo 权限声明，键为 `issue` 或 `repository`，值为 `read` 或 `write` |

配置缺少 `forgejo.json` 时不注册 Forgejo 工具，也不启用 Forgejo 节点。`forgejo.json` 可写注释与尾逗号，字段名不区分大小写。

`Permissions` 用于在本地按令牌实际权限预先裁剪工具与节点操作；省略时不做本地权限限制。声明后：

| 权限 | 级别 | 放行的操作 |
| --- | --- | --- |
| `issue` | `read` | `ListIssues`、`GetIssue` |
| `issue` | `write` | `CreateIssue`、`CreateIssueComment` |
| `repository` | `read` | `GetRepository`、`GetPullRequest` |
| `repository` | `write` | `CreatePullRequest`、`CreateCommitStatus` |

权限外的工具不会注册到工具注册表，`Forgejo` 节点也会在描述校验与建立执行参数时拒绝该操作。

访问令牌不写入工作目录配置；不要把令牌内容直接写入配置。见[安全与权限](../../usage/security-and-permissions.md)。

## 工具

| 路径 | 作用 |
| --- | --- |
| `forgejo/read/GetRepository` | 读取仓库信息 |
| `forgejo/read/ListIssues` | 列出仓库 Issue，可按 `state`、`labels`、`limit` 筛选 |
| `forgejo/read/GetIssue` | 读取单个 Issue，需要 `number` |
| `forgejo/read/GetPullRequest` | 读取拉取请求详情，需要 `number` |
| `forgejo/write/CreateIssue` | 创建 Issue，需要 `title`，可选 `body` |
| `forgejo/write/CreateIssueComment` | 在 Issue 或拉取请求上创建评论，需要 `number` 与 `body` |
| `forgejo/write/CreatePullRequest` | 创建拉取请求，需要 `head`、`base` 与 `title`，可选 `body` |
| `forgejo/write/CreateCommitStatus` | 在提交上创建状态，需要 `sha` 与 `status`，可选 `context`、`description`、`targetUrl`。`status` 可取 `pending`、`success`、`error`、`failure`、`warning` 或 `skipped`；`sha` 为 7 到 64 位十六进制提交标识 |

所有工具都接受 `owner` 与 `repository`，输入 schema 按操作列出各自字段、必填项与类型，出现不支持的字段会拒绝。成功时 `data` 给出 `operation`、`repository`、`statusCode` 与 Forgejo 返回的 `response` JSON。API 失败返回 `Tool.Execute`；参数缺失或操作字段不合法返回 `Tool.Argument`。API 请求不跟随重定向，收到重定向响应按失败返回，避免访问令牌被带往其他地址。

## Forgejo 节点

配置 `forgejo.json` 后同时启用 `Forgejo` 节点，见[节点](../nodes/forgejo.md)。
