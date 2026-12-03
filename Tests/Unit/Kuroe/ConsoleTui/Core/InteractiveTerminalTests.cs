using Xunit;

namespace Kuroe.ConsoleTui.Tests;

/// <summary>终端能力判断：输入或输出被重定向时不能进入全屏界面。</summary>
public sealed class InteractiveTerminalTests
{
    [Fact(DisplayName = "输入与输出都未重定向时可以进入全屏界面")]
    public void Available_when_input_and_output_are_not_redirected()
    {
        Assert.True(InteractiveTerminal.IsAvailable(inputRedirected: false, outputRedirected: false));
    }

    [Fact(DisplayName = "输入被重定向时不能进入全屏界面")]
    public void Unavailable_when_input_is_redirected()
    {
        Assert.False(InteractiveTerminal.IsAvailable(inputRedirected: true, outputRedirected: false));
    }

    [Fact(DisplayName = "输出被重定向时不能进入全屏界面")]
    public void Unavailable_when_output_is_redirected()
    {
        Assert.False(InteractiveTerminal.IsAvailable(inputRedirected: false, outputRedirected: true));
    }
}