# 宿主装配

上层结构见[宿主](../index.md)。

```mermaid
flowchart TD
    Composition["核心服务与装配<br>Kuroe/Engine/Host/Composition"]
    Library["共享流程库<br>Kuroe/Engine/Host/FlowIntegration/Library"]
    GraphFlow["图流程装配<br>Kuroe/Engine/Host/FlowIntegration/GraphFlow"]
    Maf["MAF 装配<br>Kuroe/Engine/Host/FlowIntegration/Maf"]
    Flow["流程实现共同装配<br>Kuroe/Engine/Host/FlowIntegration/Flow"]
    Example["内置流程示例<br>Kuroe/Engine/Host/FlowIntegration/Example"]
    HostInput["宿主开始输入<br>Kuroe/Engine/Host/FlowIntegration/HostInput"]
    Assistant["内置助手<br>Kuroe/Engine/Host/Assistant"]
    Flow --> Composition
    Flow --> Library
    Flow --> GraphFlow
    Flow --> Maf
    Example --> Composition
    Example --> Library
    Example --> HostInput
    GraphFlow --> Composition
    GraphFlow --> Library
    GraphFlow --> HostInput
    Assistant --> Composition
```

| 子域 | 项目 | 文件 |
| --- | --- | --- |
| 核心服务与装配 | `Kuroe.Host.Composition` | [kuroe-host-composition](composition/kuroe-host-composition.md) |
| 共享流程库 | `Kuroe.Host.FlowIntegration.Library` | [kuroe-host-flow-integration-library](library/kuroe-host-flow-integration-library.md) |
| 共享流程库 | `Kuroe.Host.FlowIntegration.Library.FileSystem.Contract` | [kuroe-host-flow-integration-library-file-system-contract](library/kuroe-host-flow-integration-library-file-system-contract.md) |
| 共享流程库 | `Kuroe.Host.FlowIntegration.Library.FileSystem` | [kuroe-host-flow-integration-library-file-system](library/kuroe-host-flow-integration-library-file-system.md) |
| 图流程装配 | `Kuroe.Host.FlowIntegration.GraphFlow` | [kuroe-host-flow-integration-graph-flow](graph-flow/kuroe-host-flow-integration-graph-flow.md) |
| MAF 装配 | `Kuroe.Host.FlowIntegration.Maf` | [kuroe-host-flow-integration-maf](maf/kuroe-host-flow-integration-maf.md) |
| 流程实现共同装配 | `Kuroe.Host.FlowIntegration.Flow` | [kuroe-host-flow-integration-flow](flow/kuroe-host-flow-integration-flow.md) |
| 内置流程示例 | `Kuroe.Host.FlowIntegration.Example` | [kuroe-host-flow-integration-example](example/kuroe-host-flow-integration-example.md) |
| 宿主开始输入 | `Kuroe.Host.FlowIntegration.HostInput` | [kuroe-host-flow-integration-host-input](host-input/kuroe-host-flow-integration-host-input.md) |
| 内置助手 | `Kuroe.Host.Assistant` | [kuroe-host-assistant](assistant/kuroe-host-assistant.md) |