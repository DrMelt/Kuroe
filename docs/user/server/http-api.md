# HTTP 接口

Kuroe.Server 在代码接口之上提供 HTTP JSON 接口与 SSE 事件流，供网页、桌面端、移动端与命令行工具接入。接口不提供认证，只用于受信任的运行环境。产物与工作目录见[安装与运行](../usage/install-and-run.md)。

## 运行

在产物目录执行：

```powershell
dotnet Kuroe.Server.dll [-d <工作目录>] [--url <监听地址>]
```

`-d` 省略时用启动进程的当前目录。`--url` 省略时取环境变量 `KUROE_SERVER_URL`，再缺省为 `http://127.0.0.1:9680`。`-h` 打印用法，参数错误以非零退出码结束。启动时装配会话并恢复任务与对话存档，恢复失败逐条写 stderr 但不阻断启动；收到停止信号后收口并退出。

告警、错误、恢复报告与日志写 stderr，标准输出不承载内容。

## 传输约定

请求体是 JSON 对象，响应体是 JSON 文本，字符集为 UTF-8。字段缺失、类型不符、不是合法 JSON 或不是对象时返回 400，错误体的 `code` 为 `Request.Invalid`。无响应体的成功动作返回 204。

错误统一写成错误体，`type` 是错误种类：

```json
{
  "errors": [
    { "code": "Task.NotFound", "description": "没有任务 00000000。", "type": "NotFound" }
  ]
}
```

状态码按错误种类折算：

| 状态码 | 错误种类       | 适用场景                           |
| ------ | -------------- | ---------------------------------- |
| 400    | 参数不合法     | 请求内容、任务号、执行号或设置不合法 |
| 404    | 未找到         | 任务、执行、会话或目录条目不存在   |
| 409    | 状态冲突       | 任务状态或并发限制导致动作不能发生 |
| 500    | 失败与未预期   | 存档写入失败、运行故障与未预期异常 |

任务号是 32 位十六进制完整键，解析失败返回 400 `Task.NotFound`；执行号必须是正整数，解析失败返回 400 `Execution.NotFound`。

## 握手

| 方法与路径      | 成功响应 |
| --------------- | -------- |
| `GET /api/handshake` | 协议版本、服务端时间、启动摘要、启动告警与恢复失败 |

握手只读；协议版本不匹配时客户端给出协议错误并停止连接。启动摘要包含当前模型、提供商、模型、流程与工具计数。

## 任务与执行

| 方法与路径                         | 请求体或参数                     | 成功响应                     |
| ---------------------------------- | -------------------------------- | ---------------------------- |
| `GET /api/summary`                 |                                  | 启动摘要                     |
| `GET /api/tasks`                   |                                  | 任务概要列表                 |
| `GET /api/tasks/live`              |                                  | 在跑执行列表                 |
| `GET /api/tasks/{id}`              |                                  | 任务详情                     |
| `GET /api/tasks/{id}/executions`   |                                  | 该任务的执行列表             |
| `GET /api/executions/{id}`         |                                  | 单个执行的列表               |
| `POST /api/tasks`                  | `flow`、可选 `implementation`、可选 `inputs` | 任务详情         |
| `POST /api/tasks/{id}/pause`       |                                  | 204                          |
| `POST /api/tasks/{id}/resume`      |                                  | 204                          |
| `POST /api/tasks/{id}/stop`        |                                  | 204                          |
| `POST /api/tasks/{id}/rename`      | `title`                          | 204                          |
| `POST /api/tasks/{id}/answer`      | 可选 `node`、`answer`            | 204                          |
| `POST /api/tasks/{id}/approve`     |                                  | 204                          |
| `POST /api/tasks/clear`            |                                  | 已清理任务号列表             |
| `POST /api/executions/{id}/stop`   |                                  | 204                          |

`inputs` 是开始端口名到文本的对象，省略时不提供开始输入。`flow` 与 `implementation` 都给出时按名称与实现查流程模板；名称找不到返回 400 `Flow.NotFound`。`answer` 的 `node` 省略或为空时回答唯一待输入节点，多个待输入节点同时存在时返回错误，需要点名。`approve` 一次批准任务内全部待批准节点。

任务概要只有列表字段：`id`、`title`、`state`、`flow`、`liveExecutions`、`progress`、`totalSteps`、`pending`、`createdAt`、`lastActivityAt`。任务详情额外给出 `inputs`、`startTexts`、`pendingSteps`、`flowImplementation`、`view`、`executions` 与 `records`。

## 流程

| 方法与路径             | 请求体   | 成功响应       |
| ---------------------- | -------- | -------------- |
| `GET /api/flows`       |          | 流程模板列表   |
| `POST /api/flows/reload` |        | 204            |
| `POST /api/flows/import` | `source` | 导入结果     |
| `POST /api/flows/import-content` | 查询参数 `fileName`，请求体为文件内容 | 导入结果 |

`source` 是节点库或流程文件路径，相对工作目录解析。

## 助手会话

