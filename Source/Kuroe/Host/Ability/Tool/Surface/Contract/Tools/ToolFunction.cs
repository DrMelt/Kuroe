using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.Arguments;
using Kuroe.Host.Ability.Tool.Surface.Contract.Results;

namespace Kuroe.Host.Ability.Tool.Surface.Contract.Tools;

/// <summary>模型可调用的函数：定义与调用体。参数规则由调用体自行处理。</summary>
public sealed class ToolFunction
{
    internal ToolFunction(
        ToolDefinition definition,
        Func<ToolCallArguments, ErrorOr<ToolPayload>> invoke)
    {
        Definition = definition;
        Invoke = invoke;
    }

    /// <summary>函数的定义。</summary>
    public ToolDefinition Definition { get; }

    /// <summary>调用体执行后的结果，失败时携带错误。</summary>
    public Func<ToolCallArguments, ErrorOr<ToolPayload>> Invoke { get; }
}
