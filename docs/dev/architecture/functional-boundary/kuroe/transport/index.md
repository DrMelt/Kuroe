# Kuroe/Transport

上层结构见[Kuroe](../index.md)。

```mermaid
flowchart TD
    Client["Client<br>Kuroe/Transport/Client"]
    Contract["Contract<br>Kuroe/Transport/Contract"]
    Http["Http<br>Kuroe/Transport/Http"]

    Http --> Client
    Http --> Contract
```

| 目录 | 项目 | 文件 |
| --- | --- | --- |
| Client |  | [Client](client/index.md) |
| Contract | `Kuroe.Transport.Contract` | [kuroe-transport-contract](contract/kuroe-transport-contract.md) |
| Http |  | [Http](http/index.md) |
