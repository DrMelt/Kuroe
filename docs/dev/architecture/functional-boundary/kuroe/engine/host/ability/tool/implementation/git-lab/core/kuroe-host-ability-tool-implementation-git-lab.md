# Kuroe.Host.Ability.Tool.Implementation.GitLab

GitLab 工具组：读取项目、列出或读取 Issue、创建 Issue、创建 Issue 评论、读取或创建合并请求。工具在调用时按访问令牌访问 GitLab REST API。

## 职责

- 工具源：装配期提供工具定义，运行期只创建本轮工具面白名单内的函数。
- 通用参数：项目命名空间与项目名，操作字段按操作名校验。
- 配置格式：解释 `gitlab.json` 为 GitLab 配置段，不产出配置工具。
- 调用：构造 GitLab 操作请求，调用共享基础项目的 API 客户端，并把响应 JSON 作为工具 data 交回。

## 边界外

- 不含访问令牌提供方与 HTTP 传输实现。
- 不含节点类型与执行运行器。
- 不含工具注册时机与工具白名单判定。
