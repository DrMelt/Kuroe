using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Host.Assistant.Dialogue;

/// <summary>一轮对话的输入已建立：会话标识与该轮用户输入原文。</summary>
/// <param name="Session">会话标识。</param>
/// <param name="Input">用户输入原文。</param>
public sealed record DialogueTurnInput(TaskId Session, string Input);
