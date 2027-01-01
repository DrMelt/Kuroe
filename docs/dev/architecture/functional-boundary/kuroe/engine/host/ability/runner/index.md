# Kuroe/Engine/Host/Ability/Runner

上层结构见[Kuroe/Engine/Host/Ability](../index.md)。

```mermaid
flowchart TD
    Approval["Approval<br>Kuroe/Engine/Host/Ability/Runner/Approval"]
    Command["Command<br>Kuroe/Engine/Host/Ability/Runner/Command"]
    Contract["Contract<br>Kuroe/Engine/Host/Ability/Runner/Contract"]
    File["File<br>Kuroe/Engine/Host/Ability/Runner/File"]
    Forgejo["Forgejo<br>Kuroe/Engine/Host/Ability/Runner/Forgejo"]
    GitHub["GitHub<br>Kuroe/Engine/Host/Ability/Runner/GitHub"]
    GitLab["GitLab<br>Kuroe/Engine/Host/Ability/Runner/GitLab"]
    Gitea["Gitea<br>Kuroe/Engine/Host/Ability/Runner/Gitea"]
    Input["Input<br>Kuroe/Engine/Host/Ability/Runner/Input"]
    Llm["Llm<br>Kuroe/Engine/Host/Ability/Runner/Llm"]

    Llm --> Contract
```

| 目录 | 项目 | 文件 |
| --- | --- | --- |
| Approval | `Kuroe.Host.Ability.Runner.Approval` | [kuroe-host-ability-runner-approval](approval/core/kuroe-host-ability-runner-approval.md) |
| Command | `Kuroe.Host.Ability.Runner.Command` | [kuroe-host-ability-runner-command](command/core/kuroe-host-ability-runner-command.md) |
| Contract | `Kuroe.Host.Ability.Runner.Contract` | [kuroe-host-ability-runner-contract](contract/kuroe-host-ability-runner-contract.md) |
| File | `Kuroe.Host.Ability.Runner.File` | [kuroe-host-ability-runner-file](file/core/kuroe-host-ability-runner-file.md) |
| Forgejo | `Kuroe.Host.Ability.Runner.Forgejo` | [kuroe-host-ability-runner-forgejo](forgejo/core/kuroe-host-ability-runner-forgejo.md) |
| GitHub | `Kuroe.Host.Ability.Runner.GitHub` | [kuroe-host-ability-runner-git-hub](git-hub/core/kuroe-host-ability-runner-git-hub.md) |
| GitLab | `Kuroe.Host.Ability.Runner.GitLab` | [kuroe-host-ability-runner-git-lab](git-lab/core/kuroe-host-ability-runner-git-lab.md) |
| Gitea | `Kuroe.Host.Ability.Runner.Gitea` | [kuroe-host-ability-runner-gitea](gitea/core/kuroe-host-ability-runner-gitea.md) |
| Input | `Kuroe.Host.Ability.Runner.Input` | [kuroe-host-ability-runner-input](input/core/kuroe-host-ability-runner-input.md) |
| Llm | `Kuroe.Host.Ability.Runner.Llm` | [kuroe-host-ability-runner-llm](llm/core/kuroe-host-ability-runner-llm.md) |
