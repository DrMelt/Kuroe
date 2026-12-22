using System.Text.Json;
using Kuroe.FlowDescription.Description.Contract;

namespace Kuroe.FlowDescription.Json.FileSystem;

/// <summary>输出校验规则表的写出：只映射字段，未写的提示文本与默认触发状态都不写出。
/// 表达式对象只写一个键，端口要求触发时写成端口名，要求未触发时写成带 Name 与 State 的对象。</summary>
static class OutputValidationWriter
{
    /// <summary>写节点对象上的输出校验规则表：没有规则时返回 null，由写侧口径省略该字段。</summary>
    public static JsonElement? Write(OutputValidationDescription? validation)
    {
        if (validation is not { Rules.Count: > 0 } declared)
        {
            return null;
        }

        return Build(writer =>
        {
            writer.WriteStartArray();
            foreach (OutputRuleDescription rule in declared.Rules)
            {
                WriteRule(writer, rule);
            }

            writer.WriteEndArray();
        });
    }

    private static void WriteRule(Utf8JsonWriter writer, OutputRuleDescription rule)
    {
        writer.WriteStartObject();
        writer.WriteString("Name", rule.Name);
        writer.WritePropertyName("Expression");
        WriteExpression(writer, rule.Expression);
        if (rule.Message is { } message)
        {
            writer.WriteString("Message", message);
        }

        writer.WriteEndObject();
    }

    private static void WriteExpression(Utf8JsonWriter writer, OutputExpressionDescription expression)
    {
        writer.WriteStartObject();
        switch (expression)
        {
            case OutputExpressionDescription.All all:
                WriteOperands(writer, "All", all.Operands);
                break;

            case OutputExpressionDescription.Any any:
                WriteOperands(writer, "Any", any.Operands);
                break;

            case OutputExpressionDescription.Negation not:
                writer.WritePropertyName("Not");
                WriteExpression(writer, not.Operand);
                break;

            case OutputExpressionDescription.Port port:
                WritePort(writer, port);
                break;

            case OutputExpressionDescription.Count count:
                writer.WriteStartObject("Count");
                WriteOperands(writer, "Operands", count.Operands);
                writer.WriteString("Comparison", count.Comparison.ToString());
                writer.WriteNumber("Value", count.Value);
                writer.WriteEndObject();
                break;
        }

        writer.WriteEndObject();
    }

    private static void WriteOperands(
        Utf8JsonWriter writer,
        string key,
        IReadOnlyList<OutputExpressionDescription> operands)
    {
        writer.WriteStartArray(key);
        foreach (OutputExpressionDescription operand in operands)
        {
            WriteExpression(writer, operand);
        }

        writer.WriteEndArray();
    }

    /// <summary>写端口状态：未写状态或要求触发时只写端口名，要求未触发时写对象。</summary>
    private static void WritePort(Utf8JsonWriter writer, OutputExpressionDescription.Port port)
    {
        if (port.State == TriggerStateDescription.Fired)
        {
            writer.WriteString("Port", port.Name);

            return;
        }

        writer.WriteStartObject("Port");
        writer.WriteString("Name", port.Name);
        writer.WriteString("State", port.State.ToString());
        writer.WriteEndObject();
    }

    private static JsonElement Build(Action<Utf8JsonWriter> write)
    {
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream))
        {
            write(writer);
        }

        using JsonDocument document = JsonDocument.Parse(stream.ToArray());

        return document.RootElement.Clone();
    }
}