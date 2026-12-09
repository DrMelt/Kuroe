using ErrorOr;
using Kuroe.Host.Ability.Tool.Contract.Shared.Arguments;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;

namespace Kuroe.Host.Ability.Tool.Contract.Shared.Tools;

/// <summary>模型可调用的函数：定义与调用体。调用前先校验互斥参数组、必填参数与声明的路径参数，再把实参交给调用体。</summary>
public sealed class ToolFunction
{
    private readonly Func<ToolArguments, ErrorOr<ToolPayload>> _invoke;
    private readonly ToolPathBinding _pathBinding;
    private readonly ToolPathScope? _pathScope;

    internal ToolFunction(
        ToolDefinition definition,
        Func<ToolArguments, ErrorOr<ToolPayload>> invoke,
        ToolPathBinding pathBinding,
        ToolPathScope? pathScope)
    {
        Definition = definition;
        _invoke = invoke;
        _pathBinding = pathBinding;
        _pathScope = pathScope;
        Invoke = InvokeChecked;
    }

    /// <summary>函数的定义。</summary>
    public ToolDefinition Definition { get; }

    /// <summary>参数校验与调用体执行后的结果，失败时携带错误。</summary>
    public Func<ToolArguments, ErrorOr<ToolPayload>> Invoke { get; }

    /// <summary>先校验互斥参数组、必填参数与路径参数，再补全布尔默认值并执行调用体。</summary>
    private ErrorOr<ToolPayload> InvokeChecked(ToolArguments arguments)
    {
        ErrorOr<IReadOnlyDictionary<ToolName, object?>> validated =
            ToolCallValidation.Validate(Definition, arguments, _pathBinding, _pathScope);
        if (validated.IsError)
        {
            return validated.ErrorsOrEmptyList;
        }

        return _invoke(arguments.WithDefaults(Definition.Parameters));
    }
}