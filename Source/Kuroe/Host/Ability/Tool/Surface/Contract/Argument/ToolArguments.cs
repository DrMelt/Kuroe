using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;

namespace Kuroe.Host.Ability.Tool.Surface.Contract.Argument;

/// <summary>一次工具调用的原始实参，只在工具契约的调用边界使用。</summary>
public sealed class ToolCallArguments
{
    private readonly IReadOnlyDictionary<string, object?> _values;

    /// <summary>用原始实参构造。</summary>
    public ToolCallArguments(IReadOnlyDictionary<string, object?> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        _values = values;
    }

    /// <summary>按输入模型的 JSON 类型元数据把原始实参绑定为输入模型。</summary>
    public ErrorOr<TInput> ToInput<TInput>(JsonTypeInfo<TInput> inputType)
        where TInput : class, IToolInput
    {
        ArgumentNullException.ThrowIfNull(inputType);

        foreach (JsonPropertyInfo property in inputType.Properties)
        {
            if (property.IsRequired && !Has(property.Name))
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
                foreach ((string name, object? value) in _values)
                {
                    if (!IsPresent(value))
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
                    .Select(property => (property.Name, Value: TryGet(property.Name, out object? raw) ? raw : null))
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

    /// <summary>某个名字是否给出可用值。缺失、null 与 undefined 都算未给出。</summary>
    private bool Has(string name) =>
        _values.TryGetValue(name, out object? value) && IsPresent(value);

    /// <summary>取某个名字的原始值，未给出时为空。</summary>
    private bool TryGet(string name, out object? value)
    {
        if (_values.TryGetValue(name, out value) && IsPresent(value))
        {
            return true;
        }

        value = null;
        return false;
    }

    /// <summary>原始值是否给出。</summary>
    private static bool IsPresent(object? value) =>
        value is not null and not JsonElement { ValueKind: JsonValueKind.Null or JsonValueKind.Undefined };
}
