using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Restore;



namespace Kuroe.Host.Ability.Runner.Llm;

/// <summary>Llm 执行参数：指令、能力路径、系统指令、工具变量映射与本次执行使用的模型。</summary>
public sealed record LlmExecutionParameters(
    string? Prompt,
    IReadOnlyList<string> Tools,
    IReadOnlyList<string> SystemPrompt,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> ToolPorts,
    string? Model) : IExecutionParameters
{
    /// <summary>本轮的会话历史种子，来自此前执行留下的 Llm 会话快照。不写入执行记录。</summary>
    public ExecutionRestoreState? ConversationSeed { get; init; }

    /// <summary>本轮轮次，由流程控制注入。</summary>
    public int Attempt { get; init; } = 1;

    /// <summary>本轮执行上限，由流程控制注入。</summary>
    public int MaxAttempts { get; init; } = 1;

    /// <summary>作为上下文的消息输入端口，按声明顺序生成前置消息。空集合表示没有上下文输入。</summary>
    public IReadOnlyList<ExecutionPortName> ContextInputs { get; init; } = [];

    /// <summary>进入模型上下文的消息输入端口，按声明顺序生成普通消息。空集合表示没有普通消息输入。</summary>
    public IReadOnlyList<ExecutionPortName> PromptInputs { get; init; } = [];

    /// <summary>本轮要做的事：执行要求与轮次。没有内容时为空。</summary>
    public string? Instruction()
    {
        List<string> instruction = [];
        if (Prompt is { Length: > 0 } prompt)
        {
            instruction.Add(prompt);
        }

        if (Attempt > 1)
        {
            instruction.Add($"这是第 {Attempt} 轮实施。");
        }

        return instruction.Count == 0 ? null : string.Join('\n', instruction);
    }

    /// <summary>本轮系统指令：声明的恒定块，都没有时为空。</summary>
    public string? SystemPromptText() =>
        SystemPrompt is { Count: > 0 } blocks ? string.Join('\n', blocks) : null;
}