using Kuroe.Host.Ability.Tool.FileAccess.Output;
using Kuroe.Host.Ability.Tool.FileAccess.Shared;
using Xunit;

namespace Kuroe.Host.Ability.Tool.FileAccess.Tests.Output;

/// <summary>递归目录列表文本：相对路径、目录标记、空目录与条目上限。</summary>
public sealed class DirectoryTreeTextTests
{
    [Fact(DisplayName = "递归目录文本列出相对路径并标记目录")]
    public void ToString_lists_relative_paths_and_marks_directories()
    {
        DirectoryTreeEntry[] entries = [new("a.txt", false), new("sub", true), new(Path.Combine("sub", "b.txt"), false)];

        string text = new DirectoryTreeText("工作目录根", entries).ToString();

        Assert.Equal(
            string.Join('\n',
                "工作目录根 的条目（3）：",
                "  a.txt",
                "  sub/",
                $"  {Path.Combine("sub", "b.txt")}"),
            text);
    }

    [Fact(DisplayName = "递归目录文本报告空目录")]
    public void ToString_reports_an_empty_directory()
    {
        string text = new DirectoryTreeText("工作目录根", []).ToString();

        Assert.Equal("目录 工作目录根 为空。", text);
    }

    [Fact(DisplayName = "递归目录文本按条目上限截断")]
    public void ToString_truncates_beyond_the_entry_limit()
    {
        DirectoryTreeEntry[] entries =
        [
            .. Enumerable.Range(1, DirectoryListingLimit.MaxEntries + 1)
                .Select(index => new DirectoryTreeEntry($"File{index:000}.cs", false)),
        ];

        string text = new DirectoryTreeText("工作目录根", entries).ToString();

        Assert.Contains($"工作目录根 的条目（{DirectoryListingLimit.MaxEntries + 1}）：", text, StringComparison.Ordinal);
        Assert.Contains($"…仅列出前 {DirectoryListingLimit.MaxEntries} 条", text, StringComparison.Ordinal);
        Assert.Contains("File200.cs", text, StringComparison.Ordinal);
        Assert.DoesNotContain("File201.cs", text, StringComparison.Ordinal);
    }
}