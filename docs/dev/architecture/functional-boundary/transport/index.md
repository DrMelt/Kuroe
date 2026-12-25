# 传输层

上层结构见[项目结构](../index.md)。

```mermaid
flowchart TD
    Contract["传输契约<br>Kuroe/Transport/Contract"]
    ClientContract["统一客户端接口<br>Kuroe/Transport/Client/Contract"]
    ClientLocal["客户端本地实现<br>Kuroe/Transport/Client/Local"]
    HttpClient["HTTP 客户端实现<br>Kuroe/Transport/Http/Client"]
    Protocol["HTTP 协议<br>Kuroe/Transport/Http/Protocol"]
    HttpServer["HTTP 服务端适配<br>Kuroe/Transport/Http/Server"]

    HttpClient --> Contract
    HttpClient --> Protocol
    HttpClient --> ClientContract
    Protocol --> Contract
    HttpServer --> Protocol
    ClientLocal --> ClientContract
```

| 子域 | 项目 | 文件 |
| --- | --- | --- |
| 传输契约 | `Kuroe.Transport.Contract` | [kuroe-transport-contract](kuroe-transport-contract.md) |
| 统一客户端接口 | `Kuroe.Transport.Client.Contract` | [kuroe-transport-client-contract](kuroe-transport-client-contract.md) |
| 客户端本地实现 | `Kuroe.Transport.Client.Local` | [kuroe-transport-client-local](kuroe-transport-client-local.md) |
| HTTP 客户端实现 | `Kuroe.Transport.Http.Client` | [kuroe-transport-http-client](kuroe-transport-http-client.md) |
| HTTP 协议 | `Kuroe.Transport.Http.Protocol` | [kuroe-transport-http-protocol](kuroe-transport-http-protocol.md) |
| HTTP 服务端适配 | `Kuroe.Transport.Http.Server` | [kuroe-transport-http-server](kuroe-transport-http-server.md) |
