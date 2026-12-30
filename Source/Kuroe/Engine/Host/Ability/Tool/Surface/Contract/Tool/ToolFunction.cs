using System.Text.Json.Serialization.Metadata;
using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.Argument;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;

namespace Kuroe.Host.Ability.Tool.Surface.Contract.Tool;

/// <summary>工具函数的调用体：按原始实参与取消令牌异步执行并给出负载或错误。</summary>
internal delegate ValueTask<ErrorOr<ToolPayload>> ToolCallBody(
    ToolCallArguments arguments,
    CancellationToken cancellationToken);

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

        return new ToolFunction(definition, (arguments, _) =>
        {
            ErrorOr<TInput> input = arguments.ToInput(inputType);

            return ValueTask.FromResult(input.IsError ? input.ErrorsOrEmptyList : invoke(input.Value));
        });
    }

    /// <summary>把定义绑上没有输入的调用体。</summary>
    public static ToolFunction Bind(
        ToolDefinition definition,
        Func<ErrorOr<ToolPayload>> invoke)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(invoke);

        return new ToolFunction(definition, (_, _) => ValueTask.FromResult(invoke()));
    }

    /// <summary>把定义绑上原始实参的异步调用体。调用体接收原始实参与取消令牌。</summary>
    public static ToolFunction BindAsync(
        ToolDefinition definition,
        Func<ToolCallArguments, CancellationToken, ValueTask<ErrorOr<ToolPayload>>> invoke)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(invoke);

        return new ToolFunction(definition, (arguments, cancellationToken) => invoke(arguments, cancellationToken));
    }

    /// <summary>同步执行调用体，失败时携带错误。只用于同步工具与测试；异步工具应经 <see cref="InvokeAsync"/> 调用。</summary>
    public ErrorOr<ToolPayload> Invoke(ToolCallArguments arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);

        ValueTask<ErrorOr<ToolPayload>> pending = _body(arguments, CancellationToken.None);

        return pending.IsCompletedSuccessfully
            ? pending.Result
            : pending.AsTask().GetAwaiter().GetResult();
    }

    /// <summary>异步执行调用体，失败时携带错误。取消令牌传给调用体。</summary>
    public ValueTask<ErrorOr<ToolPayload>> InvokeAsync(
        ToolCallArguments arguments,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(arguments);

        return _body(arguments, cancellationToken);
    }
}
