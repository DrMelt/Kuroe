# 展示层

上层结构见[项目结构](../index.md)。

```mermaid
flowchart TD
    Contract["契约<br>Kuroe/Presentation/Contract"]
    Core["实现<br>Kuroe/Presentation/Core"]

    Core --> Contract
```

| 子域 | 项目 | 文件 |
| --- | --- | --- |
| 契约 | `Kuroe.Presentation.Contract` | [kuroe-presentation-contract](kuroe-presentation-contract.md) |
| 实现 | `Kuroe.Presentation` | [kuroe-presentation](kuroe-presentation.md) |
