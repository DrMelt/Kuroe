# 节点

流程节点按 `Kind` 区分类型。定义条目写 `Name` 与 `Kind`，引用条目写 `Label` 与 `Use`，结构与接线规则见[流程定义](../flow-definition.md)。

| 类型        | 作用                         | 页面                      |
| ----------- | ---------------------------- | ------------------------- |
| `Container` | 组合成员并限定作用域         | [容器](container.md)      |
| `Llm`       | 由模型执行                   | [Llm](llm.md)             |
| `FileRead`  | 读取文件                     | [文件读取](file-read.md)  |
| `FileWrite` | 写入文件                     | [文件写入](file-write.md) |
| `Command`   | 执行命令并给出输出与完成信号 | [命令执行](command.md)    |
| `Input`     | 等用户回答                   | [输入](input.md)          |
| `Approval`  | 等用户批准                   | [审批](approval.md)       |
| `GitHub`    | 调用 GitHub REST API         | [GitHub](github.md)       |
| `GitLab`    | 调用 GitLab REST API         | [GitLab](gitlab.md)       |
| `Forgejo`   | 调用 Forgejo REST API        | [Forgejo](forgejo.md)     |
| `Gitea`     | 调用 Gitea REST API          | [Gitea](gitea.md)         |

文件必须显式写 `Kind`。

- 节点对象的结构字段见[流程定义](../flow-definition.md#节点)。
- 各页「类型参数」列出的字段写在 `Parameters` 对象里，写在节点对象上导入时报错。
- 引用节点不写 `Parameters`。
- 所有节点的 `From` 目标必须在 `Inputs` 中声明。