# 流程描述

上层结构见[项目结构](../index.md)。

```mermaid
flowchart TD
    Description["描述<br>Kuroe/Engine/FlowDescription/Description"]
    Definition["定义<br>Kuroe/Engine/FlowDescription/Definition"]
    Semantics["语义<br>Kuroe/Engine/FlowDescription/Semantics"]
    Compilation["编译<br>Kuroe/Engine/FlowDescription/Compilation"]
    Json["文件格式<br>Kuroe/Engine/FlowDescription/Json"]
    Definition --> Description
    Semantics --> Definition
    Compilation --> Description
    Compilation --> Definition
    Compilation --> Semantics
    Json --> Description
```

| 子域 | 项目 | 文件 |
| --- | --- | --- |
| 描述 | `Kuroe.FlowDescription.Description.Contract` | [kuroe-flow-description-description-contract](flow-description/kuroe-flow-description-description-contract.md) |
| 定义 | `Kuroe.FlowDescription.Definition.Contract` | [kuroe-flow-description-definition-contract](flow-description/kuroe-flow-description-definition-contract.md) |
| 语义 | `Kuroe.FlowDescription.Semantics.Contract` | [kuroe-flow-description-semantics-contract](semantics/kuroe-flow-description-semantics-contract.md) |
| 语义 | `Kuroe.FlowDescription.Semantics` | [kuroe-flow-description-semantics](semantics/kuroe-flow-description-semantics.md) |
| 编译 | `Kuroe.FlowDescription.Compilation.Contract` | [kuroe-flow-description-compilation-contract](flow-description/kuroe-flow-description-compilation-contract.md) |
| 编译 | `Kuroe.FlowDescription.Compilation` | [kuroe-flow-description-compilation](flow-description/kuroe-flow-description-compilation.md) |
| 文件格式 | `Kuroe.FlowDescription.Json.Contract` | [kuroe-flow-description-json-contract](flow-description/kuroe-flow-description-json-contract.md) |
| 文件格式 | `Kuroe.FlowDescription.Json` | [kuroe-flow-description-json](flow-description/kuroe-flow-description-json.md) |