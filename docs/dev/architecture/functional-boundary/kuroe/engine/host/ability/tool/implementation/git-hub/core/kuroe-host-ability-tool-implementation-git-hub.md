# Kuroe.Host.Ability.Tool.Implementation.GitHub

GitHub App 工具组：读取仓库、列出 Issue、读取拉取请求、创建 Issue、创建评论与创建 Check Run。工具在调用时按安装身份访问 GitHub REST API。

## 职责

- 工具源：装配期提供工具定义，运行期只创建本轮工具面白名单内的函数。
- 通用参数：仓库拥有者、仓库名与可选安装标识，操作字段按操作名校验。
- 配置格式：解释 `github.json` 为 GitHub App 配置段，不产出配置工具。
- 调用：构造 GitHub 操作请求，调用共享基础项目的 API 客户端，并把响应 JSON 作为工具 data 交回。

## 边界外

- 不含 JWT、安装令牌缓存与 HTTP 传输实现。
- 不含节点类型与执行运行器。
- 不含工具注册时机与工具白名单判定。
