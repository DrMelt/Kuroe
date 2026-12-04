using Kuroe.ConsoleTui.Ports;

namespace Kuroe.ConsoleTui.Presentation;

/// <summary>工具树的行：按路径分段成层，同一前缀合为一个分支，叶行给出函数名、说明、配置形态与参数。
/// 只给行，成层用缩进表达，渲染由界面决定；工具调用不发生在这一层。</summary>
internal static class ToolLines
{
    /// <summary>没有可用工具时的一行提示。</summary>
    public const string Empty = "没有可用工具，检查是否注册了工具载体、载体是否声明了函数。";

    /// <summary>每深一层的缩进。</summary>
    public const string Indent = "  ";

    /// <summary>工具页的正文行：工具总数与按路径分段成层的条目。</summary>
    /// <param name="tools">全部工具条目，按端口给出的顺序。</param>
    public static IReadOnlyList<ContentLine> Of(IReadOnlyList<ToolCatalogEntry> tools)
    {
        if (tools.Count == 0)
        {
            return [new ContentLine(Empty, Tone.Hint)];
        }

        List<ContentLine> lines = [new ContentLine($"工具 {tools.Count} 个", Tone.Section)];
        HashSet<string> branches = new(StringComparer.Ordinal);

        foreach (ToolCatalogEntry tool in tools)
        {
            string[] segments = tool.Path.Split('/');
            string prefix = string.Empty;
            for (int index = 0; index < segments.Length - 1; index++)
            {
                prefix = prefix.Length == 0 ? segments[index] : $"{prefix}/{segments[index]}";
                if (branches.Add(prefix))
                {
                    lines.Add(new ContentLine(
                        $"{Pad(index)}{segments[index]}",
                        Tone.Section));
                }
            }

            lines.Add(new ContentLine($"{Pad(segments.Length - 1)}{Leaf(tool)}", Tone.Normal));
        }

        return lines;
    }

    /// <summary>叶行：函数名、说明、配置形态与参数，空片段不参与。</summary>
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

    /// <summary>按深度给出的缩进。</summary>
    private static string Pad(int depth) => string.Concat(Enumerable.Repeat(Indent, depth));
}