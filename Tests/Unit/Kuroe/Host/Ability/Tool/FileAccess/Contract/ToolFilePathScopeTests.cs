using ErrorOr;
using Kuroe.Host.Ability.Tool.FileAccess.Contract.FilePath;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.Host.Platform;
using Xunit;

namespace Kuroe.Host.Ability.Tool.FileAccess.Contract.Tests;

/// <summary>路径参数的解析范围与准入规则。</summary>
public sealed class ToolFilePathScopeTests
{
    [Fact(DisplayName = "解析接受根目录下的路径")]
    public void ResolveAcceptsPathUnderRoot()
    {
        ResolvedPath root = Root();
        ToolFilePathScope scope = new(root, root, "工作目录");

        ErrorOr<ResolvedPath> file = scope.Resolve(P(Path.Combine("src", "App.cs")));

        Assert.False(file.IsError);
        Assert.Equal(Path.Combine(root.Value, "src", "App.cs"), file.Value.Value);
    }

    [Fact(DisplayName = "解析拒绝根目录之外的路径")]
    public void ResolveRejectsPathOutsideRoot()
    {
        ResolvedPath root = Root();
        ToolFilePathScope scope = new(root, root, "工作目录");

        ErrorOr<ResolvedPath> escaped = scope.Resolve(P(Path.Combine("..", "escape.txt")));
        ErrorOr<ResolvedPath> absolute = scope.Resolve(P(Path.Combine(root.Value, "..", "escape.txt")));

        Assert.True(escaped.IsError);
        Assert.Equal(ToolErrorCodes.Path, escaped.FirstError.Code);
        Assert.Contains("不在工作目录内", escaped.FirstError.Description, StringComparison.Ordinal);
        Assert.True(absolute.IsError);
    }

    [Fact(DisplayName = "解析保留以点开头的名称")]
    public void ResolveKeepsNamesStartingWithDots()
    {
        ResolvedPath root = Root();
        ToolFilePathScope scope = new(root, root, "工作目录");

        ErrorOr<ResolvedPath> file = scope.Resolve(P("..foo.cs"));

        Assert.False(file.IsError);
        Assert.Equal(Path.Combine(root.Value, "..foo.cs"), file.Value.Value);
    }

    [Fact(DisplayName = "解析使用基准目录并接受条目本身与子树")]
    public void ResolveUsesBaseDirectoryAndAcceptsEntryItselfAndSubtree()
    {
        ResolvedPath root = Root();
        ResolvedPath working = ResolvedPath.FromAbsolute(Path.Combine(root.Value, "src"));
        ToolFilePathScope scope = new(working, root, "工作目录");
        ToolFilePathAccess access = new(["src"], []);

        Assert.False(scope.Resolve(P("App.cs"), access).IsError);
        Assert.False(scope.Resolve(P(Path.Combine("..", "src", "dir", "App.cs")), access).IsError);
    }

    [Fact(DisplayName = "解析先应用禁止再应用允许")]
    public void ResolveAppliesDenyBeforeAllow()
    {
        ResolvedPath root = Root();
        ToolFilePathScope scope = new(root, root, "工作目录");
        ToolFilePathAccess access = new(["src"], [Path.Combine("src", "secret")]);

        ErrorOr<ResolvedPath> denied = scope.Resolve(
            P(Path.Combine("src", "secret", "token.txt")),
            access);

        Assert.True(denied.IsError);
        Assert.Equal(ToolErrorCodes.Path, denied.FirstError.Code);
        Assert.Contains("黑名单", denied.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "解析拒绝允许列表与名称前缀之外的路径")]
    public void ResolveRejectsPathOutsideAllowListAndNamePrefix()
    {
        ResolvedPath root = Root();
        ToolFilePathScope scope = new(root, root, "工作目录");
        ToolFilePathAccess access = new(["src"], []);

        ErrorOr<ResolvedPath> outside = scope.Resolve(P(Path.Combine("docs", "readme.md")), access);
        ErrorOr<ResolvedPath> prefix = scope.Resolve(P(Path.Combine("src2", "readme.md")), access);

        Assert.True(outside.IsError);
        Assert.Equal(ToolErrorCodes.Path, outside.FirstError.Code);
        Assert.Contains("白名单", outside.FirstError.Description, StringComparison.Ordinal);
        Assert.True(prefix.IsError);
    }

    [Fact(DisplayName = "解析在没有允许列表时应用禁止")]
    public void ResolveAppliesDenyWithoutAllow()
    {
        ResolvedPath root = Root();
        ToolFilePathScope scope = new(root, root, "工作目录");
        ToolFilePathAccess access = new([], [Path.Combine("docs", "secret")]);

        Assert.False(scope.Resolve(P(Path.Combine("docs", "readme.md")), access).IsError);
        Assert.True(scope.Resolve(P(Path.Combine("docs", "secret", "token.txt")), access).IsError);
    }

    [Fact(DisplayName = "校验已解析路径拒绝边界外路径")]
    public void VerifyRejectsAPathOutsideTheBoundary()
    {
        ResolvedPath root = Root();
        ResolvedPath outside = ResolvedPath.FromAbsolute(Path.Combine(root.Value, "..", "outside"));
        ToolFilePathScope scope = new(root, root, "工作目录");

        ErrorOr<Success> verified = scope.Verify(outside);

        Assert.True(verified.IsError);
        Assert.Equal(ToolErrorCodes.Path, verified.FirstError.Code);
        Assert.Contains("不在工作目录内", verified.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "解析按访问比较匹配禁止条目")]
    public void ResolveMatchesDenyEntriesWithTheAccessComparison()
    {
        ResolvedPath root = Root();
        ToolFilePathScope scope = new(root, root, "工作目录");
        ToolFilePathAccess insensitive = new([], [".kuroe"]) { Comparison = StringComparison.OrdinalIgnoreCase };
        ToolFilePathAccess sensitive = new([], [".kuroe"]) { Comparison = StringComparison.Ordinal };

        ErrorOr<ResolvedPath> denied = scope.Resolve(P(Path.Combine(".KUROE", "catalog.json")), insensitive);
        ErrorOr<ResolvedPath> allowed = scope.Resolve(P(Path.Combine(".KUROE", "catalog.json")), sensitive);

        Assert.True(denied.IsError);
        Assert.Equal(ToolErrorCodes.Path, denied.FirstError.Code);
        Assert.Contains("黑名单", denied.FirstError.Description, StringComparison.Ordinal);
        Assert.False(allowed.IsError);
    }

    /// <summary>临时测试根目录，路径不需要实际存在。</summary>
    private static ResolvedPath Root() =>
        ResolvedPath.FromAbsolute(Path.Combine(Path.GetTempPath(), "kuroe-tests", "tool-file-path-scope-tests"));

    private static PathArgument P(string value) =>
        PathArgument.Create(value, "path").Value;
}
