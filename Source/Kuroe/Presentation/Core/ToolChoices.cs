using Kuroe.Application.Model;
using Kuroe.Presentation.Contract;

namespace Kuroe.Presentation;

/// <summary>工具修改的勾选树：按工具路径分段成层，前缀合为分支，叶节点给出函数名、说明、配置形态与参数；
/// 当前会话清单中不在工具目录里的路径也作为节点给出，便于保留或取消；已配置 MCP 服务等可选前缀同样作为节点给出。
/// 初始勾选按前缀语义给出：某条清单路径等于节点路径或是其上级路径时，整棵子树勾选。</summary>
public static class ToolChoices
{
    /// <summary>按全部工具条目、可选前缀与会话当前工具清单构造勾选树。</summary>
    /// <param name="catalog">全部工具条目，按端口给出的顺序。</param>
    /// <param name="current">会话当前工具清单的文本形态，每行或逗号分隔一个工具路径。</param>
    /// <param name="prefixes">没有静态定义但可写入清单的路径前缀，例如已配置的 MCP 服务路径。</param>
    public static CheckTree Build(
        IReadOnlyList<ToolCatalogEntry> catalog,
        string? current,
        IReadOnlyList<string>? prefixes = null)
    {
        Builder root = new(string.Empty, string.Empty);
        Dictionary<string, Builder> nodes = new(StringComparer.Ordinal) { [string.Empty] = root };
        foreach (ToolCatalogEntry tool in catalog)
        {
            Builder leaf = Insert(root, nodes, tool.Path, known: true);
            leaf.Text = ToolLines.Leaf(tool);
        }

        foreach (string prefix in prefixes ?? [])
        {
            if (!string.IsNullOrWhiteSpace(prefix))
            {
                Insert(root, nodes, prefix, known: true);
            }
        }

        string[] entries = Segments(current);
        foreach (string entry in entries)
        {
            Insert(root, nodes, entry, known: false);
        }

        return new CheckTree([.. root.Children.Select(child => Convert(child, entries))]);
    }

    /// <summary>按勾选树交出的路径整理成工具清单文本：当前清单里仍被选中的条目按原顺序保留，
    /// 新勾选的路径按树中的顺序接在末尾；空集合即空文本。</summary>
    /// <param name="current">会话当前工具清单的文本形态。</param>
    /// <param name="selected">勾选树确认交出的路径集合。</param>
    public static string Format(string? current, IReadOnlyList<string> selected)
    {
        HashSet<string> chosen = [.. selected];
        List<string> ordered = [];
        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (string entry in Segments(current))
        {
            if (chosen.Contains(entry) && seen.Add(entry))
            {
                ordered.Add(entry);
            }
        }

        foreach (string entry in selected)
        {
            if (seen.Add(entry))
            {
                ordered.Add(entry);
            }
        }

        return string.Join('\n', ordered);
    }

    /// <summary>把工具路径插入分层结构，返回末段节点；路径已有节点时沿用。
    /// 只有由工具目录或可选前缀新建的节点标记为目录内，当前清单补出的节点不算。</summary>
    private static Builder Insert(
        Builder root,
        Dictionary<string, Builder> nodes,
        string path,
        bool known)
    {
        Builder parent = root;
        string prefix = string.Empty;
        foreach (string segment in path.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            prefix = prefix.Length == 0 ? segment : $"{prefix}/{segment}";
            if (!nodes.TryGetValue(prefix, out Builder? node))
            {
                node = new Builder(prefix, segment, known);
                nodes[prefix] = node;
                parent.Children.Add(node);
            }

            parent = node;
        }

        return parent;
    }

    /// <summary>分支节点的显示文本一律取路径末段，只有叶节点才使用工具条目的说明文本。</summary>
    private static string Label(Builder builder) =>
        builder.Children.Count > 0
            ? builder.Path[(builder.Path.LastIndexOf('/') + 1)..]
            : builder.Text;

    /// <summary>把分层节点转换为勾选树节点，并按清单前缀覆盖标明初始勾选状态与整棵子树是否由目录完整给出。</summary>
    private static CheckNode Convert(Builder builder, IReadOnlyList<string> entries) =>
        new(
            Label(builder),
            builder.Path,
            [.. builder.Children.Select(child => Convert(child, entries))],
            Covered(builder.Path, entries),
            Known(builder));

    /// <summary>整棵子树都由工具目录或可选前缀给出：节点本身在其内，且每个子节点也满足同样条件。</summary>
    private static bool Known(Builder builder) =>
        builder.Known && builder.Children.All(Known);

    /// <summary>节点路径是否被某条清单路径按前缀覆盖。</summary>
    private static bool Covered(string path, IReadOnlyList<string> entries) =>
        entries.Any(entry =>
            path.Length >= entry.Length
            && path.StartsWith(entry, StringComparison.Ordinal)
            && (path.Length == entry.Length || path[entry.Length] == '/'));

    /// <summary>把清单文本切分为条目：换行与逗号都作为分隔符，去掉首尾空白并忽略空白项。</summary>
    private static string[] Segments(string? text) =>
        string.IsNullOrWhiteSpace(text)
            ? []
            : text.Split(
                ['\n', '\r', ',', '，'],
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>分层构造中的节点：路径、显示文本、子节点与是否属于工具目录或可选前缀。</summary>
    private sealed class Builder(string path, string text, bool known = false)
    {
        public string Path { get; } = path;

        public string Text { get; set; } = text;

        public bool Known { get; } = known;

        public List<Builder> Children { get; } = [];
    }
}
