using System.Text.Json;
using ErrorOr;
using Kuroe.FlowDescription.Description.Contract;
using Kuroe.FlowDescription.Description.Contract.Reporting;

namespace Kuroe.FlowDescription.Json.FileSystem;

/// <summary>输出校验规则表的读入：把节点对象上的字段读成规则的形状，只判断形状与取值，不判断端口是否存在。
/// 表达式按对象形式递归读取，每个表达式对象只写一个键。</summary>
static class OutputValidationReader
{
    /// <summary>节点对象上是否写了规则表：未写、写 null 与写空数组都按没有规则处理。</summary>
    public static bool Declares(JsonElement? element)
    {
        if (element is not { } value)
        {
            return false;
        }

        return value.ValueKind switch
        {
            JsonValueKind.Null or JsonValueKind.Undefined => false,
            JsonValueKind.Array => value.GetArrayLength() > 0,
            _ => true,
        };
    }

    /// <summary>读节点对象上的输出校验规则表：未写或写 null 时没有规则，空数组同样按没有规则处理。</summary>
    public static OutputValidationDescription? Read(
        JsonElement? element,
        NodeScope scope,
        string label,
        List<Error> errors)
    {
        if (element is not { } value || value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.Array)
        {
            errors.Add(scope.Node(label, "OutputValidation 必须是规则数组，条目写 Name、Expression 与可选 Message。"));

            return null;
        }

        List<OutputRuleDescription> rules = [];
        HashSet<string> names = [];
        int index = 0;
        foreach (JsonElement entry in value.EnumerateArray())
        {
            index++;
            OutputRuleDescription? rule = ReadRule(entry, scope, label, index, errors);
            if (rule is null)
            {
                continue;
            }

            if (!names.Add(rule.Name))
            {
                errors.Add(scope.Node(label, $"OutputValidation 的规则名 {rule.Name} 重复。"));

                continue;
            }

            rules.Add(rule);
        }

        return rules.Count == 0 ? null : new OutputValidationDescription(rules);
    }

    private static OutputRuleDescription? ReadRule(
        JsonElement entry,
        NodeScope scope,
        string label,
        int index,
        List<Error> errors)
    {
        if (entry.ValueKind != JsonValueKind.Object)
        {
            errors.Add(scope.Node(label, "OutputValidation 的规则条目必须是带 Name 与 Expression 的对象。"));

            return null;
        }

        string? name = null;
        string? message = null;
        JsonElement? expression = null;
        bool invalid = false;
        foreach (JsonProperty property in entry.EnumerateObject())
        {
            switch (property.Name.ToLowerInvariant())
            {
                case "name":
                    if (property.Value.ValueKind != JsonValueKind.String
                        || property.Value.GetString() is not { } text
                        || string.IsNullOrWhiteSpace(text))
                    {
                        errors.Add(scope.Node(label, "输出校验规则的 Name 必须是规则名。"));
                        invalid = true;
                    }
                    else
                    {
                        name = text.Trim();
                    }

                    break;

                case "expression":
                    expression = property.Value;
                    break;

                case "message":
                    if (property.Value.ValueKind != JsonValueKind.String)
                    {
                        errors.Add(scope.Node(label, $"输出校验规则 {Rule(name, index)} 的 Message 键必须是提示文本。"));
                        invalid = true;
                    }
                    else
                    {
                        message = property.Value.GetString();
                    }

                    break;

                default:
                    errors.Add(scope.Node(label,
                        $"输出校验规则 {Rule(name, index)} 不认识键 {property.Name}，条目写 Name、Expression 与 Message。"));
                    invalid = true;
                    break;
            }
        }

        if (invalid)
        {
            return null;
        }

        if (name is null)
        {
            errors.Add(scope.Node(label, $"输出校验规则 {Rule(name, index)} 缺少 Name 键。"));

            return null;
        }

        if (expression is not { } source)
        {
            errors.Add(scope.Node(label, $"输出校验规则 {name} 缺少 Expression 键。"));

            return null;
        }

        OutputExpressionDescription? parsed = ReadExpression(source, scope, label, name, errors);

        return parsed is null ? null : new OutputRuleDescription(name, parsed, message);
    }

