using Xunit;

namespace Kuroe.Kernel.TaskModel.Contract.Tests;

/// <summary>端口名的解析：入口校验。</summary>
public sealed class PortNameTests
{
    [Theory(DisplayName = "空白或含 at 符号的端口名被拒绝")]
    [InlineData("  ", Label = "空白名称")]
    [InlineData("结论@一", Label = "含 at 符号")]
    public void InvalidPortNameIsRejected(string name) =>
        Assert.Equal(
            "端口名不能为空或含 @。",
            PortName.Create(name).ErrorsOrEmptyList.Single().Description);
}
