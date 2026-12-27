# Kuroe/Engine/Flow

上层结构见[Kuroe/Engine](../index.md)。

```mermaid
flowchart TD
    Catalog["Catalog<br>Kuroe/Engine/Flow/Catalog"]
    Compilation["Compilation<br>Kuroe/Engine/Flow/Compilation"]
    Control["Control<br>Kuroe/Engine/Flow/Control"]
    Graph["Graph<br>Kuroe/Engine/Flow/Graph"]
    Persistence["Persistence<br>Kuroe/Engine/Flow/Persistence"]
    Record["Record<br>Kuroe/Engine/Flow/Record"]

    Catalog --> Graph
    Compilation --> Graph
    Control --> Catalog
    Control --> Graph
    Control --> Record
    Persistence --> Graph
    Persistence --> Record
    Record --> Graph
```

| 目录 | 项目 | 文件 |
| --- | --- | --- |
| Catalog | `Kuroe.Flow.Catalog.Contract` | [kuroe-flow-catalog-contract](catalog/contract/kuroe-flow-catalog-contract.md) |
| Compilation | `Kuroe.Flow.Compilation` | [kuroe-flow-compilation](compilation/core/kuroe-flow-compilation.md) |
| Control | `Kuroe.Flow.Control` | [kuroe-flow-control](control/core/kuroe-flow-control.md) |
| Graph | `Kuroe.Flow.Graph.Contract` | [kuroe-flow-graph-contract](graph/contract/kuroe-flow-graph-contract.md) |
| Persistence | `Kuroe.Flow.Persistence.Serialization.Graph` | [kuroe-flow-persistence-serialization-graph](persistence/serialization/graph/core/kuroe-flow-persistence-serialization-graph.md) |
| Record | `Kuroe.Flow.Record.Contract` | [kuroe-flow-record-contract](record/contract/kuroe-flow-record-contract.md) |
