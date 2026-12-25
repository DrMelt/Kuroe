using ErrorOr;
using Kuroe.Application.Model;

namespace Kuroe.Transport.Http.Protocol;

/// <summary>协议错误码。</summary>
public static class ProtocolErrorCodes
{
    /// <summary>协议版本不匹配。</summary>
    public const string Version = "Protocol.Version";
    /// <summary>传输正文不符合协议形状。</summary>
    public const string Format = "Protocol.Format";
}

/// <summary>握手应答。</summary>
public sealed record HandshakeReply(
    string Version,
    StartupSummary Summary,
    IReadOnlyList<Error> Warnings,
    IReadOnlyList<Error> RecoveryFailures,
    DateTimeOffset ServerTime);

/// <summary>设置应答。</summary>
public sealed record SettingsReply(string UserLayerFile, IReadOnlyList<SettingSectionView> Sections);

/// <summary>流程导入应答。</summary>
public sealed record FlowImportReply(string Target, int Flows, int Nodes, IReadOnlyList<string> Notes);

/// <summary>事件名与 JSON 正文。</summary>
public sealed record TransportEventMessage(string Name, string Data);

/// <summary>解析后的客户端事件。</summary>
public abstract record ClientEvent
{
    /// <summary>连接就绪，序号从该事件起重新编号。</summary>
    public sealed record Ready : ClientEvent;

    /// <summary>通知。</summary>
    public sealed record Notice(NoticeLevel Level, string Text) : ClientEvent;

    /// <summary>任务变化。</summary>
    public sealed record TaskChanged(TaskId Task) : ClientEvent;

    /// <summary>轮次结束。</summary>
    public sealed record TurnCompleted(DialogueTurnArrival Arrival) : ClientEvent;

    /// <summary>流式输入。</summary>
    public sealed record StreamInput(DialogueStreamUpdate.Input Update) : ClientEvent;

    /// <summary>流式回复。</summary>
    public sealed record StreamReply(DialogueStreamUpdate.Reply Update) : ClientEvent;

    /// <summary>流式块。</summary>
    public sealed record StreamBlock(DialogueStreamUpdate.Block Update) : ClientEvent;
}
