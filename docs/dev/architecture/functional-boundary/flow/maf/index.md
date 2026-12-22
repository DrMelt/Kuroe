# MAF 流程

上层结构见[流程实现](../index.md)。

```mermaid
flowchart TD
    Definition["定义<br>Kuroe/Engine/Maf/Definition"]
    Compilation["编译<br>Kuroe/Engine/Maf/Compilation"]
    Control["控制<br>Kuroe/Engine/Maf/Control"]
    Record["记录<br>Kuroe/Engine/Maf/Record"]
    Persistence["持久化<br>Kuroe/Engine/Maf/Persistence"]
    Compilation --> Definition
    Control --> Record
    Control --> Definition
    Persistence --> Record
```

| 子域 | 项目 | 文件 |
| --- | --- | --- |
| 定义 | `Kuroe.Maf.Definition` | [kuroe-maf-definition](kuroe-maf-definition.md) |
| 编译 | `Kuroe.Maf.Compilation.Contract` | [kuroe-maf-compilation-contract](kuroe-maf-compilation-contract.md) |
| 编译 | `Kuroe.Maf.Compilation` | [kuroe-maf-compilation](kuroe-maf-compilation.md) |
| 控制 | `Kuroe.Maf.Control` | [kuroe-maf-control](kuroe-maf-control.md) |
| 记录 | `Kuroe.Maf.Record.Contract` | [kuroe-maf-record-contract](kuroe-maf-record-contract.md) |
| 持久化 | `Kuroe.Maf.Persistence` | [kuroe-maf-persistence](kuroe-maf-persistence.md) |