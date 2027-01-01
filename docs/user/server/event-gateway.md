# 事件入口

Kuroe.EventGateway 是实验性 Webhook 入口。默认在进程内装配工作目录的本地会话，接收 GitHub、GitLab、Forgejo 与 Gitea 事件并按规则提交 Kuroe 任务；给出 `--server` 时改为连接远程 [Kuroe.Server](index.md)。

## 运行

在产物目录执行：

```powershell
dotnet Kuroe.EventGateway.dll [-d <工作目录>] [--url <监听地址>] [--server <服务端地址>]
```

| 选项 | 默认 |
| --- | --- |
| `-d` | 启动进程的当前目录 |
| `--url` | `http://127.0.0.1:9681` |
| `--server` | 未指定时使用进程内本地会话 |

省略 `--server` 时，事件入口在当前进程内装配工作目录会话并直接执行任务，无需先启动 `Kuroe.Server`。给出 `--server` 时经网络连接该服务端，任务执行与查询留在服务端。

## 配置

事件配置位于工作目录配置目录下的 `events.json`：

```json
{
  "Sources": {
    "github": {
      "SecretEnvironment": "KUROE_GITHUB_WEBHOOK_SECRET",
      "Rules": [
        {
          "Name": "PR 审查",
          "Event": "pull_request",
          "Action": "opened",
          "Repository": "example/repo",
          "Flow": "代码审查",
          "Implementation": "graph",
          "Inputs": {
            "仓库": "$repository",
            "PR": "$event.pull_request.number",
            "动作": "$action"
          }
        }
      ]
    }
  }
}
```

| 字段 | 说明 |
| --- | --- |
| `Sources` | 来源名到来源配置的对象，只支持 `github`、`gitlab`、`forgejo` 与 `gitea` |
| `SecretEnvironment` | Webhook 密钥的环境变量名，省略时使用来源默认变量 |
| `Rules` | 该来源的规则表，按顺序取第一条匹配规则 |
| `Event` | 归一化后的事件类型，`*` 表示任意 |
| `Action` | 可选动作，省略或 `*` 表示任意 |
| `Repository` | 可选仓库全名，省略或 `*` 表示任意 |
| `Flow` | 要提交的流程名 |
| `Implementation` | 可选流程实现，省略时由会话流程列表解析；存在多个实现时必须在规则中指定 |
| `Inputs` | 开始端口到文本模板的对象 |

GitHub 事件类型取 `X-GitHub-Event`，动作取载荷的 `action`，仓库取 `repository.full_name`。GitLab 事件类型取 `X-Gitlab-Event`，动作取 `object_attributes.action`，缺失时取载荷的 `action`，推送类事件按事件类型给出 `push` 或 `tag_push`；仓库取 `project.path_with_namespace`，缺失时回退到 `repository.name`。Forgejo 事件类型取 `X-Forgejo-Event`，Gitea 事件类型取 `X-Gitea-Event`，动作取载荷的 `action`，缺失时按事件类型给出 `push`、`issues` 或 `pull_request`；仓库取 `repository.full_name`。

输入模板支持 `$source`、`$delivery`、`$event`、`$action`、`$repository` 与 `$event.<路径>`；路径按点号读取原始载荷，字段缺失时该条回执记为失败。

## 接收

| 来源 | 路径 | 签名头 | 投递头 |
| --- | --- | --- | --- |
| GitHub | `POST /api/hooks/github` | `X-Hub-Signature-256` | `X-GitHub-Delivery` |
| GitLab | `POST /api/hooks/gitlab` | `X-Gitlab-Token` | `X-Gitlab-Event-UUID` |
| Forgejo | `POST /api/hooks/forgejo` | `X-Forgejo-Signature` | `X-Forgejo-Delivery` |
| Gitea | `POST /api/hooks/gitea` | `X-Gitea-Signature` | `X-Gitea-Delivery` |

- 验签失败返回 401，缺少请求头、载荷不合法或超过 25 MiB 大小上限返回 400。
- GitHub 签名要求 `sha256=` 前缀；Forgejo 与 Gitea 签名为不带前缀的 HMAC-SHA256 十六进制摘要。
- GitHub 的 `ping` 事件验签通过后返回 202，只确认接收，不写入收件箱。
- 合法事件按投递标识幂等写入 `.kuroe/gateway/inbox/`，重复投递返回 202 且不重复提交。
- 回执状态为 `pending`、`processed`、`ignored` 或 `failed`，后台工作器处理完成后回写状态与任务号。
- 会话提交出现连接失败或服务端失败类错误时回执保持 `pending` 等待下一轮重试；规则、字段或业务校验失败记为 `failed`。
- 事件入口不提供查询接口，回执以文件形式保存在收件箱目录。
- 本地模式与 Kuroe.Server 使用同一套工作目录租约与存档；同一工作目录不能同时运行多个占用租约的入口。

## 安全

事件入口默认只监听本地回环地址，不提供认证。对外暴露时由反向代理提供 TLS 与来源限制，并保留事件入口自身的验签。Webhook 载荷中的标题、描述与评论按不可信输入处理。
