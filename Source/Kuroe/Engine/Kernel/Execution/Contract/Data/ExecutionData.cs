namespace Kuroe.Kernel.Execution.Contract.Data;

/// <summary>一次执行附带的完整执行数据：格式名与负载条目。格式与负载都由执行实现定义，内核只保存与转交，不解释内容。
/// 建立时校验格式名非空白且唯一、负载非 null，并复制载荷条目。</summary>
public sealed record ExecutionData
{
    /// <summary>按给定载荷建立执行数据，格式名空白或重复、条目或负载为空时抛出异常。</summary>
    /// <param name="payloads">载荷条目，按给定顺序。</param>
    public ExecutionData(IReadOnlyList<ExecutionPayload> payloads)
    {
        ArgumentNullException.ThrowIfNull(payloads);
        HashSet<string> formats = [];
        foreach (ExecutionPayload payload in payloads)
        {
            if (payload is null)
            {
                throw new ArgumentException("执行数据不能包含空的载荷。", nameof(payloads));
            }

            if (string.IsNullOrWhiteSpace(payload.Format))
            {
                throw new ArgumentException("执行数据格式不能为空白。", nameof(payloads));
            }

            if (payload.Payload is null)
            {
                throw new ArgumentException($"执行数据格式 {payload.Format} 缺少负载。", nameof(payloads));
            }

            if (!formats.Add(payload.Format))
            {
                throw new ArgumentException($"执行数据格式 {payload.Format} 重复。", nameof(payloads));
            }
        }

        ExecutionPayload[] copy = [.. payloads];
        Payloads = Array.AsReadOnly(copy);
    }

    /// <summary>载荷条目，按给定顺序。</summary>
    public IReadOnlyList<ExecutionPayload> Payloads { get; }

    /// <summary>没有执行数据。</summary>
    public static ExecutionData Empty { get; } = new([]);

    /// <summary>按给定载荷构造执行数据。</summary>
    public static ExecutionData Of(params ExecutionPayload[] payloads) => new(payloads);

    /// <summary>数据是否为空。</summary>
    public bool IsEmpty => Payloads.Count == 0;

    /// <summary>按格式查找载荷，没有时为空。</summary>
    public ExecutionPayload? Find(string format) =>
        Payloads.FirstOrDefault(payload => payload.Format == format);

    /// <summary>写入或替换同一格式的载荷，内容不变时返回当前数据。</summary>
    public ExecutionData Put(ExecutionPayload payload)
    {
        ExecutionPayload[] payloads = [.. Payloads];
        int index = Array.FindIndex(payloads, existing => existing.Format == payload.Format);
        if (index >= 0)
        {
            if (payloads[index] == payload)
            {
                return this;
            }

            payloads[index] = payload;
        }
        else
        {
            payloads = [.. payloads, payload];
        }

        return new(payloads);
    }

    /// <summary>移除给定格式的载荷，没有时返回当前数据。</summary>
    public ExecutionData Remove(string format)
    {
        ExecutionPayload[] remaining = [.. Payloads.Where(payload => payload.Format != format)];

        return remaining.Length == Payloads.Count ? this : new(remaining);
    }

    /// <summary>按条目序列判等。</summary>
    public bool Equals(ExecutionData? other) =>
        other is not null && Payloads.SequenceEqual(other.Payloads);

    /// <summary>按条目序列组合哈希。</summary>
    public override int GetHashCode()
    {
        HashCode hash = new();
        foreach (ExecutionPayload payload in Payloads)
        {
            hash.Add(payload);
        }

        return hash.ToHashCode();
    }
}
