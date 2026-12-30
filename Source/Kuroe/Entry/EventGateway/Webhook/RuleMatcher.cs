using ErrorOr;

using Kuroe.EventGateway.Configuration;
using Kuroe.EventGateway.Errors;
namespace Kuroe.EventGateway.Webhook;

/// <summary>规则匹配与开始输入渲染：按规则匹配事件，并把字段模板替换为任务开始输入文本。</summary>
internal static class RuleMatcher
{
    /// <summary>在来源规则表中找出第一条匹配规则。</summary>
    public static TriggerRule? Match(SourceConfig source, NormalizedEvent normalized) =>
        source.Rules.FirstOrDefault(rule => rule.Matches(normalized));

    /// <summary>渲染规则的开始输入：$field 引用 $event.action、$event.repository、$delivery 与载荷路径。</summary>
    public static ErrorOr<IReadOnlyDictionary<string, string>> Render(TriggerRule rule, NormalizedEvent normalized)
    {
        Dictionary<string, string> inputs = new(StringComparer.Ordinal);
        foreach ((string port, string template) in rule.Inputs)
        {
            ErrorOr<string> rendered = RenderTemplate(rule.Name, template, normalized);
            if (rendered.IsError)
            {
                return rendered.ErrorsOrEmptyList;
            }

            inputs[port] = rendered.Value;
        }

        return inputs;
    }

    private static ErrorOr<string> RenderTemplate(string rule, string template, NormalizedEvent normalized)
    {
        System.Text.StringBuilder builder = new();
        int position = 0;
        while (position < template.Length)
        {
            int start = template.IndexOf('$', position);
            if (start < 0)
            {
                builder.Append(template, position, template.Length - position);

                break;
            }

            if (start > position)
            {
                builder.Append(template, position, start - position);
            }

            int end = start + 1;
            while (end < template.Length
                && (char.IsLetterOrDigit(template[end]) || template[end] is '_' or '.'))
            {
                end++;
            }

            if (end == start + 1)
            {
                builder.Append('$');
                position = end;

                continue;
            }

            string reference = template[(start + 1)..end];
            string? value = Value(reference, normalized);
            if (value is null)
            {
                return [GatewayErrors.RuleFieldMissing(rule, reference)];
            }

            builder.Append(value);
            position = end;
        }

        return builder.ToString();
    }

    private static string? Value(string reference, NormalizedEvent normalized) => reference switch
    {
        "source" => normalized.Source,
        "delivery" => normalized.DeliveryId,
        "event" => normalized.EventType,
        "action" => normalized.Action,
        "repository" => normalized.Repository,
        _ when reference.StartsWith("event.", StringComparison.Ordinal) =>
            normalized.Field(reference["event.".Length..]),
        _ => null,
    };
}