    /// <summary>读一个表达式：对象只写一个键，取 All、Any、Not、Port 或 Count。</summary>
    private static OutputExpressionDescription? ReadExpression(
        JsonElement element,
        NodeScope scope,
        string label,
        string rule,
        List<Error> errors)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            errors.Add(scope.Node(label,
                $"输出校验规则 {rule} 的表达式必须是对象，键写 All、Any、Not、Port 或 Count。"));

            return null;
        }

        List<JsonProperty> properties = [.. element.EnumerateObject()];
        if (properties.Count != 1)
        {
            errors.Add(scope.Node(label,
                $"输出校验规则 {rule} 的表达式只写一个键，取 All、Any、Not、Port 或 Count。"));

            return null;
        }

        JsonProperty property = properties[0];

        return property.Name.ToLowerInvariant() switch
        {
            "all" => ReadCombination(property.Value, scope, label, rule, "All", errors),
            "any" => ReadCombination(property.Value, scope, label, rule, "Any", errors),
            "not" => ReadNot(property.Value, scope, label, rule, errors),
            "port" => ReadPort(property.Value, scope, label, rule, errors),
            "count" => ReadCount(property.Value, scope, label, rule, errors),
            _ => UnknownExpression(property.Name, scope, label, rule, errors),
        };
    }

    /// <summary>读 All 与 Any：键名同时是子表达式数组的键，取值决定组合类型。</summary>
    private static OutputExpressionDescription? ReadCombination(
        JsonElement element,
        NodeScope scope,
        string label,
        string rule,
        string key,
        List<Error> errors)
    {
        IReadOnlyList<OutputExpressionDescription>? operands =
            ReadOperands(element, scope, label, rule, key, errors);
        if (operands is null)
        {
            return null;
        }

        return key == "All"
            ? new OutputExpressionDescription.All(operands)
            : new OutputExpressionDescription.Any(operands);
    }

    private static OutputExpressionDescription.Negation? ReadNot(
        JsonElement element,
        NodeScope scope,
        string label,
        string rule,
        List<Error> errors)
    {
        OutputExpressionDescription? operand = ReadExpression(element, scope, label, rule, errors);

        return operand is null ? null : new OutputExpressionDescription.Negation(operand);
    }

    /// <summary>读子表达式数组：至少一个，每个元素是一个表达式对象。</summary>
    private static List<OutputExpressionDescription>? ReadOperands(
        JsonElement element,
        NodeScope scope,
        string label,
        string rule,
        string key,
        List<Error> errors)
    {
        if (element.ValueKind != JsonValueKind.Array)
        {
            errors.Add(scope.Node(label, $"输出校验规则 {rule} 的 {key} 必须是表达式数组。"));

            return null;
        }

        List<OutputExpressionDescription> operands = [];
        foreach (JsonElement item in element.EnumerateArray())
        {
            OutputExpressionDescription? operand = ReadExpression(item, scope, label, rule, errors);
            if (operand is not null)
            {
                operands.Add(operand);
            }
        }

        if (operands.Count != element.GetArrayLength())
        {
            return null;
        }

        if (operands.Count == 0)
        {
            errors.Add(scope.Node(label, $"输出校验规则 {rule} 的 {key} 至少要写一个表达式。"));

            return null;
        }

        return operands;
    }

    /// <summary>读端口状态：写端口名即要求触发，或写带 Name 与可选 State 的对象。</summary>
    private static OutputExpressionDescription.Port? ReadPort(
        JsonElement element,
        NodeScope scope,
        string label,
        string rule,
        List<Error> errors)
    {
        if (element.ValueKind == JsonValueKind.String)
        {
            string? name = element.GetString();
            if (string.IsNullOrWhiteSpace(name))
            {
                errors.Add(scope.Node(label, $"输出校验规则 {rule} 的 Port 必须是输出端口名。"));

                return null;
            }

            return new OutputExpressionDescription.Port(name.Trim());
        }

        if (element.ValueKind != JsonValueKind.Object)
        {
            errors.Add(scope.Node(label, $"输出校验规则 {rule} 的 Port 写端口名，或带 Name 与可选 State 的对象。"));

            return null;
        }

        string? port = null;
        TriggerStateDescription state = TriggerStateDescription.Fired;
        bool invalid = false;
        foreach (JsonProperty property in element.EnumerateObject())
        {
            switch (property.Name.ToLowerInvariant())
            {
                case "name":
                    if (property.Value.ValueKind != JsonValueKind.String
                        || property.Value.GetString() is not { } text
                        || string.IsNullOrWhiteSpace(text))
                    {
                        errors.Add(scope.Node(label, $"输出校验规则 {rule} 的 Port 的 Name 键必须是输出端口名。"));
                        invalid = true;
                    }
                    else
                    {
                        port = text.Trim();
                    }

                    break;

                case "state":
                    if (!JsonEnumName.TryParseName(property.Value, out TriggerStateDescription parsed))
                    {
                        errors.Add(scope.Node(label, $"输出校验规则 {rule} 的 Port 的 State 应为 Fired 或 Unfired。"));
                        invalid = true;
                    }
                    else
                    {
                        state = parsed;
                    }

                    break;

                default:
                    errors.Add(scope.Node(label,
                        $"输出校验规则 {rule} 的 Port 不认识键 {property.Name}，只写 Name 与 State。"));
                    invalid = true;
                    break;
            }
        }

        if (invalid)
        {
            return null;
        }

        if (port is null)
        {
            errors.Add(scope.Node(label, $"输出校验规则 {rule} 的 Port 必须写 Name 键。"));

            return null;
        }

        return new OutputExpressionDescription.Port(port, state);
    }

    /// <summary>读个数统计：Operands 是参与统计的表达式，Comparison 是比较词，Value 是给定值。</summary>
    private static OutputExpressionDescription.Count? ReadCount(
        JsonElement element,
        NodeScope scope,
        string label,
        string rule,
        List<Error> errors)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            errors.Add(scope.Node(label,
                $"输出校验规则 {rule} 的 Count 必须是带 Operands、Comparison 与 Value 的对象。"));

            return null;
        }

        IReadOnlyList<OutputExpressionDescription>? operands = null;
        OutputComparisonDescription? comparison = null;
        int? value = null;
        bool invalid = false;
        foreach (JsonProperty property in element.EnumerateObject())
        {
            switch (property.Name.ToLowerInvariant())
            {
                case "operands":
                    operands = ReadOperands(property.Value, scope, label, rule, "Count.Operands", errors);
                    invalid |= operands is null;
                    break;

                case "comparison":
                    if (!JsonEnumName.TryParseName(property.Value, out OutputComparisonDescription parsedComparison))
                    {
                        errors.Add(scope.Node(label,
                            $"输出校验规则 {rule} 的 Count 的 Comparison 应为 AtLeast、AtMost 或 Exactly。"));
                        invalid = true;
                    }
                    else
                    {
                        comparison = parsedComparison;
                    }

                    break;

                case "value":
                    if (property.Value.ValueKind != JsonValueKind.Number
                        || !property.Value.TryGetInt32(out int parsedValue)
                        || parsedValue < 0)
                    {
                        errors.Add(scope.Node(label, $"输出校验规则 {rule} 的 Count 的 Value 必须是非负整数。"));
                        invalid = true;
                    }
                    else
                    {
                        value = parsedValue;
                    }

                    break;

                default:
                    errors.Add(scope.Node(label,
                        $"输出校验规则 {rule} 的 Count 不认识键 {property.Name}，只写 Operands、Comparison 与 Value。"));
                    invalid = true;
                    break;
            }
        }

        if (invalid)
        {
            return null;
        }

        if (operands is null)
        {
            errors.Add(scope.Node(label, $"输出校验规则 {rule} 的 Count 必须写 Operands 键。"));

            return null;
        }

        if (comparison is not { } parsedOperandComparison)
        {
            errors.Add(scope.Node(label, $"输出校验规则 {rule} 的 Count 必须写 Comparison 键。"));

            return null;
        }

        if (value is not { } compared)
        {
            errors.Add(scope.Node(label, $"输出校验规则 {rule} 的 Count 必须写 Value 键。"));

            return null;
        }

        return new OutputExpressionDescription.Count(operands, parsedOperandComparison, compared);
    }

    private static OutputExpressionDescription? UnknownExpression(
        string key,
        NodeScope scope,
        string label,
        string rule,
        List<Error> errors)
    {
        errors.Add(scope.Node(label,
            $"输出校验规则 {rule} 的表达式不认识键 {key}，表达式写 All、Any、Not、Port 或 Count。"));

        return null;
    }

    /// <summary>规则的称呼：写了名字用名字，否则用序号。</summary>
    private static string Rule(string? name, int index) => name ?? $"第 {index} 条";
}