| 方法与路径                              | 请求体或参数 | 成功响应       |
| --------------------------------------- | ------------ | -------------- |
| `GET /api/sessions`                     |              | 会话列表       |
| `GET /api/sessions/modes`               |              | 可切换模式列表 |
| `POST /api/sessions`                    |              | 新建会话视图   |
| `GET /api/sessions/active`              |              | 当前会话，没有时为 204 |
| `POST /api/sessions/{id}/select`        |              | 204            |
| `POST /api/sessions/{id}/mode`          | `mode`       | 204            |
| `POST /api/sessions/{id}/rename`        | `title`      | 204            |
| `GET /api/sessions/{id}/history`        |              | 会话历史       |
| `POST /api/sessions/{id}/send`          | `input`      | 204            |
| `DELETE /api/sessions/{id}`             |              | 204            |

`mode` 必须是 `GET /api/sessions/modes` 给出的键。`send` 立即返回，本轮在后台继续，进度与结果经事件流给出。会话正在执行一轮时 `send` 返回 409 `Dialogue.Busy`。

## 目录与模型

| 方法与路径                                    | 请求体或参数              | 成功响应       |
| --------------------------------------------- | ------------------------- | -------------- |
| `GET /api/catalog`                            |                           | 目录视图       |
| `POST /api/catalog/providers`                 | `name`、`endpoint`、`credential` | 204      |
| `POST /api/catalog/providers/{provider}/key`  | `credential`              | 204            |
| `DELETE /api/catalog/providers/{provider}`    |                           | 204            |
| `POST /api/catalog/models`                    | `model`、`provider`、可选 `providerModel` | 204 |
| `POST /api/catalog/models/{model}/select`     |                           | 选择结果       |
| `POST /api/catalog/models/unselect`           |                           | 选择结果       |
| `DELETE /api/catalog/models/{model}`          |                           | 注销结果       |
| `POST /api/catalog/export`                    | `target`                  | 导出路径       |
| `GET /api/catalog/export-content`             |                           | 脱敏目录内容   |
| `POST /api/catalog/import`                    | `source`                  | 导入结果       |
| `POST /api/catalog/import-content`            | 查询参数 `fileName`，请求体为文件内容 | 导入结果 |

目录视图只报告凭据是否已设置与是否为占位符，不返回凭据原文。`providerModel` 省略时取本地模型名。注销当前选中模型时一并取消选择，取消失败的原因列在 `failures`，目录注销不受影响。`export` 把凭据替换为占位符，`target` 不能指向正在使用的目录文件。`import` 合并导入，冲突条目跳过并在 `notes` 中逐条说明，导入后凭据仍为占位符的提供商列在 `placeholderProviders`。

## 设置

| 方法与路径           | 请求体或参数         | 成功响应   |
| -------------------- | -------------------- | ---------- |
| `GET /api/settings`  |                      | 生效配置   |
| `PUT /api/settings`  | `path`、`value`      | 改动影响   |
| `DELETE /api/settings` | 查询参数 `path`    | 改动影响   |

`path` 按 `<节>:<设置项>` 书写。`value` 按 JSON 字面量解析，不是合法 JSON 时按字符串写入，写成 `null` 时返回 400 `Settings.NullValue`。`GET /api/settings` 的每个设置项给出 `editable`，但不返回凭据原文。生效配置逐项给出 `path`、`name`、`value`、`fromUserLayer`、`editable` 与 `valueHint`，同时给出用户层文件路径。`Runtime:Model` 不可按路径写入，模型选择只经目录接口维护。改动影响包含 `requiresRestart`、`invalidatesHistory` 与 `affectsNewDialogueSessions`。

## 工具

| 方法与路径        | 成功响应     |
| ----------------- | ------------ |
| `GET /api/tools`  | 工具条目列表 |

## 事件流

`GET /api/events` 返回 `text/event-stream`。连接建立后先写一条 `ready` 事件，随后按到达次序写出 `notice`、`task`、`turn` 与 `stream` 四类事件，每条事件以 `id:`、`event:` 与 `data:` 行写成，数据是 JSON 文本，`id` 是连接内单调序号，每个连接从 `ready` 事件起从 1 开始编号。每个连接的缓冲有上限，消费更慢时丢弃最旧的事件；客户端断开后解除订阅。客户端发现序号跳跃或重连成功时自行重读当前页与会话历史。事件内容与触发时机如下：

| 事件     | 数据                                                         |
| -------- | ------------------------------------------------------------ |
| `ready`  | 空对象                                                       |
| `notice` | `level` 与 `text`                                            |
| `task`   | 变化任务的 `id`                                              |
| `turn`   | 会话 `session`、`succeeded` 与错误列表                       |
| `stream` | `kind` 为 `input`、`reply` 或 `block`，含 `session` 与各段内容 |

## 安全

接口不提供认证与多租户，默认只监听本地回环地址。需要跨主机访问时由外部网关承担认证、授权与传输加密。任务输入、过程记录、会话历史与目录查询会返回工作区数据，凭据只报告是否已设置；来源不可信的工作区不要暴露接口。见[安全与权限](../usage/security-and-permissions.md)。
