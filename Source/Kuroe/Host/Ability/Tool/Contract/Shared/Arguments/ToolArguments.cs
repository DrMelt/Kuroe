using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ErrorOr;
using Kuroe.Host.Ability.Tool.Contract.Shared.Errors;
using Kuroe.Host.Ability.Tool.Contract.Shared.Parameters;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;
using Kuroe.Host.Ability.Tool.Contract.Shared.Tools;

namespace Kuroe.Host.Ability.Tool.Contract.Shared.Arguments;

/// <summary>一次工具调用的实参。值来自模型给的 JSON，也接受已经解析成 CLR 值的同义形式。</summary>
public sealed class ToolArguments
{
    private readonly IReadOnlyDictionary<string, object?> _values;
    private readonly IReadOnlySet<string> _supplied;

    /// <summary>用模型给出的实参构造，有值的键算给出。</summary>
    public ToolArguments(IReadOnlyDictionary<string, object?> values)
        : this(values, SuppliedOf(values))
    {
    }

    /// <summary>用值字典与给出集合构造，补全的默认值不进入给出集合。</summary>
    private ToolArguments(
        IReadOnlyDictionary<string, object?> values,
        IReadOnlySet<string> supplied)
    {
        _values = values;
        _supplied = supplied;
    }

    /// <summary>实参里有值的键，JSON null 与 undefined 不算给出。</summary>
    private static HashSet<string> SuppliedOf(IReadOnlyDictionary<string, object?> values) =>
        new(
            values
                .Where(pair => pair.Value is not null
                    and not JsonElement { ValueKind: JsonValueKind.Null or JsonValueKind.Undefined })
                .Select(pair => pair.Key),
            StringComparer.Ordinal);

    /// <summary>按参数名取文本。标量按文本给出，缺参、JSON null 或类型不符时为空。</summary>
    public string? Text(ToolName name) => Value(name) switch
    {
        JsonElement { ValueKind: JsonValueKind.String } element => element.GetString(),
        JsonElement { ValueKind: JsonValueKind.Null or JsonValueKind.Undefined } => null,
        JsonElement element => element.ToString(),
        bool flag => flag ? "true" : "false",
        string text => text,
        float number => number.ToString(CultureInfo.InvariantCulture),
        double number => number.ToString(CultureInfo.InvariantCulture),
        null => null,
        object other => other.ToString(),
    };

    /// <summary>按参数名取 JSON 文本。JSON 对象与数组给原文，字符串给内容，其余值写成 JSON，缺参或 JSON null 时为空。</summary>
    public string? Json(ToolName name) => Value(name) switch
    {
        JsonElement { ValueKind: JsonValueKind.String } element => element.GetString(),
        JsonElement { ValueKind: JsonValueKind.Null or JsonValueKind.Undefined } => null,
        JsonElement element => element.GetRawText(),
        string text => text,
        null => null,
        object value => ToolJsonText.Write(value),
    };

    /// <summary>按参数名取强类型值。缺失或 JSON null 时为空，反序列化失败时给出参数错误。</summary>
    public ErrorOr<T?> Value<T>(ToolName name, JsonTypeInfo<T> typeInfo)
    {
        object? value = Value(name);
        if (value is null || value is JsonElement { ValueKind: JsonValueKind.Null or JsonValueKind.Undefined })
        {
            return default(T);
        }

        try
        {
            if (value is T typed)
            {
                return typed;
            }

            if (value is JsonElement element)
            {
                return JsonSerializer.Deserialize(element, typeInfo);
            }

            using JsonDocument document = JsonDocument.Parse(ToolJsonText.Write(value));

            return JsonSerializer.Deserialize(document.RootElement, typeInfo);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            return ToolErrors.Argument($"参数 {name.Value} 不是合法的 {typeof(T).Name}：{ex.Message}");
        }
    }

    /// <summary>按参数名取必填强类型值。缺失、null 或反序列化失败时给出参数错误。</summary>
    public ErrorOr<T> RequiredValue<T>(ToolName name, JsonTypeInfo<T> typeInfo)
    {
        if (!Has(name))
        {
            return ToolErrors.Argument($"缺少参数 {name.Value}。");
        }

        ErrorOr<T?> value = Value(name, typeInfo);
        if (value.IsError)
        {
            return value.ErrorsOrEmptyList;
        }

        return value.Value is { } present
            ? present
            : ToolErrors.Argument($"参数 {name.Value} 不能是 null。");
    }

    /// <summary>按参数名取必填文本。必填参数在调用前已由 <see cref="ToolFunction"/> 校验，取不到说明声明与调用体不一致。</summary>
    public string RequiredText(ToolName name) =>
        Text(name) ?? throw new InvalidOperationException($"必填参数 {name.Value} 缺失。");

    /// <summary>按参数名判断实参是否给出。JSON null 与 undefined 算未给出，补全的默认值不算给出。</summary>
    public bool Has(ToolName name) => _supplied.Contains(name.Value);

    /// <summary>补全布尔参数的默认值，给出集合保持原样。</summary>
    public ToolArguments WithDefaults(IReadOnlyList<ToolParameter> parameters)
    {
        Dictionary<string, object?> values = new(_values, StringComparer.Ordinal);

        foreach (ToolParameter parameter in parameters)
        {
            if (parameter.TryGetDefault(out object? value) && !Has(parameter.Name))
            {
                values[parameter.Name.Value] = value;
            }
        }

        return new ToolArguments(values, _supplied);
    }

    /// <summary>按参数名取真假值。文本形式只认 true 与 false，取不到时为空。</summary>
    public bool? Flag(ToolName name) => Value(name) switch
    {
        JsonElement { ValueKind: JsonValueKind.True } => true,
        JsonElement { ValueKind: JsonValueKind.False } => false,
        JsonElement { ValueKind: JsonValueKind.String } element when bool.TryParse(element.GetString(), out bool parsed) => parsed,
        bool flag => flag,
        string text when bool.TryParse(text, out bool parsed) => parsed,
        _ => null,
    };

    /// <summary>按参数名取字符串列表。单个字符串按单元素列表给出，数组元素按文本给出，非字符串元素按文本表示；缺参、JSON null 或类型不符时为空。</summary>
    public IReadOnlyList<string>? List(ToolName name) => Value(name) switch
    {
        JsonElement { ValueKind: JsonValueKind.Array } element =>
            [.. element.EnumerateArray().Select(TextOf)],
        JsonElement { ValueKind: JsonValueKind.String } element => [element.GetString() ?? string.Empty],
        string text => [text],
        string[] array => [.. array],
        IReadOnlyList<string> list => [.. list],
        _ => null,
    };

    /// <summary>产出替换了给定参数值的实参，未给出的参数保持原值。命令展开按结果把路径参数换成解析后的绝对路径。</summary>
    public ToolArguments Replace(IReadOnlyDictionary<ToolName, object?> replacements)
    {
        if (replacements.Count == 0)
        {
            return this;
        }

        Dictionary<string, object?> replaced = new(_values, StringComparer.Ordinal);
        foreach ((ToolName name, object? value) in replacements)
        {
            replaced[name.Value] = value;
        }

        return new ToolArguments(replaced, _supplied);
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

    private object? Value(ToolName name) => _values.TryGetValue(name.Value, out object? value) ? value : null;
}
