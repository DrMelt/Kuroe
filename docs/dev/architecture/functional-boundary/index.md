# 项目结构

```mermaid
flowchart TD
    LEntry["宿主入口<br>Kuroe/Entry/{Cli,Console,Server}"]
    LPresentation["展示层<br>Kuroe/Presentation/{Contract,Core}"]
    LApplication["代码接口<br>Kuroe/Application/{Model,Contract,Core}"]
    LTransport["传输层<br>Kuroe/Transport/{Client/{Contract,Local},Contract,Http/{Client,Protocol,Server}}"]
    LHost["宿主<br>Kuroe/Engine/Host/{Ability,Assistant,Composition,FlowIntegration,Platform}"]
    LFlow["流程实现<br>Kuroe/Engine/Flow/{Catalog,Compilation,Control,Graph,Persistence,Record}<br>Kuroe/Engine/Maf/{Compilation,Control,Definition,Persistence,Record}<br>Kuroe/Engine/CodeFlow"]
    LDescription["流程描述<br>Kuroe/Engine/FlowDescription"]
    LKernel["内核<br>Kuroe/Engine/Kernel"]
    LSystem["系统能力<br>FileSystem<br>Process"]

    LEntry --> LPresentation
    LEntry --> LTransport
    LEntry --> LApplication
    LEntry --> LHost
    LEntry --> LKernel
    LPresentation --> LTransport
    LPresentation --> LApplication
    LTransport --> LApplication
    LApplication --> LDescription
    LApplication --> LFlow
    LApplication --> LHost
    LApplication --> LKernel
    LApplication --> LSystem
    LHost --> LFlow
    LHost --> LDescription
    LHost --> LKernel
    LHost --> LSystem
    LFlow --> LDescription
    LFlow --> LKernel
    LDescription --> LKernel
    LKernel --> LSystem
```

| 域 | 文件 |
| --- | --- |
| 宿主入口 | [entry](entry/index.md) |
| 展示层 | [presentation](presentation/index.md) |
| 代码接口 | [application](application/index.md) |
| 传输层 | [transport](transport/index.md) |
| 宿主 | [host](host/index.md) |
| 流程实现 | [flow](flow/index.md) |
| 流程描述 | [description](description/index.md) |
| 内核 | [kernel](kernel/index.md) |
| 系统能力 | [system](system/index.md) |
