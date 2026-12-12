namespace Kuroe.Host.Ability.Runner.Llm;

/// <summary>Llm 执行器写入任务记录使用的标准格式名。</summary>
public static class LlmRecordFormats
{
    /// <summary>面向用户的回复。</summary>
    public const string Reply = "kuroe.record.assistant.reply.v1";

    /// <summary>模型思考。</summary>
    public const string Reasoning = "kuroe.record.assistant.reasoning.v1";

    /// <summary>工具调用。</summary>
    public const string Tool = "kuroe.record.tool.call.v1";

    /// <summary>发给模型的输入。</summary>
    public const string Input = "kuroe.record.assistant.input.v1";

    /// <summary>未计入上下文的内容。</summary>
    public const string Discard = "kuroe.record.assistant.discard.v1";

    /// <summary>从中断处恢复。</summary>
    public const string Restore = "kuroe.record.assistant.restore.v1";
}
