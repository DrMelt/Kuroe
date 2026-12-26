using Kuroe.Presentation.Contract;
using Kuroe.Transport.Client.Contract;
using Xunit;

namespace Kuroe.Presentation.Tests.Presentation;

/// <summary>服务器状态文案：本地工作目录没有服务器后端显示为「服务器：无」，网络会话按连接状态给出文案与色调。</summary>
public sealed class ServerStatusLinesTests
{
    [Theory(DisplayName = "本地会话显示无服务器，网络会话按连接状态显示")]
    [InlineData(ClientConnectionState.Serverless, ServerStatusLines.NoServer)]
    [InlineData(ClientConnectionState.Connected, "服务器：已连接")]
    [InlineData(ClientConnectionState.Connecting, "服务器：连接中")]
    [InlineData(ClientConnectionState.Reconnecting, "服务器：重连中")]
    [InlineData(ClientConnectionState.Disconnected, "服务器：未连接")]
    public void StatusTextFollowsTheConnectionState(ClientConnectionState state, string expected)
    {
        Assert.Equal(expected, ServerStatusLines.Text(state));
    }

    [Fact(DisplayName = "状态色调区分已连接、连接中、重连中与无服务器")]
    public void StatusToneFollowsTheConnectionState()
    {
        Assert.Equal(Tone.Success, ServerStatusLines.ToneOf(ClientConnectionState.Connected));
        Assert.Equal(Tone.Running, ServerStatusLines.ToneOf(ClientConnectionState.Connecting));
        Assert.Equal(Tone.Warning, ServerStatusLines.ToneOf(ClientConnectionState.Reconnecting));
        Assert.Equal(Tone.Hint, ServerStatusLines.ToneOf(ClientConnectionState.Serverless));
    }

    [Fact(DisplayName = "主菜单正文给出一行服务器状态，本地会话显示无服务器")]
    public void RootPageShowsTheServerlessStatus()
    {
        PageSource content = new(TestSession.Of());

        PageDocument view = content.Read(PagePath.Empty.Append(PageNames.Root));

        Assert.Contains(PageViews.Entries(view), entry => entry.Text == ServerStatusLines.NoServer);
    }
}
