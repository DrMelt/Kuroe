using System.Text.Json.Serialization.Metadata;
using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.Argument;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;

namespace Kuroe.Host.Ability.Tool.Surface.Contract.Tool;

/// <summary>工具函数的调用体：按原始实参执行并给出负载或错误。</summary>
internal delegate ErrorOr<ToolPayload> ToolCallBody(ToolCallArguments arguments);

/// <summary>模型可调用的函数：定义与调用体。参数规则由调用体自行处理。</summary>
public sealed class ToolFunction
{
    private readonly ToolCallBody _body;

    internal ToolFunction(
        ToolDefinition definition,
        ToolCallBody body)
    {
        Definition = definition;
        _body = body;
    }

    /// <summary>函数的定义。</summary>
    public ToolDefinition Definition { get; }

    /// <summary>把定义绑上类型化调用体。实参按输入模型的 JSON 类型元数据绑定。</summary>
    public static ToolFunction Bind<TInput>(
        ToolDefinition definition,
        JsonTypeInfo<TInput> inputType,
        Func<TInput, ErrorOr<ToolPayload>> invoke)
        where TInput : class, IToolInput
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(inputType);
        ArgumentNullException.ThrowIfNull(invoke);

        return new ToolFunction(definition, arguments =>
        {
            ErrorOr<TInput> input = arguments.ToInput(inputType);

            return input.IsError ? input.ErrorsOrEmptyList : invoke(input.Value);
        });
    }

    /// <summary>把定义绑上没有输入的调用体。</summary>
    public static ToolFunction Bind(
        ToolDefinition definition,
        Func<ErrorOr<ToolPayload>> invoke)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(invoke);

        return new ToolFunction(definition, _ => invoke());
    }

    /// <summary>按实参执行调用体，失败时携带错误。</summary>
    public ErrorOr<ToolPayload> Invoke(ToolCallArguments arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);

        return _body(arguments);
    }
}
