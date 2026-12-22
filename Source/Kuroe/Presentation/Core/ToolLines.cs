using Kuroe.Presentation.Contract;
using Kuroe.Application.Contract;

namespace Kuroe.Presentation;

/// <summary>工具页的内容：按路径分段成层的标准树，同一前缀合为一个分支，叶节点给出函数名、说明、配置形态与参数。
/// 层级只由树段承载，不以缩进文本重复；规模与没有工具时的来源提示由只读文本段给出。</summary>
public static class ToolLines
{
    /// <summary>没有可用工具时的一行提示。</summary>
    public const string Empty = "没有可用工具，检查是否注册了工具源并声明了函数。";

    /// <summary>工具规模的提示行。</summary>
    /// <param name="count">工具个数。</param>
    public static PageLine Scale(int count) => new($"工具 {count} 个", Tone.Section);

    /// <summary>工具树：按路径分段成层，同一前缀合为一个分支，叶节点给出函数名、说明、配置形态与参数。</summary>
    /// <param name="tools">全部工具条目，按端口给出的顺序。</param>
    public static PageTree Tree(IReadOnlyList<ToolCatalogEntry> tools)
    {
        List<PageTreeNode> roots = [];
        Dictionary<string, List<PageTreeNode>> branches = new(StringComparer.Ordinal);
        foreach (ToolCatalogEntry tool in tools)
        {
            string[] segments = tool.Path.Split('/');
            List<PageTreeNode> level = roots;
            string prefix = string.Empty;
            for (int index = 0; index < segments.Length - 1; index++)
            {
                prefix = prefix.Length == 0 ? segments[index] : $"{prefix}/{segments[index]}";
                if (!branches.TryGetValue(prefix, out List<PageTreeNode>? children))
                {
                    children = [];
                    branches[prefix] = children;
                    level.Add(new PageTreeNode(segments[index], children));
                }

                level = children;
            }

            level.Add(new PageTreeNode(Leaf(tool), []));
        }

        return new PageTree(roots);
    }

    /// <summary>叶节点的文本：函数名、说明、配置形态与参数，空片段不参与。</summary>
    private static string Leaf(ToolCatalogEntry tool)
    {
        List<string> parts = [tool.Name, tool.Description];
        if (tool.Configuration is { Length: > 0 } configuration)
        {
            parts.Add($"模板 {configuration}");
        }

        if (tool.Parameters.Length > 0)
        {
            parts.Add($"参数 {tool.Parameters}");
        }

        return string.Join(" · ", parts);
    }
}
