using System.Text.Json;

namespace Kuroe.EventGateway.Webhook;

/// <summary>平台载荷到归一化事件的转换：只提取事件名、动作与仓库，其余保留原文。</summary>
internal static class WebhookPayload
{
    /// <summary>按来源解析归一化事件，载荷不是合法 JSON 对象时返回 false。</summary>
    public static bool TryNormalize(
        string source,
        string deliveryId,
        string eventType,
        string rawPayload,
        DateTimeOffset receivedAt,
        out NormalizedEvent normalized)
    {
        normalized = default!;
        if (!TryParseObject(rawPayload, out JsonElement root))
        {
            return false;
        }

        string? action = source == "github"
            ? Action(root)
            : source == "gitlab" ? GitLabAction(root, eventType) : GiteaFamilyAction(root, eventType);
        string? repository = source == "github"
            ? Repository(root)
            : source == "gitlab" ? GitLabRepository(root) : GiteaFamilyRepository(root);
        normalized = new NormalizedEvent(
            source,
            deliveryId,
            eventType,
            action,
            repository,
            receivedAt,
            rawPayload);

        return true;
    }

    private static string? Action(JsonElement root) =>
        root.TryGetProperty("action", out JsonElement action) && action.ValueKind == JsonValueKind.String
            ? action.GetString()
            : null;

    private static string? Repository(JsonElement root) =>
        root.TryGetProperty("repository", out JsonElement repository)
        && repository.ValueKind == JsonValueKind.Object
        && repository.TryGetProperty("full_name", out JsonElement name)
        && name.ValueKind == JsonValueKind.String
            ? name.GetString()
            : null;

    private static string? GiteaFamilyAction(JsonElement root, string eventType)
    {
        if (Action(root) is { } action)
        {
            return action;
        }

        return eventType switch
        {
            "push" => "push",
            "issues" => "issues",
            "pull_request" => "pull_request",
            _ => null,
        };
    }

    private static string? GiteaFamilyRepository(JsonElement root) => Repository(root);

    private static string? GitLabAction(JsonElement root, string eventType)
    {
        if (root.TryGetProperty("object_attributes", out JsonElement attributes)
            && attributes.ValueKind == JsonValueKind.Object
            && attributes.TryGetProperty("action", out JsonElement action)
            && action.ValueKind == JsonValueKind.String)
        {
            return action.GetString();
        }

        if (root.TryGetProperty("action", out JsonElement direct) && direct.ValueKind == JsonValueKind.String)
        {
            return direct.GetString();
        }

        return eventType switch
        {
            "Push Hook" => "push",
            "Tag Push Hook" => "tag_push",
            _ => null,
        };
    }

    private static string? GitLabRepository(JsonElement root)
    {
        if (root.TryGetProperty("project", out JsonElement project)
            && project.ValueKind == JsonValueKind.Object
            && project.TryGetProperty("path_with_namespace", out JsonElement path)
            && path.ValueKind == JsonValueKind.String)
        {
            return path.GetString();
        }

        return root.TryGetProperty("repository", out JsonElement repository)
            && repository.ValueKind == JsonValueKind.Object
            && repository.TryGetProperty("name", out JsonElement name)
            && name.ValueKind == JsonValueKind.String
                ? name.GetString()
                : null;
    }

    private static bool TryParseObject(string text, out JsonElement root)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(text);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                root = default;

                return false;
            }

            root = document.RootElement.Clone();

            return true;
        }
        catch (JsonException)
        {
            root = default;

            return false;
        }
    }
}
