# Kuroe/Engine/FlowDescription

上层结构见[Kuroe/Engine](../index.md)。

```mermaid
flowchart TD
    Compilation["Compilation<br>Kuroe/Engine/FlowDescription/Compilation"]
    Definition["Definition<br>Kuroe/Engine/FlowDescription/Definition"]
    Description["Description<br>Kuroe/Engine/FlowDescription/Description"]
    Json["Json<br>Kuroe/Engine/FlowDescription/Json"]
    Semantics["Semantics<br>Kuroe/Engine/FlowDescription/Semantics"]

    Compilation --> Definition
    Compilation --> Description
    Compilation --> Semantics
    Definition --> Description
    Json --> Description
    Semantics --> Definition
```

| 目录 | 项目 | 文件 |
| --- | --- | --- |
| Compilation |  | [Compilation](compilation/index.md) |
| Definition | `Kuroe.FlowDescription.Definition.Contract` | [kuroe-flow-description-definition-contract](definition/contract/kuroe-flow-description-definition-contract.md) |
| Description | `Kuroe.FlowDescription.Description.Contract` | [kuroe-flow-description-description-contract](description/contract/kuroe-flow-description-description-contract.md) |
| Json |  | [Json](json/index.md) |
| Semantics |  | [Semantics](semantics/index.md) |
