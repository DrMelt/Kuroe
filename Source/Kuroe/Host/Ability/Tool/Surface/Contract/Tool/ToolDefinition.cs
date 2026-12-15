using System.Text.Json.Serialization.Metadata;
using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.Argument;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;

namespace Kuroe.Host.Ability.Tool.Surface.Contract.Tool;

/// <summary>工具函数的定义：路径、说明、输入 schema、返回 schema 与路径变量。输入结构与规则由工具自身维护。</summary>
/// <param name="Path">函数在工具层级里的完整路径，模型按它调用，白名单按它匹配。</param>
/// <param name="Description">给模型的说明。</param>
/// <param name="InputSchema">模型输入 schema。由输入模型生成或由动态声明给出。</param>
/// <param name="Variables">路径变量名，值由使用处的端口映射提供，对模型不可见。</param>
public sealed record ToolDefinition(
    ToolPath Path,
    string Description,
    ToolInputSchema InputSchema,
    IReadOnlyList<string>? Variables = null)
{
    /// <summary>路径变量名集合，未声明时为空。</summary>
    public IReadOnlyList<string> PathVariables => Variables ?? [];

    /// <summary>工具返回 schema，描述成功与失败 envelope 以及 data 的形状。每个工具定义都必须带有返回 schema。</summary>
    public required ToolReturnSchema ReturnSchema { get; init; }

    /// <summary>按 data 类型元数据建立工具定义，返回 schema 由 data schema 生成。</summary>
    public static ToolDefinition WithData<T>(
        ToolPath path,
        string description,
        ToolInputSchema inputSchema,
        JsonTypeInfo<T> dataType,
        IReadOnlyList<string>? variables = null) where T : IToolData =>
        WithData(
            path,
            description,
            inputSchema,
            ToolDataSchema.FromType(dataType),
            variables);

    /// <summary>按 data schema 建立工具定义，返回 schema 由 data schema 生成。</summary>
    public static ToolDefinition WithData(
        ToolPath path,
        string description,
        ToolInputSchema inputSchema,
        ToolDataSchema dataSchema,
        IReadOnlyList<string>? variables = null) =>
        new(path, description, inputSchema, variables)
        {
            ReturnSchema = ToolReturnSchema.Of(dataSchema),
        };

    /// <summary>把定义绑上类型化调用体。实参按输入模型的 JSON 类型元数据绑定。</summary>
    public ToolFunction BindData<TInput>(
        JsonTypeInfo<TInput> inputType,
        Func<TInput, ErrorOr<ToolPayload>> invoke)
        where TInput : class, IToolInput
    {
        ArgumentNullException.ThrowIfNull(inputType);
        ArgumentNullException.ThrowIfNull(invoke);

        return new ToolFunction(this, arguments =>
        {
            ErrorOr<TInput> input = arguments.ToInput(inputType);

            return input.IsError ? input.ErrorsOrEmptyList : invoke(input.Value);
        });
    }

    /// <summary>把定义绑上没有输入的调用体。</summary>
    public ToolFunction BindData(Func<ErrorOr<ToolPayload>> invoke)
    {
        ArgumentNullException.ThrowIfNull(invoke);

        return new ToolFunction(this, _ => invoke());
    }
}
