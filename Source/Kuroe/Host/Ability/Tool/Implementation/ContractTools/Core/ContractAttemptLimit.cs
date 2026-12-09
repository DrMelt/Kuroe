using System.Text.Json;
using System.Text.Json.Serialization;

namespace Kuroe.Host.Ability.Tool.Implementation.ContractTools;

/// <summary>契约状态的执行上限：有限次数或“不限”。</summary>
[JsonConverter(typeof(ContractAttemptLimitJsonConverter))]
public readonly record struct ContractAttemptLimit
{
    /// <summary>有限次数，未设置时为空。</summary>
    public int? Count { get; private init; }

    /// <summary>不限文本，未设置时为空。</summary>
    public string? Text { get; private init; }

    /// <summary>有限次数。</summary>
    public static ContractAttemptLimit Of(int count) => new() { Count = count };

    /// <summary>不限次数。</summary>
    public static ContractAttemptLimit Unlimited { get; } = FromText("不限");

    /// <summary>按文本建立上限。</summary>
    public static ContractAttemptLimit FromText(string text) => new() { Text = text };
}

/// <summary>执行上限的 JSON 转换器：有限次数写整数，不限写字符串。</summary>
internal sealed class ContractAttemptLimitJsonConverter : JsonConverter<ContractAttemptLimit>
{
    public override ContractAttemptLimit Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType switch
        {
            JsonTokenType.Number => ContractAttemptLimit.Of(reader.GetInt32()),
            JsonTokenType.String => ContractAttemptLimit.FromText(reader.GetString() ?? string.Empty),
            _ => throw new JsonException("执行上限必须是整数或字符串。"),
        };

    public override void Write(Utf8JsonWriter writer, ContractAttemptLimit value, JsonSerializerOptions options)
    {
        if (value.Count is { } count)
        {
            writer.WriteNumberValue(count);
        }
        else
        {
            writer.WriteStringValue(value.Text ?? string.Empty);
        }
    }
}