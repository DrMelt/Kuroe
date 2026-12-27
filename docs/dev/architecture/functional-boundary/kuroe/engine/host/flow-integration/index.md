# Kuroe/Engine/Host/FlowIntegration

上层结构见[Kuroe/Engine/Host](../index.md)。

```mermaid
flowchart TD
    Example["Example<br>Kuroe/Engine/Host/FlowIntegration/Example"]
    Flow["Flow<br>Kuroe/Engine/Host/FlowIntegration/Flow"]
    GraphFlow["GraphFlow<br>Kuroe/Engine/Host/FlowIntegration/GraphFlow"]
    HostInput["HostInput<br>Kuroe/Engine/Host/FlowIntegration/HostInput"]
    Library["Library<br>Kuroe/Engine/Host/FlowIntegration/Library"]
    Maf["Maf<br>Kuroe/Engine/Host/FlowIntegration/Maf"]

    Example --> HostInput
    Example --> Library
    Flow --> GraphFlow
    Flow --> Library
    Flow --> Maf
    GraphFlow --> HostInput
    GraphFlow --> Library
```

| 目录 | 项目 | 文件 |
| --- | --- | --- |
| Example | `Kuroe.Host.FlowIntegration.Example` | [kuroe-host-flow-integration-example](example/core/kuroe-host-flow-integration-example.md) |
| Flow | `Kuroe.Host.FlowIntegration.Flow` | [kuroe-host-flow-integration-flow](flow/core/kuroe-host-flow-integration-flow.md) |
| GraphFlow | `Kuroe.Host.FlowIntegration.GraphFlow` | [kuroe-host-flow-integration-graph-flow](graph-flow/core/kuroe-host-flow-integration-graph-flow.md) |
| HostInput | `Kuroe.Host.FlowIntegration.HostInput` | [kuroe-host-flow-integration-host-input](host-input/core/kuroe-host-flow-integration-host-input.md) |
| Library |  | [Library](library/index.md) |
| Maf | `Kuroe.Host.FlowIntegration.Maf` | [kuroe-host-flow-integration-maf](maf/core/kuroe-host-flow-integration-maf.md) |
