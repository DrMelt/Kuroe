# Kuroe/Engine/Host/Ability

上层结构见[Kuroe/Engine/Host](../index.md)。

```mermaid
flowchart TD
    Forgejo["Forgejo<br>Kuroe/Engine/Host/Ability/Forgejo"]
    GitHub["GitHub<br>Kuroe/Engine/Host/Ability/GitHub"]
    GitLab["GitLab<br>Kuroe/Engine/Host/Ability/GitLab"]
    Gitea["Gitea<br>Kuroe/Engine/Host/Ability/Gitea"]
    Node["Node<br>Kuroe/Engine/Host/Ability/Node"]
    Runner["Runner<br>Kuroe/Engine/Host/Ability/Runner"]
    Tool["Tool<br>Kuroe/Engine/Host/Ability/Tool"]

    Node --> Forgejo
    Node --> GitHub
    Node --> GitLab
    Node --> Gitea
    Node --> Runner
    Node --> Tool
    Runner --> Forgejo
    Runner --> GitHub
    Runner --> GitLab
    Runner --> Gitea
    Runner --> Tool
    Tool --> Forgejo
    Tool --> GitHub
    Tool --> GitLab
    Tool --> Gitea
```

| 目录 | 项目 | 文件 |
| --- | --- | --- |
| Forgejo | `Kuroe.Host.Ability.Forgejo` | [kuroe-host-ability-forgejo](forgejo/core/kuroe-host-ability-forgejo.md) |
| GitHub | `Kuroe.Host.Ability.GitHub` | [kuroe-host-ability-git-hub](git-hub/core/kuroe-host-ability-git-hub.md) |
| GitLab | `Kuroe.Host.Ability.GitLab` | [kuroe-host-ability-git-lab](git-lab/core/kuroe-host-ability-git-lab.md) |
| Gitea | `Kuroe.Host.Ability.Gitea` | [kuroe-host-ability-gitea](gitea/core/kuroe-host-ability-gitea.md) |
| Node |  | [Node](node/index.md) |
| Runner |  | [Runner](runner/index.md) |
| Tool |  | [Tool](tool/index.md) |
