using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ErrorOr;
using Kuroe.Host.Ability.Tool.Contract.Shared.Arguments;
using Kuroe.Host.Ability.Tool.Contract.Shared.Errors;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;

namespace Kuroe.Host.Ability.Tool.Contract.Shared.Tools;

/// <summary>工具函数的定义：路径、说明、输入 schema、返回 schema、路径变量与工作路径。输入结构与规则由工具自身维护。</summary>
/// <param name="Path">函数在工具层级里的完整路径，模型按它调用，白名单按它匹配。</param>
/// <param name="Description">给模型的说明。</param>
/// <param name="InputSchema">模型输入 schema。由输入模型生成或由动态声明给出。</param>
/// <param name="Variables">路径变量名，值由使用处的端口映射提供，对模型不可见。</param>
/// <param name="WorkingPath">程序工作目录的模板，可含路径变量；缺省时取路径变量 root 的值，没有时取工作区根。</param>
public sealed record ToolDefinition(
    ToolPath Path,
    string Description,
    ToolInputSchema InputSchema,
    IReadOnlyList<string>? Variables = null,
    string? WorkingPath = null)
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
        IReadOnlyList<string>? variables = null,
        string? workingPath = null) where T : IToolData =>
        WithData(
            path,
            description,
            inputSchema,
            ToolDataSchema.FromType(dataType),
            variables,
            workingPath);

    /// <summary>按 data schema 建立工具定义，返回 schema 由 data schema 生成。</summary>
    public static ToolDefinition WithData(
        ToolPath path,
        string description,
        ToolInputSchema inputSchema,
        ToolDataSchema dataSchema,
        IReadOnlyList<string>? variables = null,
        string? workingPath = null) =>
        new(path, description, inputSchema, variables, workingPath)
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
            ErrorOr<TInput> input = BindInput(arguments, inputType);

            return input.IsError ? input.ErrorsOrEmptyList : invoke(input.Value);
        });
    }

    /// <summary>把定义绑上没有输入的调用体。</summary>
    public ToolFunction BindData(Func<ErrorOr<ToolPayload>> invoke)
    {
        ArgumentNullException.ThrowIfNull(invoke);

        return new ToolFunction(this, _ => invoke());
    }

    /// <summary>按输入模型的 JSON 类型元数据把原始实参绑定为输入模型。</summary>
    private static ErrorOr<TInput> BindInput<TInput>(
        ToolCallArguments arguments,
        JsonTypeInfo<TInput> inputType)
        where TInput : class
    {
        foreach (JsonPropertyInfo property in inputType.Properties)
        {
            if (property.IsRequired && !arguments.Has(property.Name))
            {
                return ToolErrors.Argument($"缺少参数 {property.Name}。");
            }
        }

        using MemoryStream buffer = new();
        using (Utf8JsonWriter writer = new(buffer))
        {
            writer.WriteStartObject();
            if (inputType.Properties.Any(property => property.IsExtensionData))
            {
                foreach ((string name, object? value) in arguments.Values)
                {
                    if (!ToolCallArguments.IsPresent(value))
                    {
                        continue;
                    }

                    writer.WritePropertyName(name);
                    ToolJsonText.WriteValue(writer, value);
                }
            }
            else
            {
                foreach ((string name, object? value) in inputType.Properties
                    .Select(property => (property.Name, Value: arguments.TryGet(property.Name, out object? raw) ? raw : null))
                    .Where(entry => entry.Value is not null))
                {
                    writer.WritePropertyName(name);
                    ToolJsonText.WriteValue(writer, value);
                }
            }

            writer.WriteEndObject();
        }

        using JsonDocument document = JsonDocument.Parse(buffer.ToArray());

        try
        {
            TInput? value = JsonSerializer.Deserialize(document.RootElement, inputType);

            return value is null ? ToolErrors.Argument("工具实参不是对象。") : value;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            return ToolErrors.Argument($"参数不合法：{ex.Message}");
        }
    }
}
