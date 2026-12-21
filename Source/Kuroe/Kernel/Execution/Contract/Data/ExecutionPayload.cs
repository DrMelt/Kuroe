namespace Kuroe.Kernel.Execution.Contract.Data;

/// <summary>一次执行附带的格式名与负载文本。格式由执行实现解释，内核只保存与转交，不解释负载。</summary>
public sealed record ExecutionPayload(
    string Format,
    string Payload);
