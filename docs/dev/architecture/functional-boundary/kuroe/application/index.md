# Kuroe/Application

上层结构见[Kuroe](../index.md)。

```mermaid
flowchart TD
    Contract["Contract<br>Kuroe/Application/Contract"]
    Core["Core<br>Kuroe/Application/Core"]
    Model["Model<br>Kuroe/Application/Model"]

    Contract --> Model
    Core --> Contract
    Core --> Model
```

| 目录 | 项目 | 文件 |
| --- | --- | --- |
| Contract | `Kuroe.Application.Contract` | [kuroe-application-contract](contract/kuroe-application-contract.md) |
| Core | `Kuroe.Application` | [kuroe-application](core/kuroe-application.md) |
| Model | `Kuroe.Application.Model` | [kuroe-application-model](model/kuroe-application-model.md) |
