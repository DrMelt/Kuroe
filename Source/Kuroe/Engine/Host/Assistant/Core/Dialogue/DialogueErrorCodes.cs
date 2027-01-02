namespace Kuroe.Host.Assistant.Dialogue;

/// <summary>对话会话操作的错误码。</summary>
public static class DialogueErrorCodes
{
    /// <summary>会话正在执行一轮，不能同时发送。</summary>
    public const string Busy = "Dialogue.Busy";

    /// <summary>会话没有停止执行，不能删除。</summary>
    public const string Delete = "Dialogue.Delete";

    /// <summary>会话模式名不存在。</summary>
    public const string Mode = "Dialogue.Mode";

    /// <summary>会话工具路径不合法。</summary>
    public const string Tools = "Dialogue.Tools";
}
