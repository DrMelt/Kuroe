using System.Text.Json;
using System.Text.Json.Serialization;
using Kuroe.Host.Ability.Tool.Surface.Contract.Argument;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;

namespace Kuroe.Host.Ability.Tool.Implementation.Command.Contract;

/// <summary>命令工具的一次调用参数。命令参数由运行时配置声明，值按参数名保存。</summary>
public sealed class CommandToolInput : IToolInput
{
    /// <summary>参数名到实参的对应表。</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement> Values { get; set; } = [];

    /// <summary>用原始值构造，供测试与内部构造。</summary>
    public static CommandToolInput FromValues(IReadOnlyDictionary<string, object?> values)
    {
        Dictionary<string, JsonElement> elements = new(StringComparer.Ordinal);
        foreach ((string name, object? value) in values)
        {
            if (IsPresent(value))
            {
                elements[name] = ToElement(value);
            }
        }

        return new CommandToolInput { Values = elements };
    }

    /// <summary>参数是否给出可用值。</summary>
    public bool Has(ToolName name) =>
        Value(name) is { } value && IsPresent(value);

    /// <summary>按参数名取文本。标量按文本给出，缺参或 JSON null 时为空。</summary>
    public string? Text(ToolName name) => Value(name) switch
    {
        JsonElement { ValueKind: JsonValueKind.String } element => element.GetString(),
        JsonElement { ValueKind: JsonValueKind.Null or JsonValueKind.Undefined } => null,
        JsonElement element => element.ToString(),
        null => null,
    };

    /// <summary>按参数名取真假值。文本形式只认 true 与 false，取不到时为空。</summary>
    public bool? Flag(ToolName name) => Value(name) switch
    {
        JsonElement { ValueKind: JsonValueKind.True } => true,
        JsonElement { ValueKind: JsonValueKind.False } => false,
        JsonElement { ValueKind: JsonValueKind.String } element when bool.TryParse(element.GetString(), out bool parsed) => parsed,
        _ => null,
    };

    /// <summary>按参数名取字符串列表。单个字符串按单元素列表给出，数组元素按文本给出。</summary>
    public IReadOnlyList<string>? List(ToolName name) => Value(name) switch
    {
        JsonElement { ValueKind: JsonValueKind.Array } element =>
            [.. element.EnumerateArray().Select(TextOf)],
        JsonElement { ValueKind: JsonValueKind.String } element => [element.GetString() ?? string.Empty],
        _ => null,
    };

    /// <summary>产出替换了给定参数值的参数，未给出的参数保持原值。</summary>
    public CommandToolInput Replace(IReadOnlyDictionary<ToolName, object?> replacements)
    {
        if (replacements.Count == 0)
        {
            return this;
        }

        Dictionary<string, JsonElement> replaced = new(Values, StringComparer.Ordinal);
        foreach ((ToolName name, object? value) in replacements)
        {
            replaced[name.Value] = ToElement(value);
        }

        return new CommandToolInput { Values = replaced };
    }

    /// <summary>取参数值，未给出时为空。</summary>
    private JsonElement? Value(ToolName name) =>
        Values.TryGetValue(name.Value, out JsonElement value) ? value : null;

    /// <summary>值是否给出。</summary>
    private static bool IsPresent(object? value) =>
        value is not null and not JsonElement { ValueKind: JsonValueKind.Null or JsonValueKind.Undefined };

    /// <summary>值是否给出。</summary>
    private static bool IsPresent(JsonElement value) =>
        value.ValueKind is not JsonValueKind.Null and not JsonValueKind.Undefined;

    /// <summary>把原始值写成 JSON 元素。</summary>
    private static JsonElement ToElement(object? value)
    {
        using JsonDocument document = JsonDocument.Parse(ToolJsonText.Write(value));

        return document.RootElement.Clone();
    }

    /// <summary>数组元素按文本给出，JSON null 或 undefined 按空文本。</summary>
    private static string TextOf(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.String => element.GetString() ?? string.Empty,
        JsonValueKind.Null or JsonValueKind.Undefined => string.Empty,
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        _ => element.ToString(),
    };
}