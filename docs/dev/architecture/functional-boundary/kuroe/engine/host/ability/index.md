# Kuroe/Engine/Host/Ability

上层结构见[Kuroe/Engine/Host](../index.md)。

```mermaid
flowchart TD
    GitHub["GitHub<br>Kuroe/Engine/Host/Ability/GitHub"]
    GitLab["GitLab<br>Kuroe/Engine/Host/Ability/GitLab"]
    Node["Node<br>Kuroe/Engine/Host/Ability/Node"]
    Runner["Runner<br>Kuroe/Engine/Host/Ability/Runner"]
    Tool["Tool<br>Kuroe/Engine/Host/Ability/Tool"]

    Node --> GitHub
    Node --> GitLab
    Node --> Runner
    Node --> Tool
    Runner --> GitHub
    Runner --> GitLab
    Runner --> Tool
    Tool --> GitHub
    Tool --> GitLab
```

| 目录 | 项目 | 文件 |
| --- | --- | --- |
| GitHub | `Kuroe.Host.Ability.GitHub` | [kuroe-host-ability-git-hub](git-hub/core/kuroe-host-ability-git-hub.md) |
| GitLab | `Kuroe.Host.Ability.GitLab` | [kuroe-host-ability-git-lab](git-lab/core/kuroe-host-ability-git-lab.md) |
| Node |  | [Node](node/index.md) |
| Runner |  | [Runner](runner/index.md) |
| Tool |  | [Tool](tool/index.md) |
