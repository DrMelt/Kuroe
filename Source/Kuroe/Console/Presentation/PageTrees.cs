using Kuroe.Console.Ports;

#pragma warning disable S3267 // 构造树需要可变栈，不能用 Select 直接映射。

namespace Kuroe.Console.Presentation;

/// <summary>把带缩进的文本行转成标准树：每两级空格一层，行文本去掉缩进后作为节点。
/// 首行不足以构成子节点时保留为根，空行不进入树。</summary>
internal static class PageTrees
{
    private const string Indent = "  ";

    /// <summary>按缩进构造树。</summary>
    /// <param name="lines">带缩进的文本行。</param>
    public static PageTree FromLines(IReadOnlyList<ContentLine> lines)
    {
        List<MutableNode> roots = [];
        List<MutableNode> stack = [];
        foreach (ContentLine line in lines)
        {
            if (string.IsNullOrWhiteSpace(line.Text))
            {
                continue;
            }

            int depth = 0;
            while (line.Text.Length >= (depth + 1) * Indent.Length
                && line.Text.AsSpan(depth * Indent.Length).StartsWith(Indent, StringComparison.Ordinal))
            {
                depth++;
            }

            MutableNode node = new(line.Text.TrimStart());
            while (stack.Count > depth)
            {
                stack.RemoveAt(stack.Count - 1);
            }

            if (stack.Count == 0)
            {
                roots.Add(node);
            }
            else
            {
                stack[^1].Children.Add(node);
            }

            stack.Add(node);
        }

        return new PageTree([.. roots.Select(node => node.Freeze())]);
    }

    /// <summary>构造过程中可追加子节点的树节点。</summary>
    private sealed class MutableNode(string text)
    {
        public List<MutableNode> Children { get; } = [];

        public PageTreeNode Freeze() =>
            new(text, [.. Children.Select(child => child.Freeze())]);
    }
}