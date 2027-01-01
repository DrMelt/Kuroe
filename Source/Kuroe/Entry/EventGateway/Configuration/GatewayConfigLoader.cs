using System.Text;
using System.Text.Json;
using ErrorOr;

using Kuroe.EventGateway.Errors;
namespace Kuroe.EventGateway.Configuration;

/// <summary>事件配置的读取与校验：整体校验后一次给出全部错误，不返回部分配置。</summary>
internal static class GatewayConfigLoader
{
    private const string GitHubSource = "github";
    private const string GitLabSource = "gitlab";
    private const string ForgejoSource = "forgejo";
    private const string GiteaSource = "gitea";

    /// <summary>读取并校验配置文件。</summary>
    public static ErrorOr<GatewayConfig> Load(string file)
    {
        string text;
        try
        {
            using StreamReader reader = new(file, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            text = reader.ReadToEnd();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [GatewayErrors.ConfigRead(file, ex.Message)];
        }

        return Parse(text);
    }

    /// <summary>解析并校验配置文本。</summary>
    public static ErrorOr<GatewayConfig> Parse(string text)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(text);
        }
        catch (JsonException ex)
        {
            return [GatewayErrors.ConfigFormat(ex.Message)];
        }

        using (document)
        {
            return ParseRoot(document.RootElement);
        }
    }

    private static ErrorOr<GatewayConfig> ParseRoot(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return [GatewayErrors.ConfigFormat("根节点必须是对象。")];
        }

        if (!root.TryGetProperty("Sources", out JsonElement sourcesElement))
        {
            return [GatewayErrors.ConfigInvalid("配置缺少 Sources。")];
        }

        if (sourcesElement.ValueKind != JsonValueKind.Object)
        {
            return [GatewayErrors.ConfigInvalid("Sources 必须是对象。")];
        }

        Dictionary<string, SourceConfig> sources = new(StringComparer.OrdinalIgnoreCase);
        List<Error> errors = [];
        foreach (JsonProperty sourceProperty in sourcesElement.EnumerateObject())
        {
            string name = sourceProperty.Name.Trim();
            string canonical = name.ToLowerInvariant();
            if (canonical is not (GitHubSource or GitLabSource or ForgejoSource or GiteaSource))
            {
                errors.Add(GatewayErrors.ConfigInvalid(
                    $"不支持的来源 {sourceProperty.Name}，只支持 github、gitlab、forgejo 与 gitea。"));

                continue;
            }

            if (sources.ContainsKey(canonical))
            {
                errors.Add(GatewayErrors.ConfigInvalid($"来源 {canonical} 重复配置。"));

                continue;
            }

            ErrorOr<SourceConfig> parsed = ParseSource(canonical, sourceProperty.Value);
            if (parsed.IsError)
            {
                errors.AddRange(parsed.ErrorsOrEmptyList);

                continue;
            }

            sources[canonical] = parsed.Value;
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        return new GatewayConfig(sources);
    }

    private static ErrorOr<SourceConfig> ParseSource(string name, JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return [GatewayErrors.ConfigInvalid($"来源 {name} 的配置必须是对象。")];
        }

        List<Error> errors = [];
        string secretEnvironment = DefaultSecretEnvironment(name);
        if (element.TryGetProperty("SecretEnvironment", out JsonElement secret))
        {
            if (secret.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(secret.GetString()))
            {
                errors.Add(GatewayErrors.ConfigInvalid($"来源 {name} 的 SecretEnvironment 必须是非空字符串。"));
            }
            else
            {
                secretEnvironment = secret.GetString() ?? secretEnvironment;
            }
        }

        List<TriggerRule> rules = [];
        if (!element.TryGetProperty("Rules", out JsonElement rulesElement))
        {
            errors.Add(GatewayErrors.ConfigInvalid($"来源 {name} 缺少 Rules。"));
        }
        else if (rulesElement.ValueKind != JsonValueKind.Array)
        {
            errors.Add(GatewayErrors.ConfigInvalid($"来源 {name} 的 Rules 必须是数组。"));
        }
        else
        {
            int index = 0;
            HashSet<string> names = new(StringComparer.Ordinal);
            foreach (JsonElement ruleElement in rulesElement.EnumerateArray())
            {
                ErrorOr<TriggerRule> parsed = ParseRule(name, index, ruleElement, names);
                if (parsed.IsError)
                {
                    errors.AddRange(parsed.ErrorsOrEmptyList);
                }
                else
                {
                    rules.Add(parsed.Value);
                }

                index++;
            }
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        return new SourceConfig(name, secretEnvironment, rules);
    }

    private static ErrorOr<TriggerRule> ParseRule(
        string source,
        int index,
        JsonElement element,
        HashSet<string> names)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return [GatewayErrors.ConfigInvalid($"来源 {source} 的第 {index + 1} 条规则必须是对象。")];
        }

        List<Error> errors = [];
        string defaultName = $"{source}[{index}]";
        string ruleName = OptionalString(element, "Name", defaultName, source, errors);
        if (!names.Add(ruleName))
        {
            errors.Add(GatewayErrors.ConfigInvalid($"来源 {source} 的规则名 {ruleName} 重复。"));
        }

        string eventName = RequiredString(element, "Event", source, ruleName, errors);
        string flow = RequiredString(element, "Flow", source, ruleName, errors);
        string? action = OptionalNullableString(element, "Action", source, ruleName, errors);
        string? repository = OptionalNullableString(element, "Repository", source, ruleName, errors);
        string? implementation = OptionalNullableString(element, "Implementation", source, ruleName, errors);
        Dictionary<string, string> inputs = ParseInputs(element, source, ruleName, errors);
        if (errors.Count > 0)
        {
            return errors;
        }

        return new TriggerRule(
            ruleName,
            eventName,
            action,
            repository,
            flow,
            implementation,
            inputs);
    }

    private static Dictionary<string, string> ParseInputs(
        JsonElement element,
        string source,
        string ruleName,
        List<Error> errors)
    {
        Dictionary<string, string> inputs = new(StringComparer.Ordinal);
        if (!element.TryGetProperty("Inputs", out JsonElement inputsElement))
        {
            return inputs;
        }

        if (inputsElement.ValueKind != JsonValueKind.Object)
        {
            errors.Add(GatewayErrors.ConfigInvalid($"来源 {source} 的规则 {ruleName} 的 Inputs 必须是对象。"));

            return inputs;
        }

        foreach (JsonProperty property in inputsElement.EnumerateObject())
        {
            if (string.IsNullOrWhiteSpace(property.Name))
            {
                errors.Add(GatewayErrors.ConfigInvalid($"来源 {source} 的规则 {ruleName} 的 Inputs 含空端口名。"));

                continue;
            }

            if (property.Value.ValueKind != JsonValueKind.String)
            {
                errors.Add(GatewayErrors.ConfigInvalid(
                    $"来源 {source} 的规则 {ruleName} 的输入 {property.Name} 必须是字符串模板。"));

                continue;
            }

            inputs[property.Name] = property.Value.GetString() ?? string.Empty;
        }

        return inputs;
    }

    private static string RequiredString(
        JsonElement element,
        string property,
        string source,
        string ruleName,
        List<Error> errors)
    {
        string? value = OptionalNullableString(element, property, source, ruleName, errors);
        if (string.IsNullOrWhiteSpace(value))
        {
            errors.Add(GatewayErrors.ConfigInvalid($"来源 {source} 的规则 {ruleName} 缺少 {property}。"));

            return string.Empty;
        }

        return value;
    }

    private static string OptionalString(
        JsonElement element,
        string property,
        string fallback,
        string source,
        List<Error> errors)
    {
        string? value = OptionalNullableString(element, property, source, fallback, errors);

        return string.IsNullOrWhiteSpace(value) ? fallback : value;
    }

    private static string? OptionalNullableString(
        JsonElement element,
        string property,
        string source,
        string ruleName,
        List<Error> errors)
    {
        if (!element.TryGetProperty(property, out JsonElement value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            errors.Add(GatewayErrors.ConfigInvalid($"来源 {source} 的规则 {ruleName} 的 {property} 必须是字符串。"));

            return null;
        }

        return value.GetString();
    }

    private static string DefaultSecretEnvironment(string source) => source switch
    {
        GitHubSource => "KUROE_GITHUB_WEBHOOK_SECRET",
        GitLabSource => "KUROE_GITLAB_WEBHOOK_SECRET",
        ForgejoSource => "KUROE_FORGEJO_WEBHOOK_SECRET",
        GiteaSource => "KUROE_GITEA_WEBHOOK_SECRET",
        _ => throw new InvalidOperationException($"不支持的来源 {source}。"),
    };
}
