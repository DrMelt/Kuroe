using System.Text.Json;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Rule;

namespace Kuroe.Host.Ability.Tool.Implementation.ContractTool;

/// <summary>交回端口值的 JSON Schema：按当前执行的端口声明给出每个端口的字符串或对象形态，允许只提交其中一部分。
/// 承载触发的端口带上本次执行规则对触发位的最终要求，schema 根上按规则表写出约束列表。</summary>
internal static class ContractPortSchemas
{
    /// <summary>按需交回端口与本执行规则表生成工具输入 schema，valuesJson 承载端口对象。</summary>
    /// <param name="ports">本次执行声明的需交回端口。</param>
    /// <param name="rules">本次执行请求携带的规则表，未给出时为空。</param>
    public static ToolInputSchema Of(IReadOnlyList<ExecutionOutputPort> ports, ExecutionRuleTable? rules)
    {
        using MemoryStream buffer = new();
        using (Utf8JsonWriter writer = new(buffer))
        {
            writer.WriteStartObject();
            writer.WriteString("type", "object");
            writer.WriteStartObject("properties");
            writer.WritePropertyName("valuesJson");
            writer.WriteStartObject();
            writer.WriteString("type", "object");
            writer.WriteString("description", "端口名到值的对象。可只提交需要新增或覆盖的端口，未提交的端口保留先前的值；不能提交未声明的端口，触发位写在端口对象内。");
            writer.WriteStartObject("properties");
            foreach (ExecutionOutputPort port in ports)
            {
                writer.WritePropertyName(port.Name.Value);
                WritePort(writer, port, rules);
            }

            writer.WriteEndObject();
            WriteConstraints(writer, rules);
            writer.WriteNumber("minProperties", 1);
            writer.WriteBoolean("additionalProperties", false);
            writer.WriteEndObject();
            writer.WriteEndObject();
            writer.WriteStartArray("required");
            writer.WriteStringValue("valuesJson");
            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        using JsonDocument document = JsonDocument.Parse(buffer.ToArray());

        return ToolInputSchema.FromJson(document.RootElement);
    }

    /// <summary>按执行规则表写出约束列表：规则名、可选提示文本、表达式与引用端口。没有规则时不写该键。</summary>
    private static void WriteConstraints(Utf8JsonWriter writer, ExecutionRuleTable? rules)
    {
        if (rules is not { Rules.Count: > 0 } table)
        {
            return;
        }

        writer.WriteStartArray("constraints");
        foreach (ExecutionRule rule in table.Rules)
        {
            writer.WriteStartObject();
            writer.WriteString("name", rule.Name.Value);
            if (!string.IsNullOrWhiteSpace(rule.Message))
            {
                writer.WriteString("message", rule.Message);
            }

            writer.WritePropertyName("expression");
            JsonSerializer.Serialize(
                writer,
                ContractExpressionData.From(rule.Expression),
                ContractToolJson.Default.ContractExpressionData);
            writer.WriteStartArray("ports");
            foreach (ExecutionPortName port in ExecutionRulePorts.Referenced(rule.Expression))
            {
                writer.WriteStringValue(port.Value);
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    private static void WritePort(Utf8JsonWriter writer, ExecutionOutputPort port, ExecutionRuleTable? rules)
    {
        bool carriesText = CarriesText(port);
        if (!port.CarriesTrigger)
        {
            WriteTextPort(
                writer,
                port,
                carriesText ? PortValueFields.TextDescription : "交回空文本或端口名，内容不进入产出");
            return;
        }

        writer.WriteStartObject();
        writer.WriteString("type", "object");
        WriteDescription(writer, port, carriesText ? "交回的文本与触发位" : "触发位");
        writer.WriteStartObject("properties");
        if (carriesText)
        {
            WriteField(writer, PortValueFields.Text, "string", PortValueFields.TextDescription);
        }

        WriteField(writer, PortValueFields.Trigger, "boolean", PortValueFields.TriggerDescription);
        writer.WriteEndObject();
        if (carriesText)
        {
            WriteRequired(writer, PortValueFields.Text, PortValueFields.Trigger);
        }
        else
        {
            WriteRequired(writer, PortValueFields.Trigger);
        }

        writer.WriteBoolean("additionalProperties", false);
        if (ContractPortTriggers.Summary(port, rules) is { } requirement)
        {
            writer.WriteString(ContractPortTriggers.Field, requirement);
        }

        writer.WriteEndObject();
    }

    private static void WriteTextPort(Utf8JsonWriter writer, ExecutionOutputPort port, string fallback)
    {
        writer.WriteStartObject();
        writer.WriteString("type", "string");
        WriteDescription(writer, port, fallback);
        writer.WriteEndObject();
    }

    private static void WriteField(Utf8JsonWriter writer, string name, string type, string description)
    {
        writer.WriteStartObject(name);
        writer.WriteString("type", type);
        writer.WriteString("description", description);
        writer.WriteEndObject();
    }

    private static void WriteDescription(Utf8JsonWriter writer, ExecutionOutputPort port, string fallback) =>
        writer.WriteString("description", port.Description is { Length: > 0 } description ? description : fallback);

    private static void WriteRequired(Utf8JsonWriter writer, params string[] names)
    {
        writer.WriteStartArray("required");
        foreach (string name in names)
        {
            writer.WriteStringValue(name);
        }

        writer.WriteEndArray();
    }

    /// <summary>端口是否承载文本内容，信号端口不承载内容。</summary>
    private static bool CarriesText(ExecutionOutputPort port) => port.Kind != ExecutionPortKind.Signal;
}
