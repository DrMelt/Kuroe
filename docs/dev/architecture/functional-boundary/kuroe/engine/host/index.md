# Kuroe/Engine/Host

上层结构见[Kuroe/Engine](../index.md)。

```mermaid
flowchart TD
    Ability["Ability<br>Kuroe/Engine/Host/Ability"]
    Assistant["Assistant<br>Kuroe/Engine/Host/Assistant"]
    Composition["Composition<br>Kuroe/Engine/Host/Composition"]
    FlowIntegration["FlowIntegration<br>Kuroe/Engine/Host/FlowIntegration"]
    Platform["Platform<br>Kuroe/Engine/Host/Platform"]

    Ability --> Platform
    Assistant --> Ability
    Assistant --> Composition
    Assistant --> Platform
    Composition --> Ability
    Composition --> Platform
    FlowIntegration --> Ability
    FlowIntegration --> Composition
    FlowIntegration --> Platform
```

| 目录 | 项目 | 文件 |
| --- | --- | --- |
| Ability |  | [Ability](ability/index.md) |
| Assistant | `Kuroe.Host.Assistant` | [kuroe-host-assistant](assistant/core/kuroe-host-assistant.md) |
| Composition | `Kuroe.Host.Composition` | [kuroe-host-composition](composition/core/kuroe-host-composition.md) |
| FlowIntegration |  | [FlowIntegration](flow-integration/index.md) |
| Platform | `Kuroe.Host.Platform` | [kuroe-host-platform](platform/kuroe-host-platform.md) |
