using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Features;
using ErrorOr;
using Kuroe.Application.Model;
using Kuroe.Transport.Http.Protocol;

namespace Kuroe.Transport.Http.Server;

/// <summary>请求解析与响应写出的公共规则：路由参数、请求体字段、错误体与 HTTP 状态码折算。</summary>
internal static class ServerHttp
{
    /// <summary>解析任务号路由参数，格式不合法时返回错误。</summary>
    public static ErrorOr<TaskId> TaskOf(string text) =>
        TaskId.TryParse(text, out TaskId id) ? id : ServerErrors.InvalidTaskId();

    /// <summary>解析执行号路由参数，必须是正整数。</summary>
    public static ErrorOr<ExecutionId> ExecutionOf(string text) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int value) && value > 0
            ? new ExecutionId(value)
            : ServerErrors.InvalidExecutionId();

    /// <summary>还原本段路由名称：按请求路径解码一次，保留名称里的斜杠与百分号；路径缺段时退回绑定值。</summary>
    public static string RouteName(HttpContext context, string value, int fromEnd)
    {
        string target = context.Features.Get<IHttpRequestFeature>()?.RawTarget ?? string.Empty;
        if (string.IsNullOrEmpty(target))
        {
            target = context.Request.Path.ToUriComponent();
        }

        int query = target.IndexOf('?', StringComparison.Ordinal);
        if (query >= 0)
        {
            target = target[..query];
        }

        string[] segments = target.Split('/', StringSplitOptions.RemoveEmptyEntries);

        return segments.Length >= fromEnd ? Uri.UnescapeDataString(segments[^fromEnd]) : value;
    }

    /// <summary>取必填查询参数，缺失或空白时抛出请求错误。</summary>
    public static string RequiredQuery(HttpContext context, string name)
    {
        string value = context.Request.Query[name].ToString();

        return string.IsNullOrWhiteSpace(value)
            ? throw new RequestException([ServerErrors.MissingQuery(name)])
            : value;
    }

    /// <summary>读取 JSON 对象请求体，不是合法 JSON 或不是对象时抛出请求错误。</summary>
    public static async Task<JsonDocument> ReadBody(HttpContext context)
    {
        try
        {
            JsonDocument document = await JsonDocument.ParseAsync(
                context.Request.Body,
                cancellationToken: context.RequestAborted);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                using (document)
                {
                    throw new RequestException([ServerErrors.BodyNotObject()]);
                }
            }

            return document;
        }
        catch (JsonException)
        {
            throw new RequestException([ServerErrors.InvalidRequest("请求体不是合法 JSON。")]);
        }
        catch (IOException)
        {
            throw new RequestException([ServerErrors.InvalidRequest("请求体无法读取。")]);
        }
    }

    /// <summary>取必填字符串字段，缺失或不是字符串时抛出请求错误。</summary>
    public static string RequiredString(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : throw new RequestException([ServerErrors.MissingField(name)]);

    /// <summary>取可选字符串字段，缺失或为 null 时为空串，不是字符串时抛出请求错误。</summary>
    public static string OptionalString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out JsonElement value) || value.ValueKind == JsonValueKind.Null)
        {
            return string.Empty;
        }

        return value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : throw new RequestException([ServerErrors.InvalidField(name)]);
    }

    /// <summary>读取开始输入：缺失或 null 时为空，值必须是字符串。</summary>
    public static StartInputs ReadStartInputs(JsonElement element)
    {
        if (!element.TryGetProperty("inputs", out JsonElement inputs) || inputs.ValueKind == JsonValueKind.Null)
        {
            return new StartInputs([]);
        }

        if (inputs.ValueKind != JsonValueKind.Object)
        {
            throw new RequestException([ServerErrors.InvalidStartInputs()]);
        }

        List<StartInput> values = [];
        foreach (JsonProperty property in inputs.EnumerateObject())
        {
            if (property.Value.ValueKind != JsonValueKind.String)
            {
                throw new RequestException([ServerErrors.InvalidStartInput(property.Name)]);
            }

            values.Add(new StartInput(new PortName(property.Name), property.Value.GetString() ?? string.Empty));
        }

        return new StartInputs(values);
    }

    /// <summary>写出 JSON 响应。</summary>
    public static async Task WriteJson(HttpContext context, string json)
    {
        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.WriteAsync(json, context.RequestAborted);
    }

    /// <summary>按错误种类折算状态码并写出错误体；没有错误时返回 204。</summary>
    public static async Task WriteErrors(HttpContext context, IReadOnlyList<Error> errors)
    {
        if (context.Response.HasStarted)
        {
            return;
        }

        if (errors.Count == 0)
        {
            context.Response.StatusCode = StatusCodes.Status204NoContent;

            return;
        }

        context.Response.StatusCode = StatusOf(errors);
        await WriteJson(context, TransportJson.Error(errors));
    }

    /// <summary>成功时返回 204，失败时按错误种类写出错误体。</summary>
    public static async Task WriteSuccess(HttpContext context, ErrorOr<Success> outcome)
    {
        if (outcome.IsError)
        {
            await WriteErrors(context, outcome.ErrorsOrEmptyList);

            return;
        }

        context.Response.StatusCode = StatusCodes.Status204NoContent;
    }

    /// <summary>错误列表折算状态码：取其中最高的状态码，参数不合法 400、未找到 404、状态冲突 409、失败与未预期错误 500。</summary>
    private static int StatusOf(IReadOnlyList<Error> errors) => errors.Max(StatusOf);

    /// <summary>单个错误种类到 HTTP 状态码的折算。</summary>
    private static int StatusOf(Error error) => error.Type switch
    {
        ErrorType.Validation => StatusCodes.Status400BadRequest,
        ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorType.Forbidden => StatusCodes.Status403Forbidden,
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Conflict => StatusCodes.Status409Conflict,
        ErrorType.Failure => StatusCodes.Status500InternalServerError,
        ErrorType.Unexpected => StatusCodes.Status500InternalServerError,
        _ => StatusCodes.Status500InternalServerError,
    };
}

/// <summary>请求内容不合法，由中间件按错误体写出。</summary>
internal sealed class RequestException(IReadOnlyList<Error> errors) : Exception
{
    /// <summary>错误列表。</summary>
    public IReadOnlyList<Error> Errors { get; } = errors;
}
