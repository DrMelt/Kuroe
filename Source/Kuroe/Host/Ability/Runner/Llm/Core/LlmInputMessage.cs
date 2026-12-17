using Kuroe.Kernel.Execution.Contract.PortContract;

namespace Kuroe.Host.Ability.Runner.Llm;

/// <summary>进入模型上下文的输入消息文本：端口说明存在时置于内容之前，说明压成一行。展示端重建消息文本与模型实际收到的文本共用这一处。</summary>
public static class LlmInputMessage
{
    /// <summary>一条输入消息的文本，说明为空时保持原文。</summary>
    /// <param name="port">输入端口。</param>
    /// <param name="description">端口说明，未给出时为空。</param>
    /// <param name="text">输入内容原文。</param>
    public static string Text(ExecutionPortName port, string? description, string text) =>
        string.IsNullOrWhiteSpace(description)
            ? text
            : $"输入端口「{port.Value}」：{description.ReplaceLineEndings(" ").Trim()}\n{text}";
}
