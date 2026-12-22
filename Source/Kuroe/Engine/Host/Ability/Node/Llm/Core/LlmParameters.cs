using Kuroe.Host.Ability.Runner.Llm;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Restore;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Host.Ability.Node.Llm;

/// <summary>Llm 类型的声明：模型输入端口、进入模型上下文的输入、额外要求、能力白名单与恒定系统指令块。</summary>
public sealed record LlmParameters
{
    /// <summary>模型输入端口的名字，模型值由该端口的绑定提供。</summary>
    public PortName? Model { get; init; }

    /// <summary>进入模型上下文的消息输入端口，按声明顺序生成普通消息。空集合表示没有普通消息输入。</summary>
    public IReadOnlyList<PortName> PromptInputs { get; init; } = [];

    /// <summary>作为上下文的消息输入端口，按声明顺序生成前置消息。空集合表示没有上下文输入。</summary>
    public IReadOnlyList<PortName> ContextInputs { get; init; } = [];

    /// <summary>承载上下文转发的输出端口，未声明时为空。</summary>
    public PortName? ContextOutput { get; init; }

    /// <summary>对本次执行的额外要求，与轮次一起构成指令。</summary>
    public string? Prompt { get; init; }

    /// <summary>能力白名单，按工具路径前缀放行，写上级路径即放行整棵子树。未写或空时不给出任何能力。</summary>
    public IReadOnlyList<ToolPath> Tools { get; init; } = [];

    /// <summary>恒定系统指令块：作为系统指令置于请求最前，内容必须恒定以命中服务商前缀缓存。</summary>
    public IReadOnlyList<string> SystemPrompt { get; init; } = [];

    /// <summary>工具路径到路径变量映射的对应表，键是工具路径，值是变量名到输入端口名。</summary>
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> ToolPorts { get; init; } =
        new Dictionary<string, IReadOnlyDictionary<string, string>>();

    /// <summary>按本次执行使用的模型、轮次与会话种子建立执行参数。</summary>
    public LlmExecutionParameters ToExecutionParameters(
        string? model,
        ExecutionRestoreState? seed = null,
        int attempt = 1,
        int maxAttempts = 1) =>
        new(Prompt, [.. Tools.Select(tool => tool.Value)], SystemPrompt, ToolPorts, model)
        {
            ConversationSeed = seed,
            Attempt = attempt,
            MaxAttempts = maxAttempts,
            PromptInputs = [.. PromptInputs.Select(port => new ExecutionPortName(port.Value))],
            ContextInputs = [.. ContextInputs.Select(port => new ExecutionPortName(port.Value))],
        };
}