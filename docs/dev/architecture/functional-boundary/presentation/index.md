# 展示层

上层结构见[项目结构](../index.md)。展示层负责页面结构与显示方式，只依赖统一的代码接口。

```mermaid
flowchart TD
    Contract["契约<br>Kuroe/Presentation/Contract"]
    Core["实现<br>Kuroe/Presentation"]
```

| 子域 | 项目 | 文件 |
| --- | --- | --- |
| 契约 | `Kuroe.Presentation.Contract` | [kuroe-presentation-contract](kuroe-presentation-contract.md) |
| 实现 | `Kuroe.Presentation` | [kuroe-presentation](kuroe-presentation.md) |
