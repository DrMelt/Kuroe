# Kuroe/Transport/Http

上层结构见[Kuroe/Transport](../index.md)。

```mermaid
flowchart TD
    Client["Client<br>Kuroe/Transport/Http/Client"]
    Protocol["Protocol<br>Kuroe/Transport/Http/Protocol"]
    Server["Server<br>Kuroe/Transport/Http/Server"]

    Client --> Protocol
    Server --> Protocol
```

| 目录 | 项目 | 文件 |
| --- | --- | --- |
| Client | `Kuroe.Transport.Http.Client` | [kuroe-transport-http-client](client/kuroe-transport-http-client.md) |
| Protocol | `Kuroe.Transport.Http.Protocol` | [kuroe-transport-http-protocol](protocol/kuroe-transport-http-protocol.md) |
| Server | `Kuroe.Transport.Http.Server` | [kuroe-transport-http-server](server/kuroe-transport-http-server.md) |
