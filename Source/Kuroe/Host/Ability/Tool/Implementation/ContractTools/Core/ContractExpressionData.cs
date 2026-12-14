using System.Text.Json;
using System.Text.Json.Serialization;
using Kuroe.Kernel.Execution.Contract.Rules;

namespace Kuroe.Host.Ability.Tool.Implementation.ContractTools;

/// <summary>规则表达式的类型化形状，序列化为与契约规则表一致的 JSON。</summary>
[JsonConverter(typeof(ContractExpressionJsonConverter))]
public abstract record ContractExpressionData
{
    /// <summary>把执行规则表达式转换成类型化 data。</summary>
    public static ContractExpressionData From(ExecutionExpression expression) =>
        expression switch
        {
            ExecutionExpression.All all => new All([.. all.Operands.Select(From)]),
            ExecutionExpression.Any any => new Any([.. any.Operands.Select(From)]),
            ExecutionExpression.Negation not => new Negation(From(not.Operand)),
            ExecutionExpression.Port port => new Port(port.Name.Value, port.State),
            ExecutionExpression.Count count => new Count(
                [.. count.Operands.Select(From)],
                count.Comparison,
                count.Value),
            _ => throw new InvalidOperationException($"不认识的执行规则表达式 {expression.GetType().Name}。"),
        };
    /// <summary>全部操作数成立。</summary>
    public sealed record All(IReadOnlyList<ContractExpressionData> Operands) : ContractExpressionData;

    /// <summary>任一操作数成立。</summary>
    public sealed record Any(IReadOnlyList<ContractExpressionData> Operands) : ContractExpressionData;

    /// <summary>操作数不成立。</summary>
    public sealed record Negation(ContractExpressionData Operand) : ContractExpressionData;

    /// <summary>端口状态要求。</summary>
    public sealed record Port(string Name, ExecutionTriggerState Required) : ContractExpressionData;

    /// <summary>操作数计数比较。</summary>
    public sealed record Count(
        IReadOnlyList<ContractExpressionData> Operands,
        ExecutionComparison Comparison,
        int Value) : ContractExpressionData;
}

/// <summary>规则表达式的 JSON 转换器，保持 All、Any、Not、Port、Count 五类形状。</summary>
internal sealed class ContractExpressionJsonConverter : JsonConverter<ContractExpressionData>
{
    public override ContractExpressionData Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using JsonDocument document = JsonDocument.ParseValue(ref reader);
        return Read(document.RootElement);
    }

    public override void Write(Utf8JsonWriter writer, ContractExpressionData value, JsonSerializerOptions options) =>
        Write(writer, value);

    private static ContractExpressionData Read(JsonElement element)
    {
        if (element.TryGetProperty("All", out JsonElement all))
        {
            return new ContractExpressionData.All(ReadOperands(all));
        }

        if (element.TryGetProperty("Any", out JsonElement any))
        {
            return new ContractExpressionData.Any(ReadOperands(any));
        }

        if (element.TryGetProperty("Not", out JsonElement not))
        {
            return new ContractExpressionData.Negation(Read(not));
        }

        if (element.TryGetProperty("Port", out JsonElement port))
        {
            return new ContractExpressionData.Port(
                port.GetProperty("Name").GetString() ?? string.Empty,
                ReadEnum<ExecutionTriggerState>(port.GetProperty("Required")));
        }

        if (element.TryGetProperty("Count", out JsonElement count))
        {
            return new ContractExpressionData.Count(
                ReadOperands(count.GetProperty("Operands")),
                ReadEnum<ExecutionComparison>(count.GetProperty("Comparison")),
                count.GetProperty("Value").GetInt32());
        }

        throw new JsonException("不认识的执行规则表达式。");
    }

    private static IReadOnlyList<ContractExpressionData> ReadOperands(JsonElement element) =>
        [.. element.EnumerateArray().Select(Read)];

    /// <summary>按字符串读取枚举值，未知值以 JSON 异常拒绝。</summary>
    private static T ReadEnum<T>(JsonElement element) where T : struct, Enum =>
        Enum.TryParse(element.GetString(), out T value)
            ? value
            : throw new JsonException($"无法解析 {typeof(T).Name}。");

    private static void Write(Utf8JsonWriter writer, ContractExpressionData expression)
    {
        switch (expression)
        {
            case ContractExpressionData.All all:
                WriteOperands(writer, "All", all.Operands);
                break;

            case ContractExpressionData.Any any:
                WriteOperands(writer, "Any", any.Operands);
                break;

            case ContractExpressionData.Negation not:
                writer.WriteStartObject();
                writer.WritePropertyName("Not");
                Write(writer, not.Operand);
                writer.WriteEndObject();
                break;

            case ContractExpressionData.Port port:
                writer.WriteStartObject();
                writer.WriteStartObject("Port");
                writer.WriteString("Name", port.Name);
                writer.WriteString("Required", port.Required.ToString());
                writer.WriteEndObject();
                writer.WriteEndObject();
                break;

            case ContractExpressionData.Count count:
                writer.WriteStartObject();
                writer.WriteStartObject("Count");
                WriteExpressionArray(writer, "Operands", count.Operands);
                writer.WriteString("Comparison", count.Comparison.ToString());
                writer.WriteNumber("Value", count.Value);
                writer.WriteEndObject();
                writer.WriteEndObject();
                break;

            default:
                throw new InvalidOperationException(
                    $"不认识的执行规则表达式 {expression.GetType().Name}。");
        }
    }

    private static void WriteOperands(
        Utf8JsonWriter writer,
        string name,
        IReadOnlyList<ContractExpressionData> operands)
    {
        writer.WriteStartObject();
        WriteExpressionArray(writer, name, operands);
        writer.WriteEndObject();
    }

    private static void WriteExpressionArray(
        Utf8JsonWriter writer,
        string name,
        IReadOnlyList<ContractExpressionData> operands)
    {
        writer.WriteStartArray(name);
        foreach (ContractExpressionData operand in operands)
        {
            Write(writer, operand);
        }

        writer.WriteEndArray();
    }
}