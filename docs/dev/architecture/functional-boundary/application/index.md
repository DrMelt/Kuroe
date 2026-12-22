# 代码接口

上层结构见[项目结构](../index.md)。统一的代码接口是核心能力的唯一入口，网络接口与展示层都建立在它之上。

```mermaid
flowchart TD
    Contract["契约<br>Kuroe/Application/Contract"]
    Core["实现<br>Kuroe/Application"]
```

| 子域 | 项目 | 文件 |
| --- | --- | --- |
| 契约 | `Kuroe.Application.Contract` | [kuroe-application-contract](kuroe-application-contract.md) |
| 实现 | `Kuroe.Application` | [kuroe-application](kuroe-application.md) |
