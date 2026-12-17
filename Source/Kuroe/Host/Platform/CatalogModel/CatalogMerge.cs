using ErrorOr;

namespace Kuroe.Host.Platform.CatalogModel;

/// <summary>导入时跳过的条目种类。</summary>
public enum CatalogMergeItemKind
{
    /// <summary>提供商。</summary>
    Provider,

    /// <summary>模型。</summary>
    Model,
}

/// <summary>合并导入时跳过的一项：条目种类、名称与拒绝原因。</summary>
/// <param name="Kind">条目种类。</param>
/// <param name="Name">条目名称。</param>
/// <param name="Error">拒绝原因。</param>
public sealed record CatalogMergeRejection(CatalogMergeItemKind Kind, string Name, Error Error)
{
    /// <summary>一条跳过说明的展示文本。</summary>
    public string Text => $"{KindText} {Name} 未导入：{Error.Description}";

    private string KindText => Kind switch
    {
        CatalogMergeItemKind.Provider => "提供商",
        CatalogMergeItemKind.Model => "模型",
        _ => throw new InvalidOperationException($"未知的目录条目种类：{Kind}。"),
    };
}

/// <summary>一次合并导入的结果：来源文件的绝对路径、跳过的条目与逐条说明，以及导入后凭据仍为占位符的提供商。</summary>
public sealed record CatalogMerge(
    string Source,
    IReadOnlyList<CatalogMergeRejection> Rejections,
    IReadOnlyList<string> PlaceholderProviders)
{
    /// <summary>跳过说明文本，逐项渲染结构化拒绝。</summary>
    public IReadOnlyList<string> Notes => [.. Rejections.Select(rejection => rejection.Text)];
}
