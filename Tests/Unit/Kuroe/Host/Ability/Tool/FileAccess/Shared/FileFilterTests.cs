using ErrorOr;
using Xunit;

namespace Kuroe.Host.Ability.Tool.FileAccess.Shared.Tests;

/// <summary>名称筛选：包含与排除的组合、排除优先与非法条目拒绝。</summary>
public sealed class FileFilterTests
{
    [Fact(DisplayName = "名称筛选拒绝非法条目")]
    public void Create_rejects_invalid_entries()
    {
        Assert.True(FileFilter.Create([""], null).IsError);
        Assert.True(FileFilter.Create(null, ["a/b"]).IsError);
    }

    [Fact(DisplayName = "空筛选接受全部名称")]
    public void Empty_filter_accepts_every_name()
    {
        FileFilter filter = Filter(null, null);

        Assert.True(filter.Matches("a.txt"));
        Assert.True(filter.Matches("Tests"));
        Assert.False(filter.IsExcluded("Tests"));
    }

    [Fact(DisplayName = "包含模式限制文件与目录输出")]
    public void Include_limits_files_and_directories()
    {
        FileFilter filter = Filter(["*.cs"], null);

        Assert.True(filter.Matches("a.cs"));
        Assert.False(filter.IsIncluded("Tests"));
        Assert.False(filter.Matches("a.md"));
        Assert.True(filter.IsIncluded("Tests.cs"));
    }

    [Fact(DisplayName = "排除模式优先于包含模式")]
    public void Exclude_wins_over_include()
    {
        FileFilter filter = Filter(["*.cs"], ["*.g.cs"]);

        Assert.True(filter.Matches("a.cs"));
        Assert.False(filter.Matches("a.g.cs"));
        Assert.False(filter.IsExcluded("obj"));
    }

    [Fact(DisplayName = "名称筛选区分大小写")]
    public void Filter_is_case_sensitive()
    {
        FileFilter filter = Filter(["*.cs"], ["bin"]);

        Assert.False(filter.Matches("a.CS"));
        Assert.False(filter.IsExcluded("Bin"));
    }

    private static FileFilter Filter(IReadOnlyList<string>? include, IReadOnlyList<string>? exclude)
    {
        ErrorOr<FileFilter> filter = FileFilter.Create(include, exclude);
        Assert.False(filter.IsError);

        return filter.Value;
    }
}