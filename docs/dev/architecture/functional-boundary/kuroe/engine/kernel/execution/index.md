# Kuroe/Engine/Kernel/Execution

上层结构见[Kuroe/Engine/Kernel](../index.md)。

```mermaid
flowchart TD
    Contract["Contract<br>Kuroe/Engine/Kernel/Execution/Contract"]
    Core["Core<br>Kuroe/Engine/Kernel/Execution/Core"]
    Record["Record<br>Kuroe/Engine/Kernel/Execution/Record"]

    Core --> Contract
    Record --> Contract
```

| 目录 | 项目 | 文件 |
| --- | --- | --- |
| Contract | `Kuroe.Kernel.Execution.Contract` | [kuroe-kernel-execution-contract](contract/kuroe-kernel-execution-contract.md) |
| Core | `Kuroe.Kernel.Execution` | [kuroe-kernel-execution](core/kuroe-kernel-execution.md) |
| Record | `Kuroe.Kernel.Execution.Record.Contract` | [kuroe-kernel-execution-record-contract](record/contract/kuroe-kernel-execution-record-contract.md) |
