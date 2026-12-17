using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;

namespace Kuroe.Host.Ability.Tool.Surface.Contract.Argument;

/// <summary>把输入绑定的类型失败写成带参数路径、期望类型与收到值的字段级拒绝说明。</summary>
internal static class ToolInputMismatch
{
    private const int ReceivedLimit = 100;
    private const string IntegerType = "integer";

    /// <summary>按输入模型 schema 与原始实参描述一次类型失败，取不到路径时给出通用说明。</summary>
    public static Error Create(
        JsonTypeInfo inputType,
        JsonException error,
        IReadOnlyDictionary<string, object?> values)
    {
        if (!TryParsePath(error.Path, out List<PathPart> parts))
        {
            return ToolErrors.Argument("参数不合法。");
        }

        string label = Label(parts);
        Expected? expected = ExpectedType(inputType, parts);
        ReceivedValue? received = Received(values, parts);

        if (expected is not { } target)
        {
            return ToolErrors.Argument(received is { } raw
                ? $"参数 {label} 不合法，收到 {raw.Text}。"
                : $"参数 {label} 不合法。");
        }

        if (target.JsonType == IntegerType && received is { IsInteger: true } number)
        {
            return ToolErrors.Argument($"参数 {label} 超出整数取值范围，收到 {number.Text}。");
        }

        return ToolErrors.Argument(received is { } value
            ? $"参数 {label} 要是{target.Word}，收到 {value.Text}。"
            : $"参数 {label} 要是{target.Word}。");
    }

    private static bool TryParsePath(string? path, out List<PathPart> parts)
    {
        parts = [];
        if (string.IsNullOrEmpty(path) || !path.StartsWith("$.", StringComparison.Ordinal))
        {
            return false;
        }

        int position = 2;
        while (position < path.Length)
        {
            int start = position;
            while (position < path.Length && path[position] is not ('.' or '['))
            {
                position++;
            }

            if (position == start)
            {
                return false;
            }

            parts.Add(PathPart.Named(path[start..position]));

            while (position < path.Length && path[position] == '[')
            {
                int close = path.IndexOf(']', position + 1);
                if (close < 0
                    || !int.TryParse(
                        path.AsSpan(position + 1, close - position - 1),
                        NumberStyles.None,
                        CultureInfo.InvariantCulture,
                        out int index))
                {
                    return false;
                }

                parts.Add(PathPart.At(index));
                position = close + 1;
            }

            if (position < path.Length)
            {
                if (path[position] != '.')
                {
                    return false;
                }

                position++;
                if (position == path.Length)
                {
                    return false;
                }
            }
        }

        return parts.Count > 0 && parts[0].Name is not null;
    }

    private static string Label(List<PathPart> parts)
    {
        StringBuilder builder = new();
        foreach (PathPart part in parts)
        {
            if (part.Name is { } name)
            {
                if (builder.Length > 0)
                {
                    builder.Append('.');
                }

                builder.Append(name);
            }
            else
            {
                builder.Append('[')
                    .Append(part.Index.ToString(CultureInfo.InvariantCulture))
                    .Append(']');
            }
        }

        return builder.ToString();
    }

    private static Expected? ExpectedType(JsonTypeInfo inputType, List<PathPart> parts)
    {
        JsonElement schema = ToolInputSchema.FromType(inputType).Json;
        foreach (PathPart part in parts)
        {
            if (schema.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            if (part.Name is { } name)
            {
                if (!schema.TryGetProperty("properties", out JsonElement properties)
                    || !properties.TryGetProperty(name, out JsonElement property))
                {
                    return null;
                }

                schema = property;
            }
            else
            {
                if (!schema.TryGetProperty("items", out JsonElement items))
                {
                    return null;
                }

                schema = items;
            }
        }

        return ExpectedOf(schema);
    }

    private static Expected? ExpectedOf(JsonElement schema)
    {
        if (schema.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (schema.TryGetProperty("type", out JsonElement type))
        {
            if (type.ValueKind == JsonValueKind.String)
            {
                return Named(type.GetString());
            }

            if (type.ValueKind == JsonValueKind.Array)
            {
                Expected? fallback = null;
                foreach (JsonElement item in type.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.String || Named(item.GetString()) is not { } itemType)
                    {
                        continue;
                    }

                    if (itemType.JsonType != "string")
                    {
                        return itemType;
                    }

                    fallback ??= itemType;
                }

                if (fallback is not null)
                {
                    return fallback;
                }
            }
        }

        if (schema.TryGetProperty("anyOf", out JsonElement branches) && branches.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement branch in branches.EnumerateArray())
            {
                if (ExpectedOf(branch) is { } branchType)
                {
                    return branchType;
                }
            }
        }

        return null;
    }

    private static Expected? Named(string? type) => type switch
    {
        "string" => new Expected("字符串", "string"),
        "boolean" => new Expected("布尔", "boolean"),
        IntegerType => new Expected("整数", IntegerType),
        "number" => new Expected("数字", "number"),
        "array" => new Expected("列表", "array"),
        "object" => new Expected("对象", "object"),
        _ => null,
    };

    private static ReceivedValue? Received(IReadOnlyDictionary<string, object?> values, List<PathPart> parts)
    {
        if (parts[0].Name is not { } name
            || !values.TryGetValue(name, out object? value)
            || value is null)
        {
            return null;
        }

        using JsonDocument document = JsonDocument.Parse(ToolJsonText.Write(value));
        JsonElement current = document.RootElement;
        foreach (PathPart part in parts.Skip(1))
        {
            if (part.Name is { } child)
            {
                if (current.ValueKind != JsonValueKind.Object
                    || !current.TryGetProperty(child, out JsonElement next))
                {
                    return null;
                }

                current = next;
            }
            else
            {
                if (current.ValueKind != JsonValueKind.Array || part.Index >= current.GetArrayLength())
                {
                    return null;
                }

                current = current[part.Index];
            }
        }

        string text = current.ValueKind switch
        {
            JsonValueKind.String => current.GetString() ?? string.Empty,
            JsonValueKind.Null or JsonValueKind.Undefined => "空",
            _ => current.GetRawText(),
        };

        if (text.Length == 0)
        {
            return new ReceivedValue("空", false);
        }

        string shown = text.Length > ReceivedLimit
            ? string.Concat(text.AsSpan(0, ReceivedLimit), "…")
            : text;

        return new ReceivedValue(shown, IsIntegerLiteral(text));
    }

    /// <summary>文本是否为整数数字字面量：可选负号后全部是数字。</summary>
    private static bool IsIntegerLiteral(string text)
    {
        ReadOnlySpan<char> digits = text.StartsWith('-') ? text.AsSpan(1) : text;

        if (digits.IsEmpty)
        {
            return false;
        }

        foreach (char character in digits)
        {
            if (!char.IsAsciiDigit(character))
            {
                return false;
            }
        }

        return true;
    }

    private readonly record struct Expected(string Word, string JsonType);

    private readonly record struct ReceivedValue(string Text, bool IsInteger);

    private readonly record struct PathPart(string? Name, int Index)
    {
        public static PathPart Named(string name) => new(name, -1);

        public static PathPart At(int index) => new(null, index);
    }
}
