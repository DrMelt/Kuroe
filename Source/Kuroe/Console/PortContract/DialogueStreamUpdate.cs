using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Console.PortContract;

/// <summary>会话运行态的一次增量：只表达增量内容，不携带记录格式与界面库类型。
/// 输入到达时先给出用户消息，回复增量交给消息流逐字显示，可折叠段按稳定标识更新同一块。</summary>
/// <param name="Session">会话标识。</param>
internal abstract record DialogueStreamUpdate(TaskId Session)
{
    /// <summary>一轮用户输入已建立。</summary>
    /// <param name="Session">会话标识。</param>
    /// <param name="Text">用户输入原文。</param>
    public sealed record Input(TaskId Session, string Text) : DialogueStreamUpdate(Session);

    /// <summary>回复文本到达一段增量。</summary>
    /// <param name="Session">会话标识。</param>
    /// <param name="Delta">增量文本。</param>
    public sealed record Reply(TaskId Session, string Delta) : DialogueStreamUpdate(Session);

    /// <summary>可折叠块到达或更新。</summary>
    /// <param name="Session">会话标识。</param>
    /// <param name="Block">可折叠块。</param>
    public sealed record Block(TaskId Session, ChatPart.Block Value) : DialogueStreamUpdate(Session);
}
