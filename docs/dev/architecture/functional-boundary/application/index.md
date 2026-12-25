# 代码接口

上层结构见[项目结构](../index.md)。

```mermaid
flowchart TD
    Model["共享模型<br>Kuroe/Application/Model"]
    Contract["契约<br>Kuroe/Application/Contract"]
    Core["实现<br>Kuroe/Application/Core"]

    Contract --> Model
    Core --> Contract
    Core --> Model
```

| 子域 | 项目 | 文件 |
| --- | --- | --- |
| 共享模型 | `Kuroe.Application.Model` | [kuroe-application-model](kuroe-application-model.md) |
| 契约 | `Kuroe.Application.Contract` | [kuroe-application-contract](kuroe-application-contract.md) |
| 实现 | `Kuroe.Application` | [kuroe-application](kuroe-application.md) |
