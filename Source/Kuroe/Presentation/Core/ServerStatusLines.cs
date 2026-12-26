using Kuroe.Presentation.Contract;
using Kuroe.Transport.Client.Contract;

namespace Kuroe.Presentation;

/// <summary>服务器连接状态的文案与行：本地工作目录模式没有服务器后端，显示为「服务器：无」；
/// 网络会话按连接状态给出已连接、连接中、重连中或未连接。</summary>
public static class ServerStatusLines
{
    /// <summary>没有服务器后端时的展示文案。</summary>
    public const string NoServer = "服务器：无";

    /// <summary>连接状态的展示文案。</summary>
    /// <param name="state">客户端连接状态。</param>
    public static string Text(ClientConnectionState state) => state switch
    {
        ClientConnectionState.Serverless => NoServer,
        ClientConnectionState.Connected => "服务器：已连接",
        ClientConnectionState.Connecting => "服务器：连接中",
        ClientConnectionState.Reconnecting => "服务器：重连中",
        _ => "服务器：未连接",
    };

    /// <summary>连接状态的呈现色调。</summary>
    /// <param name="state">客户端连接状态。</param>
    public static Tone ToneOf(ClientConnectionState state) => state switch
    {
        ClientConnectionState.Connected => Tone.Success,
        ClientConnectionState.Connecting => Tone.Running,
        ClientConnectionState.Reconnecting => Tone.Warning,
        _ => Tone.Hint,
    };

    /// <summary>连接状态的一行。</summary>
    /// <param name="state">客户端连接状态。</param>
    public static PageLine Line(ClientConnectionState state) => new(Text(state), ToneOf(state));
}
