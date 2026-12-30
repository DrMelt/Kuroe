using Kuroe.EventGateway.Webhook;
namespace Kuroe.EventGateway.Configuration;

/// <summary>事件配置：已配置的来源与各来源的触发规则。</summary>
internal sealed record GatewayConfig(IReadOnlyDictionary<string, SourceConfig> Sources)
{
    /// <summary>按来源名查找配置，名字不区分大小写。</summary>
    public SourceConfig? FindSource(string name) =>
        Sources.TryGetValue(name, out SourceConfig? source) ? source : null;
}

/// <summary>一个来源的配置：密钥环境变量名与规则表。</summary>
internal sealed record SourceConfig(
    string Name,
    string SecretEnvironment,
    IReadOnlyList<TriggerRule> Rules);

/// <summary>一条触发规则：匹配条件与提交的任务流程和开始输入模板。</summary>
internal sealed record TriggerRule(
    string Name,
    string Event,
    string? Action,
    string? Repository,
    string Flow,
    string? Implementation,
    IReadOnlyDictionary<string, string> Inputs)
{
    /// <summary>规则是否匹配归一化后的事件。</summary>
    public bool Matches(NormalizedEvent normalized) =>
        MatchesValue(Event, normalized.EventType)
        && MatchesValue(Action, normalized.Action)
        && MatchesValue(Repository, normalized.Repository);

    private static bool MatchesValue(string? condition, string? value) =>
        string.IsNullOrEmpty(condition)
        || condition == "*"
        || string.Equals(condition, value, StringComparison.OrdinalIgnoreCase);
}
