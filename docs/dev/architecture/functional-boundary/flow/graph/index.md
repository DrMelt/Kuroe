# 图流程

上层结构见[流程实现](../index.md)。

```mermaid
flowchart TD
    Record["记录<br>Kuroe/Engine/Flow/Record"]
    GraphModel["模型<br>Kuroe/Engine/Flow/Graph"]
    Catalog["目录契约<br>Kuroe/Engine/Flow/Catalog/Contract"]
    Compilation["编译<br>Kuroe/Engine/Flow/Compilation"]
    Control["控制<br>Kuroe/Engine/Flow/Control"]
    Persistence["持久化<br>Kuroe/Engine/Flow/Persistence"]
    Record --> GraphModel
    Catalog --> GraphModel
    Compilation --> GraphModel
    Control --> Catalog
    Control --> Record
    Control --> GraphModel
    Persistence --> Record
    Persistence --> GraphModel
```

| 子域 | 项目 | 文件 |
| --- | --- | --- |
| 记录 | `Kuroe.Flow.Record.Contract` | [kuroe-flow-record-contract](kuroe-flow-record-contract.md) |
| 模型 | `Kuroe.Flow.Graph.Contract` | [kuroe-flow-graph-contract](kuroe-flow-graph-contract.md) |
| 目录契约 | `Kuroe.Flow.Catalog.Contract` | [kuroe-flow-catalog-contract](kuroe-flow-catalog-contract.md) |
| 编译 | `Kuroe.Flow.Compilation` | [kuroe-flow-compilation](kuroe-flow-compilation.md) |
| 控制 | `Kuroe.Flow.Control` | [kuroe-flow-control](kuroe-flow-control.md) |
| 持久化 | `Kuroe.Flow.Persistence.Serialization.Graph` | [kuroe-flow-persistence-serialization-graph](kuroe-flow-persistence-serialization-graph.md) |