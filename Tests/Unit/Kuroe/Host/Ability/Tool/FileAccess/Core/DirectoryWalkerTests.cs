using ErrorOr;
using Kuroe.Host.Ability.Tool.FileAccess.Contract;
using Kuroe.Host.Ability.Tool.FileAccess.Contract.FilePath;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.Host.Platform;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Ability.Tool.FileAccess.Tests;

/// <summary>目录遍历：深度、类型过滤、名称筛选与排序。</summary>
public sealed class DirectoryWalkerTests
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "kuroe-tests", Guid.NewGuid().ToString("N"));
    private readonly InMemoryWorkspaceFiles _files = new();

    [Fact(DisplayName = "深度为一只列直接子项")]
    public void DepthOneListsDirectChildren()
    {
        _files.AddFile(Path.Combine(_root, "a.txt"), "x");
        _files.AddFile(Path.Combine(_root, "sub", "b.txt"), "x");

        IReadOnlyList<DirectoryTreeEntry> entries = Walk(1, DirectoryKind.All, FileFilter.Empty);

        Assert.Equal(["a.txt", "sub"], entries.Select(entry => entry.RelativePath));
        Assert.False(entries[0].IsDirectory);
        Assert.True(entries[1].IsDirectory);
    }

    [Fact(DisplayName = "深度二包含下一层内容")]
    public void DepthTwoIncludesTheNextLevel()
    {
        _files.AddFile(Path.Combine(_root, "sub", "b.txt"), "x");
        _files.AddFile(Path.Combine(_root, "sub", "nested", "c.txt"), "x");

        IReadOnlyList<DirectoryTreeEntry> entries = Walk(2, DirectoryKind.All, FileFilter.Empty);

        Assert.Contains(entries, entry => entry.RelativePath == Path.Combine("sub", "b.txt"));
        Assert.Contains(entries, entry => entry.RelativePath == Path.Combine("sub", "nested"));
        Assert.DoesNotContain(entries, entry => entry.RelativePath == Path.Combine("sub", "nested", "c.txt"));
    }

    [Fact(DisplayName = "空深度遍历全部层级")]
    public void NullDepthWalksEveryLevel()
    {
        _files.AddFile(Path.Combine(_root, "sub", "nested", "c.txt"), "x");

        IReadOnlyList<DirectoryTreeEntry> entries = Walk(null, DirectoryKind.All, FileFilter.Empty);

        Assert.Contains(entries, entry => entry.RelativePath == Path.Combine("sub", "nested", "c.txt"));
    }

    [Fact(DisplayName = "排除目录命中时不再进入")]
    public void ExcludedDirectoryIsNotEntered()
    {
        _files.AddFile(Path.Combine(_root, "Tests", "a.txt"), "x");
        _files.AddFile(Path.Combine(_root, "Source", "b.txt"), "x");

        IReadOnlyList<DirectoryTreeEntry> entries = Walk(null, DirectoryKind.All, Filter(null, ["Tests"]));

        Assert.DoesNotContain(entries, entry => entry.RelativePath.StartsWith("Tests", StringComparison.Ordinal));
        Assert.Contains(entries, entry => entry.RelativePath == Path.Combine("Source", "b.txt"));
    }

    [Fact(DisplayName = "路径准入拒绝的目录不再进入")]
    public void DeniedDirectoryIsNotEntered()
    {
        _files.AddFile(Path.Combine(_root, ".kuroe", "catalog.json"), "x");
        _files.AddFile(Path.Combine(_root, "a.txt"), "x");

        ErrorOr<IReadOnlyList<DirectoryTreeEntry>> entries = new DirectoryWalker(
            Scope(),
            new ToolFilePathAccess([], [".kuroe", ".git"])).Walk(PathArgument.Root, null, DirectoryKind.All, FileFilter.Empty);

        Assert.False(entries.IsError);
        Assert.Contains(entries.Value, entry => entry.RelativePath == "a.txt");
        Assert.DoesNotContain(entries.Value, entry => entry.RelativePath.StartsWith(".kuroe", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "包含模式只筛选输出且继续遍历")]
    public void IncludeFiltersOutputAndKeepsWalking()
    {
        _files.AddFile(Path.Combine(_root, "Source", "a.cs"), "x");
        _files.AddFile(Path.Combine(_root, "Source", "b.md"), "x");

        IReadOnlyList<DirectoryTreeEntry> entries = Walk(null, DirectoryKind.All, Filter(["*.cs"], null));

        Assert.Contains(entries, entry => entry.RelativePath == Path.Combine("Source", "a.cs"));
        Assert.DoesNotContain(entries, entry => entry.RelativePath == Path.Combine("Source", "b.md"));
        Assert.DoesNotContain(entries, entry => entry.IsDirectory);
    }

    [Fact(DisplayName = "类型过滤只保留文件或目录")]
    public void KindFiltersFilesOrDirectories()
    {
        _files.AddFile(Path.Combine(_root, "a.txt"), "x");
        _files.AddDirectory(Path.Combine(_root, "sub"));

        IReadOnlyList<DirectoryTreeEntry> files = Walk(1, DirectoryKind.File, FileFilter.Empty);
        IReadOnlyList<DirectoryTreeEntry> directories = Walk(1, DirectoryKind.Directory, FileFilter.Empty);

        Assert.Equal(["a.txt"], files.Select(entry => entry.RelativePath));
        Assert.Equal(["sub"], directories.Select(entry => entry.RelativePath));
    }

    [Fact(DisplayName = "结果按相对路径序数排序")]
    public void EntriesAreSortedByRelativePath()
    {
        _files.AddFile(Path.Combine(_root, "b.txt"), "x");
        _files.AddFile(Path.Combine(_root, "a.txt"), "x");

        IReadOnlyList<DirectoryTreeEntry> entries = Walk(1, DirectoryKind.All, FileFilter.Empty);

        Assert.Equal(["a.txt", "b.txt"], entries.Select(entry => entry.RelativePath));
    }

    [Fact(DisplayName = "遍历拒绝文件路径")]
    public void WalkRejectsAFilePath()
    {
        _files.AddFile(Path.Combine(_root, "a.txt"), "x");

        ErrorOr<IReadOnlyList<DirectoryTreeEntry>> entries =
            new DirectoryWalker(Scope()).Walk(P("a.txt"), 1, DirectoryKind.All, FileFilter.Empty);

        Assert.True(entries.IsError);
        Assert.Equal(ToolErrorCodes.Path, entries.FirstError.Code);
        Assert.Contains("是文件", entries.FirstError.Description);
    }

    [Fact(DisplayName = "遍历拒绝缺失目录")]
    public void WalkRejectsAMissingDirectory()
    {
        ErrorOr<IReadOnlyList<DirectoryTreeEntry>> entries =
            new DirectoryWalker(Scope()).Walk(P("nope"), 1, DirectoryKind.All, FileFilter.Empty);

        Assert.True(entries.IsError);
        Assert.Equal(ToolErrorCodes.Path, entries.FirstError.Code);
        Assert.Contains("不存在", entries.FirstError.Description);
    }

    private IReadOnlyList<DirectoryTreeEntry> Walk(int? depth, DirectoryKind kind, FileFilter filter)
    {
        ErrorOr<IReadOnlyList<DirectoryTreeEntry>> entries =
            new DirectoryWalker(Scope()).Walk(PathArgument.Root, depth, kind, filter);
        Assert.False(entries.IsError);

        return entries.Value;
    }

    private FileScope Scope() => new(ResolvedPath.FromAbsolute(_root), "工作目录", _files);

    private static FileFilter Filter(IReadOnlyList<string>? include, IReadOnlyList<string>? exclude)
    {
        ErrorOr<FileFilter> filter = FileFilter.Create(include, exclude);
        Assert.False(filter.IsError);

        return filter.Value;
    }

    private static PathArgument P(string value) =>
        PathArgument.Create(value, "path").Value;
}
