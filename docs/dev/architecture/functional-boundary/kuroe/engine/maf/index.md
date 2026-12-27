# Kuroe/Engine/Maf

上层结构见[Kuroe/Engine](../index.md)。

```mermaid
flowchart TD
    Compilation["Compilation<br>Kuroe/Engine/Maf/Compilation"]
    Control["Control<br>Kuroe/Engine/Maf/Control"]
    Definition["Definition<br>Kuroe/Engine/Maf/Definition"]
    Persistence["Persistence<br>Kuroe/Engine/Maf/Persistence"]
    Record["Record<br>Kuroe/Engine/Maf/Record"]

    Compilation --> Definition
    Control --> Definition
    Control --> Record
    Persistence --> Record
```

| 目录 | 项目 | 文件 |
| --- | --- | --- |
| Compilation |  | [Compilation](compilation/index.md) |
| Control | `Kuroe.Maf.Control` | [kuroe-maf-control](control/core/kuroe-maf-control.md) |
| Definition | `Kuroe.Maf.Definition` | [kuroe-maf-definition](definition/core/kuroe-maf-definition.md) |
| Persistence | `Kuroe.Maf.Persistence` | [kuroe-maf-persistence](persistence/core/kuroe-maf-persistence.md) |
| Record | `Kuroe.Maf.Record.Contract` | [kuroe-maf-record-contract](record/contract/kuroe-maf-record-contract.md) |
