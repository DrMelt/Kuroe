using System.Globalization;
using System.Text.Json;

namespace Kuroe.EventGateway.Webhook;

/// <summary>归一化后的事件：来源、投递标识、事件类型、动作、仓库与原始载荷。</summary>
internal sealed record NormalizedEvent(
    string Source,
    string DeliveryId,
    string EventType,
    string? Action,
    string? Repository,
    DateTimeOffset ReceivedAt,
    string RawPayload)
{
    /// <summary>按点号路径读取原始载荷中的字段，用于规则输入映射。载荷不是 JSON 对象时返回 null。</summary>
    public string? Field(string path)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(RawPayload);
        }
        catch (JsonException)
        {
            return null;
        }

        using (document)
        {
            JsonElement current = document.RootElement;
            foreach (string segment in path.Split('.', StringSplitOptions.RemoveEmptyEntries))
            {
                if (current.ValueKind == JsonValueKind.Object
                    && current.TryGetProperty(segment, out JsonElement property))
                {
                    current = property;

                    continue;
                }

                if (current.ValueKind == JsonValueKind.Array
                    && int.TryParse(segment, CultureInfo.InvariantCulture, out int index)
                    && index >= 0
                    && index < current.GetArrayLength())
                {
                    current = current[index];

                    continue;
                }

                return null;
            }

            return current.ValueKind switch
            {
                JsonValueKind.String => current.GetString() ?? string.Empty,
                JsonValueKind.Null => null,
                _ => current.GetRawText(),
            };
        }
    }
}
