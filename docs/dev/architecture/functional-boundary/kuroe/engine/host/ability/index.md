# Kuroe/Engine/Host/Ability

上层结构见[Kuroe/Engine/Host](../index.md)。

```mermaid
flowchart TD
    Node["Node<br>Kuroe/Engine/Host/Ability/Node"]
    Runner["Runner<br>Kuroe/Engine/Host/Ability/Runner"]
    Tool["Tool<br>Kuroe/Engine/Host/Ability/Tool"]

    Node --> Runner
    Node --> Tool
    Runner --> Tool
```

| 目录 | 项目 | 文件 |
| --- | --- | --- |
| Node |  | [Node](node/index.md) |
| Runner |  | [Runner](runner/index.md) |
| Tool |  | [Tool](tool/index.md) |
