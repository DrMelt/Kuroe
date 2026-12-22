namespace Kuroe.FlowDescription.Description.Contract;

/// <summary>输出校验里统计个数的比较词表：统计出的个数与给定值比较。</summary>
public enum OutputComparisonDescription
{
    /// <summary>不少于给定值。</summary>
    AtLeast,

    /// <summary>不多于给定值。</summary>
    AtMost,

    /// <summary>恰好等于给定值。</summary>
    Exactly,
}