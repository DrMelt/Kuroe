namespace Kuroe.Kernel.Execution.Contract.Data;

/// <summary>一次执行数据中的一条格式名与负载文本。格式与负载都由执行实现定义，内核只保存与转交，不解释内容。</summary>
public sealed record ExecutionPayload(
    string Format,
    string Payload);
