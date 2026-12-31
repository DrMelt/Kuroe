using System.Text;
using System.Text.Json;
using ErrorOr;

using Kuroe.EventGateway.Errors;
using Kuroe.EventGateway.Webhook;
namespace Kuroe.EventGateway.Inbox;

/// <summary>事件收件箱的文件实现：按投递标识幂等写入原始事件，并维护处理状态。</summary>
internal sealed class EventInbox(string directory)
{
    private readonly Lock _gate = new();

    /// <summary>收件箱目录的绝对路径。</summary>
    public string Directory { get; } = Path.GetFullPath(directory);

    /// <summary>按投递标识写入事件；已存在时不做改动，返回是否新建。</summary>
    public ErrorOr<bool> Add(NormalizedEvent normalized)
    {
        lock (_gate)
        {
            try
            {
                System.IO.Directory.CreateDirectory(Directory);
                string file = PathFor(normalized.Source, normalized.DeliveryId);
                if (File.Exists(file))
                {
                    return false;
                }

                EventReceipt receipt = new(
                    $"{normalized.Source}-{normalized.DeliveryId}",
                    normalized.Source,
                    normalized.DeliveryId,
                    normalized.EventType,
                    normalized.Action,
                    normalized.Repository,
                    normalized.ReceivedAt,
                    "pending",
                    null,
                    normalized.RawPayload,
                    null);
                string temp = $"{file}.tmp";
                int suffix = 0;
                while (File.Exists(temp))
                {
                    temp = $"{file}.{++suffix}.tmp";
                }

                try
                {
                    using (FileStream stream = new(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        byte[] bytes = Encoding.UTF8.GetBytes(WriteReceipt(receipt));
                        stream.Write(bytes);
                        stream.Flush(flushToDisk: true);
                    }

                    File.Move(temp, file);
                    return true;
                }
                finally
                {
                    if (File.Exists(temp))
                    {
                        File.Delete(temp);
                    }
                }
            }
            catch (IOException) when (File.Exists(PathFor(normalized.Source, normalized.DeliveryId)))
            {
                return false;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return [GatewayErrors.InboxFailure(ex.Message)];
            }
        }
    }

    /// <summary>列出全部待处理回执，按文件修改时间升序。</summary>
    public ErrorOr<IReadOnlyList<EventReceipt>> Pending()
    {
        lock (_gate)
        {
            try
            {
                if (!System.IO.Directory.Exists(Directory))
                {
                    return Array.Empty<EventReceipt>();
                }

                List<EventReceipt> receipts = [];
                foreach (string file in System.IO.Directory
                    .EnumerateFiles(Directory, "*.json")
                    .OrderBy(File.GetLastWriteTimeUtc))
                {
                    try
                    {
                        EventReceipt? receipt = ReadReceipt(File.ReadAllText(file, Encoding.UTF8));
                        if (receipt is { Status: "pending" })
                        {
                            receipts.Add(receipt);
                        }
                    }
                    catch (Exception ex) when (IsReceiptFileFailure(ex))
                    {
                        // 单个回执损坏不应阻塞其余待处理回执。
                    }
                }

                return receipts;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return [GatewayErrors.InboxFailure(ex.Message)];
            }
        }
    }

    /// <summary>更新回执状态：processed、ignored 或 failed，附说明与可选任务号。</summary>
    public ErrorOr<Success> Update(string source, string deliveryId, string status, string? detail, string? taskId)
    {
        lock (_gate)
        {
            try
            {
                string file = PathFor(source, deliveryId);
                if (!File.Exists(file))
                {
                    return [GatewayErrors.InboxFailure($"没有找到投递 {deliveryId}。")];
                }

                EventReceipt? receipt = ReadReceipt(File.ReadAllText(file, Encoding.UTF8));
                if (receipt is null)
                {
                    return [GatewayErrors.InboxFailure($"投递 {deliveryId} 的回执无法读取。")];
                }

                EventReceipt updated = receipt with { Status = status, Detail = detail, TaskId = taskId };
                string temp = $"{file}.update.tmp";
                int suffix = 0;
                while (File.Exists(temp))
                {
                    temp = $"{file}.update.{++suffix}.tmp";
                }

                try
                {
                    using (FileStream stream = new(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        byte[] bytes = Encoding.UTF8.GetBytes(WriteReceipt(updated));
                        stream.Write(bytes);
                        stream.Flush(flushToDisk: true);
                    }

                    File.Move(temp, file, overwrite: true);
                }
                finally
                {
                    if (File.Exists(temp))
                    {
                        File.Delete(temp);
                    }
                }

                return Result.Success;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or FormatException)
            {
                return [GatewayErrors.InboxFailure(ex.Message)];
            }
        }
    }

    /// <summary>按来源与投递标识删除回执文件，供测试或运维清理。</summary>
    public bool Remove(string source, string deliveryId)
    {
        lock (_gate)
        {
            string file = PathFor(source, deliveryId);
            if (!File.Exists(file))
            {
                return false;
            }

            File.Delete(file);

            return true;
        }
    }

    private static bool IsReceiptFileFailure(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or JsonException or FormatException;

    private string PathFor(string source, string deliveryId) =>
        Path.Combine(Directory, $"{source}-{deliveryId}.json");

    private static string WriteReceipt(EventReceipt receipt)
    {
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("id", receipt.Id);
            writer.WriteString("source", receipt.Source);
            writer.WriteString("delivery", receipt.DeliveryId);
            writer.WriteString("event", receipt.EventType);
            WriteNullable(writer, "action", receipt.Action);
            WriteNullable(writer, "repository", receipt.Repository);
            writer.WriteString("receivedAt", receipt.ReceivedAt);
            writer.WriteString("status", receipt.Status);
            WriteNullable(writer, "detail", receipt.Detail);
            writer.WriteString("raw", receipt.RawPayload);
            WriteNullable(writer, "task", receipt.TaskId);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static EventReceipt? ReadReceipt(string text)
    {
        using JsonDocument document = JsonDocument.Parse(text);
        JsonElement root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        string? id = String(root, "id");
        string? source = String(root, "source");
        string? delivery = String(root, "delivery");
        string? eventType = String(root, "event");
        string? receivedAt = String(root, "receivedAt");
        string? status = String(root, "status");
        string? raw = String(root, "raw");
        if (id is null || source is null || delivery is null || eventType is null
            || receivedAt is null || status is null || raw is null)
        {
            return null;
        }

        return new EventReceipt(
            id,
            source,
            delivery,
            eventType,
            String(root, "action"),
            String(root, "repository"),
            DateTimeOffset.Parse(receivedAt, System.Globalization.CultureInfo.InvariantCulture),
            status,
            String(root, "detail"),
            raw,
            String(root, "task"));
    }

    private static string? String(JsonElement element, string property) =>
        element.TryGetProperty(property, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static void WriteNullable(Utf8JsonWriter writer, string property, string? value)
    {
        if (value is null)
        {
            writer.WriteNull(property);
        }
        else
        {
            writer.WriteString(property, value);
        }
    }
}

/// <summary>收件箱中的事件回执：来源、投递、归一化字段、原始载荷与处理状态。</summary>
internal sealed record EventReceipt(
    string Id,
    string Source,
    string DeliveryId,
    string EventType,
    string? Action,
    string? Repository,
    DateTimeOffset ReceivedAt,
    string Status,
    string? Detail,
    string RawPayload,
    string? TaskId);
