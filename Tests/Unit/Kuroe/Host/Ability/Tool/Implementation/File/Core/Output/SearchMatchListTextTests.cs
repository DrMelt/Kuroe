using Kuroe.Host.Ability.Tool.FileAccess.Shared;
using Kuroe.Host.Ability.Tool.Implementation.File.Output;
using Kuroe.Host.Platform;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Implementation.File.Tests.Output;

/// <summary>搜索匹配列表文本：文件分组、相对路径、行号与展示窗口。</summary>
public sealed class SearchMatchListTextTests
{
    private static readonly string RootDirectory = Path.Combine(Path.GetTempPath(), "kuroe-tests", "root");
    private static readonly ResolvedPath Root = ResolvedPath.FromAbsolute(RootDirectory);

    [Fact(DisplayName = "匹配列表文本按文件分组并给出行号")]
    public void ToString_groups_matches_by_file_with_numbered_lines()
    {
        TextSearchMatch[] matches =
        [
            new(ResolvedPath.FromAbsolute(Path.Combine(RootDirectory, "a.txt")), 3, 0, 3, 6, "needle", 6, false),
            new(ResolvedPath.FromAbsolute(Path.Combine(RootDirectory, "sub", "b.txt")), 12, 0, 12, 6, "needle", 6, false),
        ];

        string text = new SearchMatchListText(matches, "在 路径基准根 中匹配 2 处：", Root).ToString();

        string expected = string.Join('\n',
            "在 路径基准根 中匹配 2 处：",
            "a.txt",
            "3 |needle",
            Path.Combine("sub", "b.txt"),
            "12 |needle");
        Assert.Equal(expected, text);
    }

    [Fact(DisplayName = "匹配列表文本标记截断的展示窗口")]
    public void ToString_marks_a_truncated_display_window()
    {
        TextSearchMatch[] matches = [new(ResolvedPath.FromAbsolute(Path.Combine(RootDirectory, "a.txt")), 1, 0, 1, 1001, "needle", 1001, true)];

        string text = new SearchMatchListText(matches, "匹配：", Root).ToString();

        Assert.EndsWith(
            "1 |needle（匹配共 1001 字符，展示前 6 字符）",
            text,
            StringComparison.Ordinal);
    }

    [Fact(DisplayName = "匹配列表文本在隐藏内容时只给出行号")]
    public void ToString_renders_only_line_numbers_when_text_is_hidden()
    {
        TextSearchMatch[] matches = [new(ResolvedPath.FromAbsolute(Path.Combine(RootDirectory, "a.txt")), 2, 3, 2, 9, null, null, null)];

        string text = new SearchMatchListText(matches, "匹配：", Root).ToString();

        Assert.EndsWith("2 |", text, StringComparison.Ordinal);
    }
}