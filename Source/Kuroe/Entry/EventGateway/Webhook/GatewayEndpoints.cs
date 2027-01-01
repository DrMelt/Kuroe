using System.Text;
using System.Text.Json;
using ErrorOr;

using Kuroe.EventGateway.Configuration;
using Kuroe.EventGateway.Errors;
using Kuroe.EventGateway.Hosting;
using Kuroe.EventGateway.Inbox;
using Kuroe.EventGateway.Processing;
namespace Kuroe.EventGateway.Webhook;

/// <summary>事件入口的路由：直接接收 GitHub、GitLab、Forgejo 与 Gitea Webhook 外部载荷并写入收件箱，不经传输层；响应不等待任务提交。</summary>
internal static class GatewayEndpoints
{
    /// <summary>请求体大小上限，覆盖各平台的载荷上限。</summary>
    public const int MaxPayloadBytes = 25 * 1024 * 1024;

    /// <summary>挂上事件入口路由与请求异常处理。</summary>
    public static void Configure(
        WebApplication app,
        GatewayConfig config,
        EventInbox inbox,
        EventWorker worker,
        TimeProvider time)
    {
        app.Use(async (context, next) =>
        {
            try
            {
                await next(context);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                GatewayLog.RequestFailed(app.Logger, exception);
                await WriteErrors(context, [GatewayErrors.Internal()]);
            }
        });

        Func<string, string?> readEnvironment = app.Services.GetRequiredService<Func<string, string?>>();
        foreach (string source in new[] { "github", "gitlab", "forgejo", "gitea" })
        {
            string captured = source;
            app.MapPost($"/api/hooks/{captured}", context => HandleAsync(
                context,
                captured,
                config,
                inbox,
                worker,
                time,
                readEnvironment));
        }
    }

    private static async Task HandleAsync(
        HttpContext context,
        string source,
        GatewayConfig config,
        EventInbox inbox,
        EventWorker worker,
        TimeProvider time,
        Func<string, string?> readEnvironment)
    {
        SourceConfig? configured = config.FindSource(source);
        if (configured is null)
        {
            await WriteErrors(context, [GatewayErrors.SourceUnknown(source)]);

            return;
        }

        string? secret = readEnvironment(configured.SecretEnvironment);
        if (string.IsNullOrEmpty(secret))
        {
            await WriteErrors(context, [GatewayErrors.SecretMissing(source, configured.SecretEnvironment)]);

            return;
        }

        ErrorOr<byte[]> body = await ReadBodyAsync(context);
        if (body.IsError)
        {
            await WriteErrors(context, body.ErrorsOrEmptyList);

            return;
        }

        ErrorOr<Success> verified = Verify(source, secret, body.Value, name => Header(context, name));
        if (verified.IsError)
        {
            await WriteErrors(context, verified.ErrorsOrEmptyList);

            return;
        }

        string deliveryHeader = DeliveryHeader(source);
        string? delivery = Header(context, deliveryHeader);
        if (string.IsNullOrWhiteSpace(delivery))
        {
            await WriteErrors(context, [GatewayErrors.HeaderMissing(deliveryHeader)]);

            return;
        }

        if (!IsSafeDeliveryId(delivery))
        {
            await WriteErrors(context, [GatewayErrors.DeliveryInvalid("投递标识只能包含字母、数字与连字符、下划线与点。")]);

            return;
        }

        string eventHeader = EventHeader(source);
        string? eventName = Header(context, eventHeader);
        if (string.IsNullOrWhiteSpace(eventName) || eventName.Length > 128)
        {
            await WriteErrors(context, [GatewayErrors.HeaderMissing(eventHeader)]);

            return;
        }

        string raw = Encoding.UTF8.GetString(body.Value);
        if (!WebhookPayload.TryNormalize(
            source,
            delivery,
            eventName,
            raw,
            time.GetUtcNow(),
            out NormalizedEvent normalized))
        {
            await WriteErrors(context, [GatewayErrors.PayloadInvalid()]);

            return;
        }

        if (source == "github" && string.Equals(eventName, "ping", StringComparison.OrdinalIgnoreCase))
        {
            context.Response.StatusCode = StatusCodes.Status202Accepted;

            return;
        }

        ErrorOr<bool> added = inbox.Add(normalized);
        if (added.IsError)
        {
            await WriteErrors(context, added.ErrorsOrEmptyList);

            return;
        }

        context.Response.StatusCode = StatusCodes.Status202Accepted;
        if (added.Value)
        {
            worker.Signal();
        }
    }

