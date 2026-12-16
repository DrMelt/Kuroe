using ErrorOr;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Platform.Tests;

/// <summary>路径参数的创建规则。</summary>
public sealed class PathArgumentTests
{
    [Fact(DisplayName = "创建接受合法路径")]
    public void CreateAcceptsAValidPath()
    {
        ErrorOr<PathArgument> path = PathArgument.Create("src/App.cs", "path");

        Assert.False(path.IsError);
        Assert.Equal("src/App.cs", path.Value.Value);
    }

    [Fact(DisplayName = "创建拒绝空路径")]
    public void CreateRejectsAnEmptyPath()
    {
        ErrorOr<PathArgument> path = PathArgument.Create(" ", "path");

        path.AssertErrorCode(PathErrorCodes.Path);
        Assert.Contains("路径参数 path 不能为空", path.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "创建拒绝冒号前缀")]
    public void CreateRejectsAColonPrefix()
    {
        ErrorOr<PathArgument> path = PathArgument.Create(":path", "path");

        path.AssertErrorCode(PathErrorCodes.Path);
        Assert.Contains("路径参数 path 不能以 : 开头", path.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "创建拒绝空引用")]
    public void CreateRejectsNull()
    {
        ErrorOr<PathArgument> path = PathArgument.Create(null, "path");

        path.AssertErrorCode(PathErrorCodes.Path);
    }
}