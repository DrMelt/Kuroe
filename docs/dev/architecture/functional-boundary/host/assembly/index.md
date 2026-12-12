# 宿主装配

上层结构见[宿主](../index.md)。

```mermaid
flowchart TD
    Composition["核心服务与装配<br>Kuroe/Host/Composition"]
    GraphFlow["图流程装配<br>Kuroe/Host/FlowIntegration/GraphFlow"]
    Maf["MAF 装配<br>Kuroe/Host/FlowIntegration/Maf"]
    Flows["流程实现共同装配<br>Kuroe/Host/FlowIntegration/Flows"]
    Examples["内置流程示例<br>Kuroe/Host/FlowIntegration/Examples"]
    HostInputs["宿主开始输入<br>Kuroe/Host/FlowIntegration/HostInputs"]
    Assistant["内置助手<br>Kuroe/Host/Assistant"]
    Flows --> Composition
    Flows --> GraphFlow
    Flows --> Maf
    Examples --> Composition
    Examples --> HostInputs
    GraphFlow --> Composition
    GraphFlow --> HostInputs
    Assistant --> Composition
```

| 子域 | 项目 | 文件 |
| --- | --- | --- |
| 核心服务与装配 | `Kuroe.Host.Composition` | [kuroe-host-composition](composition/kuroe-host-composition.md) |
| 图流程装配 | `Kuroe.Host.FlowIntegration.GraphFlow` | [kuroe-host-flow-integration-graph-flow](graph-flow/kuroe-host-flow-integration-graph-flow.md) |
| MAF 装配 | `Kuroe.Host.FlowIntegration.Maf` | [kuroe-host-flow-integration-maf](maf/kuroe-host-flow-integration-maf.md) |
| 流程实现共同装配 | `Kuroe.Host.FlowIntegration.Flows` | [kuroe-host-flow-integration-flows](flows/kuroe-host-flow-integration-flows.md) |
| 内置流程示例 | `Kuroe.Host.FlowIntegration.Examples` | [kuroe-host-flow-integration-examples](examples/kuroe-host-flow-integration-examples.md) |
| 宿主开始输入 | `Kuroe.Host.FlowIntegration.HostInputs` | [kuroe-host-flow-integration-host-inputs](host-inputs/kuroe-host-flow-integration-host-inputs.md) |
| 内置助手 | `Kuroe.Host.Assistant` | [kuroe-host-assistant](assistant/kuroe-host-assistant.md) |