    private static string? Header(HttpContext context, string name) =>
        context.Request.Headers[name].FirstOrDefault();

    private static ErrorOr<Success> Verify(
        string source,
        string secret,
        byte[] body,
        Func<string, string?> header) => source switch
        {
            "github" => WebhookVerifier.GitHub(secret, body, header),
            "gitlab" => WebhookVerifier.GitLab(secret, header),
            "forgejo" => WebhookVerifier.Forgejo(secret, body, header),
            "gitea" => WebhookVerifier.Gitea(secret, body, header),
            _ => throw new InvalidOperationException($"不支持的来源 {source}。"),
        };

    private static string DeliveryHeader(string source) => source switch
    {
        "github" => "X-GitHub-Delivery",
        "gitlab" => "X-Gitlab-Event-UUID",
        "forgejo" => "X-Forgejo-Delivery",
        "gitea" => "X-Gitea-Delivery",
        _ => throw new InvalidOperationException($"不支持的来源 {source}。"),
    };

    private static string EventHeader(string source) => source switch
    {
        "github" => "X-GitHub-Event",
        "gitlab" => "X-Gitlab-Event",
        "forgejo" => "X-Forgejo-Event",
        "gitea" => "X-Gitea-Event",
        _ => throw new InvalidOperationException($"不支持的来源 {source}。"),
    };

    private static async Task<ErrorOr<byte[]>> ReadBodyAsync(HttpContext context)
    {
        if (context.Request.ContentLength is > MaxPayloadBytes)
        {
            return [GatewayErrors.PayloadTooLarge(MaxPayloadBytes)];
        }

        using MemoryStream buffer = new();
        byte[] chunk = new byte[16 * 1024];
        while (true)
        {
            int read = await context.Request.Body.ReadAsync(chunk, context.RequestAborted);
            if (read == 0)
            {
                break;
            }

            buffer.Write(chunk, 0, read);
            if (buffer.Length > MaxPayloadBytes)
            {
                return [GatewayErrors.PayloadTooLarge(MaxPayloadBytes)];
            }
        }

        return buffer.ToArray();
    }

    private static bool IsSafeDeliveryId(string id) =>
        id.Length is > 0 and <= 128
        && id.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.');

    private static async Task WriteErrors(HttpContext context, IReadOnlyList<Error> errors)
    {
        if (context.Response.HasStarted)
        {
            return;
        }

        context.Response.StatusCode = StatusOf(errors);
        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.WriteAsync(WriteErrorBody(errors), context.RequestAborted);
    }

    private static int StatusOf(IReadOnlyList<Error> errors) => errors.Max(StatusOf);

    private static int StatusOf(Error error) => error.Type switch
    {
        ErrorType.Validation => StatusCodes.Status400BadRequest,
        ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorType.Forbidden => StatusCodes.Status403Forbidden,
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Conflict => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status500InternalServerError,
    };

    private static string WriteErrorBody(IReadOnlyList<Error> errors)
    {
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream))
        {
            writer.WriteStartObject();
            writer.WriteStartArray("errors");
            foreach (Error error in errors)
            {
                writer.WriteStartObject();
                writer.WriteString("code", error.Code);
                writer.WriteString("description", error.Description);
                writer.WriteString("type", error.Type.ToString());
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
