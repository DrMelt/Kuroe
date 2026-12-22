using Xunit;

namespace Kuroe.Console.Tests;

/// <summary>终端能力判断：输入或输出被重定向时不能进入全屏界面。</summary>
public sealed class InteractiveTerminalTests
{
    [Fact(DisplayName = "输入与输出都未重定向时可以进入全屏界面")]
    public void AvailableWhenInputAndOutputAreNotRedirected()
    {
        Assert.True(InteractiveTerminal.IsAvailable(inputRedirected: false, outputRedirected: false));
    }

    [Fact(DisplayName = "输入被重定向时不能进入全屏界面")]
    public void UnavailableWhenInputIsRedirected()
    {
        Assert.False(InteractiveTerminal.IsAvailable(inputRedirected: true, outputRedirected: false));
    }

    [Fact(DisplayName = "输出被重定向时不能进入全屏界面")]
    public void UnavailableWhenOutputIsRedirected()
    {
        Assert.False(InteractiveTerminal.IsAvailable(inputRedirected: false, outputRedirected: true));
    }
}
