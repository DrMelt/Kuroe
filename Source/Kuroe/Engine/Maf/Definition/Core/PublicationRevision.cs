using System.Globalization;

namespace Kuroe.Maf.Definition;

/// <summary>节点发布版本的递增序号。0 表示未给出，1 表示首次发布。</summary>
public readonly record struct PublicationRevision(long Value)
{
    /// <summary>未给出的版本。</summary>
    public static PublicationRevision None => new(0);

    /// <summary>首次发布版本。</summary>
    public static PublicationRevision Initial => new(1);

    /// <summary>下一个发布版本。</summary>
    public PublicationRevision Next() => new(Value + 1);

    /// <summary>左值是否大于右值。</summary>
    public static bool operator >(PublicationRevision left, PublicationRevision right) =>
        left.Value > right.Value;

    /// <summary>左值是否小于右值。</summary>
    public static bool operator <(PublicationRevision left, PublicationRevision right) =>
        left.Value < right.Value;

    /// <summary>左值是否大于或等于右值。</summary>
    public static bool operator >=(PublicationRevision left, PublicationRevision right) =>
        left.Value >= right.Value;

    /// <summary>左值是否小于或等于右值。</summary>
    public static bool operator <=(PublicationRevision left, PublicationRevision right) =>
        left.Value <= right.Value;

    /// <inheritdoc/>
    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
}