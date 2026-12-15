using ErrorOr;
using Kuroe.Host.Platform;
using Kuroe.TestSupport;
using Kuroe.Host.Ability.Tool.FileAccess.Contract;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Xunit;

namespace Kuroe.Host.Ability.Tool.FileAccess.Tests;

/// <summary>根目录内的文件访问：路径解析、越界拒绝、相对路径、列目录排序与按范围读取。</summary>
public sealed class FileScopeTests
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "kuroe-tests", Guid.NewGuid().ToString("N"));
    private readonly InMemoryWorkspaceFiles _files = new();

    [Fact(DisplayName = "相对路径解析到根目录内")]
    public void RelativePathResolvesInsideTheRoot()
    {
        ErrorOr<ResolvedPath> resolved = Scope().Resolve(P("notes/today.txt"));

        Assert.False(resolved.IsError);
        Assert.Equal(Path.Combine(_root, "notes", "today.txt"), resolved.Value.Value);
    }

    [Fact(DisplayName = "根目录之外的路径被拒绝")]
    public void PathOutsideTheRootIsRejected()
    {
        ErrorOr<ResolvedPath> resolved = Scope().Resolve(P(Path.Combine("..", "escape.txt")));

        Assert.True(resolved.IsError);
        Assert.Equal(ToolErrorCodes.Path, resolved.FirstError.Code);
        Assert.Contains("工作目录", resolved.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "列条目按序数名排序")]
    public void ListEntriesSortsByOrdinalName()
    {
        _files.AddFile(Path.Combine(_root, "a.txt"), "内容");
        _files.AddDirectory(Path.Combine(_root, "b"));

        ErrorOr<IReadOnlyList<DirectoryEntry>> entries = Scope().ListEntries(PathArgument.Root, "ReadFile");

        Assert.False(entries.IsError);
        Assert.Equal(["a.txt", "b"], entries.Value.Select(entry => entry.Name));
        Assert.False(entries.Value[0].IsDirectory);
        Assert.True(entries.Value[1].IsDirectory);
    }

    [Fact(DisplayName = "把文件当作目录读取被拒绝")]
    public void ReadingAFileAsADirectoryIsRejected()
    {
        _files.AddFile(Path.Combine(_root, "a.txt"), "内容");

        ErrorOr<IReadOnlyList<DirectoryEntry>> entries = Scope().ListEntries(P("a.txt"), "ReadFile");

        Assert.True(entries.IsError);
        Assert.Equal(ToolErrorCodes.Path, entries.FirstError.Code);
        Assert.Contains("ReadFile", entries.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "读取范围返回请求的行")]
    public void ReadRangeReturnsTheRequestedLines()
    {
        _files.AddFile(Path.Combine(_root, "a.txt"), "一\n二\n三\n四\n");

        ErrorOr<SourceLineReadResult> read = Scope().ReadRange(P("a.txt"),
            2,
            3,
            int.MaxValue,
            "ListDirectory");

        Assert.False(read.IsError);
        SourceLine[] expected = [new(2, "二", NewLineStyle.Lf), new(3, "三", NewLineStyle.Lf)];
        Assert.Equal(expected, read.Value.Lines);
        Assert.False(read.Value.ToBeyondEnd);
    }

    [Fact(DisplayName = "没有结束行的读取范围返回全部行")]
    public void ReadRangeWithoutAnEndReturnsEveryLine()
    {
        _files.AddFile(Path.Combine(_root, "a.txt"), "一\n二\n三\n");

        ErrorOr<SourceLineReadResult> read = Scope().ReadRange(P("a.txt"),
            1,
            null,
            int.MaxValue,
            "ListDirectory");

        Assert.False(read.IsError);
        Assert.Equal(4, read.Value.Lines.Count);
        Assert.True(read.Value.ToBeyondEnd);
    }

    [Fact(DisplayName = "读取范围保留每行终止符")]
    public void ReadRangePreservesEachLineTerminator()
    {
        _files.AddFile(Path.Combine(_root, "a.txt"), "一\r\n二\r三\n四");

        ErrorOr<SourceLineReadResult> read = Scope().ReadRange(P("a.txt"),
            1,
            10,
            int.MaxValue,
            "ListDirectory");

        Assert.False(read.IsError);
        SourceLine[] expected =
        [
            new(1, "一", NewLineStyle.CrLf),
            new(2, "二", NewLineStyle.Cr),
            new(3, "三", NewLineStyle.Lf),
            new(4, "四", null),
        ];
        Assert.Equal(expected, read.Value.Lines);
        Assert.True(read.Value.ToBeyondEnd);
    }

    [Fact(DisplayName = "读取范围拒绝超出末尾的起始行")]
    public void ReadRangeRejectsAStartLinePastTheEnd()
    {
        _files.AddFile(Path.Combine(_root, "a.txt"), "一\n");

        ErrorOr<SourceLineReadResult> read = Scope().ReadRange(P("a.txt"),
            3,
            50,
            int.MaxValue,
            "ListDirectory");

        Assert.True(read.IsError);
        Assert.Equal(ToolErrorCodes.Argument, read.FirstError.Code);
        Assert.Contains("超出文件长度", read.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "读取范围把空文件视为一行空行")]
    public void ReadRangeReadsAnEmptyFileAsOneEmptyLine()
    {
        _files.AddFile(Path.Combine(_root, "a.txt"), string.Empty);

        ErrorOr<SourceLineReadResult> read = Scope().ReadRange(P("a.txt"),
            1,
            1,
            int.MaxValue,
            "ListDirectory");

        Assert.False(read.IsError);
        Assert.Equal([new SourceLine(1, string.Empty, null)], read.Value.Lines);
        Assert.Equal(1, read.Value.EndLine);
        Assert.False(read.Value.ToBeyondEnd);
    }

    [Fact(DisplayName = "读取范围拒绝空文件中的起始行")]
    public void ReadRangeRejectsAStartLineInAnEmptyFile()
    {
        _files.AddFile(Path.Combine(_root, "a.txt"), string.Empty);

        ErrorOr<SourceLineReadResult> read = Scope().ReadRange(P("a.txt"),
            2,
            50,
            int.MaxValue,
            "ListDirectory");

        Assert.True(read.IsError);
        Assert.Equal(ToolErrorCodes.Argument, read.FirstError.Code);
        Assert.Contains("超出文件长度", read.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "读取范围拒绝非正的字符预算")]
    public void ReadRangeRejectsANonPositiveCharacterBudget()
    {
        _files.AddFile(Path.Combine(_root, "a.txt"), "一\n");

        ErrorOr<SourceLineReadResult> read = Scope().ReadRange(P("a.txt"),
            1,
            1,
            0,
            "ListDirectory");

        Assert.True(read.IsError);
        Assert.Equal(ToolErrorCodes.Argument, read.FirstError.Code);
        Assert.Contains("字符预算", read.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "相对路径以根目录为基准")]
    public void RelativePathDisplayUsesTheRoot()
    {
        FileScope scope = Scope();

        Assert.Equal(".", scope.RelativePath(scope.Root));

        ResolvedPath file = ResolvedPath.FromAbsolute(Path.Combine(_root, "notes", "today.txt"));
        Assert.Equal(Path.Combine("notes", "today.txt"), scope.RelativePath(file));
    }

    [Fact(DisplayName = "边界目录在根目录之外时拒绝构造")]
    public void ScopeRejectsABoundaryOutsideTheRoot()
    {
        ResolvedPath root = ResolvedPath.FromAbsolute(_root);
        ResolvedPath wider = ResolvedPath.FromAbsolute(Path.GetDirectoryName(_root)!);

        Assert.Throws<ArgumentException>(() => new FileScope(root, wider, "工作目录", "工作目录", _files));
    }

    [Fact(DisplayName = "边界目录在根目录之内时按边界限制解析")]
    public void ScopeAcceptsABoundaryInsideTheRoot()
    {
        ResolvedPath root = ResolvedPath.FromAbsolute(_root);
        ResolvedPath inside = ResolvedPath.FromAbsolute(Path.Combine(_root, "sub"));
        FileScope scope = new(root, inside, "工作目录", "工作目录", _files);

        Assert.Equal("sub", scope.RelativePath(inside));
        Assert.True(scope.Resolve(P(Path.Combine("..", "outside.txt"))).IsError);
    }

    private FileScope Scope() => new(ResolvedPath.FromAbsolute(_root), "工作目录", _files);

    private static PathArgument P(string value) =>
        PathArgument.Create(value, "path").Value;
}
