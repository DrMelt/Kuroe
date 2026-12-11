using ErrorOr;
using Xunit;

namespace Kuroe.Host.Platform.Tests;

/// <summary>路径参数的创建规则。</summary>
public sealed class PathArgumentTests
{
    [Fact(DisplayName = "创建接受合法路径")]
    public void Create_accepts_a_valid_path()
    {
        ErrorOr<PathArgument> path = PathArgument.Create("src/App.cs", "path");

        Assert.False(path.IsError);
        Assert.Equal("src/App.cs", path.Value.Value);
    }

    [Fact(DisplayName = "创建拒绝空路径")]
    public void Create_rejects_an_empty_path()
    {
        ErrorOr<PathArgument> path = PathArgument.Create(" ", "path");

        Assert.True(path.IsError);
        Assert.Contains("路径参数 path 不能为空", path.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "创建拒绝冒号前缀")]
    public void Create_rejects_a_colon_prefix()
    {
        ErrorOr<PathArgument> path = PathArgument.Create(":path", "path");

        Assert.True(path.IsError);
        Assert.Contains("路径参数 path 不能以 : 开头", path.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "创建拒绝空引用")]
    public void Create_rejects_null()
    {
        ErrorOr<PathArgument> path = PathArgument.Create(null, "path");

        Assert.True(path.IsError);
    }
}