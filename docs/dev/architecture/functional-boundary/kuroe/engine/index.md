# Kuroe/Engine

上层结构见[Kuroe](../index.md)。

```mermaid
flowchart TD
    CodeFlow["CodeFlow<br>Kuroe/Engine/CodeFlow"]
    Flow["Flow<br>Kuroe/Engine/Flow"]
    FlowDescription["FlowDescription<br>Kuroe/Engine/FlowDescription"]
    Host["Host<br>Kuroe/Engine/Host"]
    Kernel["Kernel<br>Kuroe/Engine/Kernel"]
    Maf["Maf<br>Kuroe/Engine/Maf"]

    CodeFlow --> Kernel
    Flow --> FlowDescription
    Flow --> Kernel
    FlowDescription --> Kernel
    Host --> CodeFlow
    Host --> Flow
    Host --> FlowDescription
    Host --> Kernel
    Host --> Maf
    Maf --> FlowDescription
    Maf --> Kernel
```

| 目录 | 项目 | 文件 |
| --- | --- | --- |
| CodeFlow |  | [CodeFlow](code-flow/index.md) |
| Flow |  | [Flow](flow/index.md) |
| FlowDescription |  | [FlowDescription](flow-description/index.md) |
| Host |  | [Host](host/index.md) |
| Kernel |  | [Kernel](kernel/index.md) |
| Maf |  | [Maf](maf/index.md) |
