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

    /// <summary>原始实参表，供不接受类型化输入模型的工具读取。缺失、null 与 undefined 的实参不在此列。</summary>
    public IReadOnlyDictionary<string, object?> Values =>
        _values.Where(pair => IsPresent(pair.Value)).ToDictionary(pair => pair.Key, pair => pair.Value);

    /// <summary>按输入模型的 JSON 类型元数据把原始实参绑定为输入模型。</summary>
    public ErrorOr<TInput> ToInput<TInput>(JsonTypeInfo<TInput> inputType)
        where TInput : class, IToolInput
    {
        ArgumentNullException.ThrowIfNull(inputType);

        if (MissingRequired(inputType) is { } missing)
        {
            return missing;
        }

        byte[] json = WriteArguments(inputType);

        try
        {
            TInput? value = JsonSerializer.Deserialize(json, inputType);

            return value is null ? ToolErrors.Argument("工具实参不是对象。") : value;
        }
        catch (JsonException ex)
        {
            return ToolInputMismatch.Create(inputType, ex, _values);
        }
        catch (NotSupportedException)
        {
            return ToolErrors.Argument("参数不合法。");
        }
    }

    /// <summary>缺少的必填属性，全部给出时为空。</summary>
    private Error? MissingRequired(JsonTypeInfo inputType) =>
        inputType.Properties
            .Where(property => property.IsRequired && !Has(property.Name))
            .Select(property => (Error?)ToolErrors.Argument($"缺少参数 {property.Name}。"))
            .FirstOrDefault();

    /// <summary>把给出的实参写成 JSON 对象字节。输入模型含扩展数据属性时写出全部实参，否则只写声明的属性。</summary>
    private byte[] WriteArguments(JsonTypeInfo inputType)
    {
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

        return buffer.ToArray();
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
