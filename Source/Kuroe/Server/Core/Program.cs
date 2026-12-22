using System.Text.Json;
using System.Threading.Channels;
using ErrorOr;
using Kuroe.Application;
using Kuroe.Application.Contract;
using Kuroe.Server;

string workingDirectory = args.FirstOrDefault(argument => !argument.StartsWith("--", StringComparison.Ordinal))
    ?? Directory.GetCurrentDirectory();
string sourceDirectory = Path.Combine(AppContext.BaseDirectory, "source");
string url = Environment.GetEnvironmentVariable("KUROE_SERVER_URL") ?? "http://127.0.0.1:5180";
WebApplicationBuilder builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
{
    Args = [$"--urls={url}"],
});
WebApplication app = builder.Build();
app.Use(async (context, next) =>
{
    try
    {
        await next(context);
    }
    catch (RequestException exception)
    {
        await WriteErrors(context, StatusCodes.Status400BadRequest, exception.Errors);
    }
});

KuroeSessionStartup startup = KuroeSessionHost.Start(
    KuroeWorkspaces.At(workingDirectory),
    sourceDirectory,
    new ApplicationAssemblyOptions());
if (startup is KuroeSessionStartup.Rejected rejected)
{
    foreach (Error error in rejected.Warnings.Concat(rejected.Errors))
    {
        Console.Error.WriteLine(error.Description);
    }

    return 1;
}

KuroeSessionStartup.Started started = (KuroeSessionStartup.Started)startup;
IKuroeSession session = started.Session;
session.Restore();

Get("/api/summary", async context =>
    await WriteJson(context, JsonText.Summary(session.Summary)));
Get("/api/tasks", async context =>
    await WriteJson(context, JsonText.TaskList(session.Tasks.Snapshots())));
Get("/api/tasks/live", async context =>
    await WriteJson(context, JsonText.ExecutionList(session.Tasks.LiveExecutions())));
Get("/api/tasks/{id}", async context =>
{
    if (!TaskId.TryParse(Route(context, "id"), out TaskId taskId))
    {
        await WriteErrors(context, StatusCodes.Status400BadRequest, [Error.Validation(FlowErrorCodes.TaskNotFound, "任务号不存在。")]);

        return;
    }

    ErrorOr<TaskSnapshot> found = session.Tasks.Find(taskId);
    if (found.IsError)
    {
        await WriteErrors(context, StatusCodes.Status404NotFound, found.ErrorsOrEmptyList);

        return;
    }

    await WriteJson(context, JsonText.Task(found.Value));
});
Get("/api/tasks/{id}/executions", async context =>
{
    if (!TaskId.TryParse(Route(context, "id"), out TaskId taskId))
    {
        await WriteErrors(context, StatusCodes.Status400BadRequest, [Error.Validation(FlowErrorCodes.TaskNotFound, "任务号不存在。")]);

        return;
    }

    ErrorOr<TaskSnapshot> found = session.Tasks.Find(taskId);
    if (found.IsError)
    {
        await WriteErrors(context, StatusCodes.Status404NotFound, found.ErrorsOrEmptyList);

        return;
    }

    await WriteJson(context, JsonText.ExecutionList(found.Value.Executions));
});
Get("/api/executions/{id:int}", async context =>
{
    if (!int.TryParse(Route(context, "id"), out int id))
    {
        await WriteErrors(context, StatusCodes.Status400BadRequest, [Error.Validation(FlowErrorCodes.ExecutionNotFound, "执行号不存在。")]);

        return;
    }

    ErrorOr<ExecutionSnapshot> found = session.Tasks.FindExecution(new ExecutionId(id));
    if (found.IsError)
    {
        await WriteErrors(context, StatusCodes.Status404NotFound, found.ErrorsOrEmptyList);

        return;
    }

    await WriteJson(context, JsonText.ExecutionList([found.Value]));
});
Post("/api/tasks", async context =>
{
    using JsonDocument body = await ReadBody(context);
    string flowName = StringOf(body.RootElement, "flow");
    string implementation = StringOf(body.RootElement, "implementation");
    FlowTemplateView? flow = session.Flows.All().FirstOrDefault(candidate =>
        string.Equals(candidate.Name, flowName, StringComparison.Ordinal)
        && (implementation.Length == 0
            || string.Equals(candidate.Implementation.Value, implementation, StringComparison.Ordinal)));
    if (flow is null)
    {
        await WriteErrors(context, StatusCodes.Status400BadRequest, [Error.Validation(FlowErrorCodes.FlowNotFound, $"流程 {flowName} 不存在。")]);

        return;
    }

    List<StartInput> inputs = [];
    if (body.RootElement.TryGetProperty("inputs", out JsonElement inputValues)
        && inputValues.ValueKind == JsonValueKind.Object)
    {
        foreach (JsonProperty property in inputValues.EnumerateObject())
        {
            inputs.Add(new StartInput(new PortName(property.Name), property.Value.GetString() ?? string.Empty));
        }
    }

    ErrorOr<TaskSnapshot> submitted = session.Actions.Submit(flow, new StartInputs(inputs));
    if (submitted.IsError)
    {
        await WriteErrors(context, StatusCodes.Status400BadRequest, submitted.ErrorsOrEmptyList);

        return;
    }

    await WriteJson(context, JsonText.Task(submitted.Value));
});
Post("/api/tasks/{id}/pause", async context =>
    await WriteSuccess(context, session.Actions.Pause(new TaskId(Route(context, "id")))));
Post("/api/tasks/{id}/resume", async context =>
    await WriteSuccess(context, session.Actions.ResumeTask(new TaskId(Route(context, "id")))));
Post("/api/tasks/{id}/stop", async context =>
    await WriteSuccess(context, session.Actions.StopTask(new TaskId(Route(context, "id")))));
Post("/api/tasks/{id}/rename", async context =>
{
    using JsonDocument body = await ReadBody(context);

    await WriteSuccess(context, session.Actions.Rename(new TaskId(Route(context, "id")), StringOf(body.RootElement, "title")));
});
Post("/api/tasks/clear", async context =>
{
    ErrorOr<IReadOnlyList<TaskId>> cleared = session.Actions.ClearSettled();
    if (cleared.IsError)
    {
        await WriteErrors(context, StatusCodes.Status400BadRequest, cleared.ErrorsOrEmptyList);

        return;
    }

    await WriteJson(context, JsonText.Cleared(cleared.Value));
});
Post("/api/executions/{id:int}/stop", async context =>
{
    _ = int.TryParse(Route(context, "id"), out int id);
    await WriteSuccess(context, session.Actions.StopExecution(new ExecutionId(id)));
});
Post("/api/tasks/{id}/answer", async context =>
{
    using JsonDocument body = await ReadBody(context);

    await WriteErrors(context, StatusCodes.Status400BadRequest, session.Delivery.Answer(
        new TaskId(Route(context, "id")),
        StringOf(body.RootElement, "node"),
        StringOf(body.RootElement, "answer")));
});
Post("/api/tasks/{id}/approve", async context =>
    await WriteErrors(context, StatusCodes.Status400BadRequest, session.Delivery.Approve(new TaskId(Route(context, "id")))));
Get("/api/flows", async context =>
    await WriteJson(context, JsonText.Flows(session.Flows.All())));
Post("/api/flows/reload", async context =>
    await WriteSuccess(context, session.Library.Reload()));
Post("/api/flows/import", async context =>
{
    using JsonDocument body = await ReadBody(context);
    ErrorOr<FlowImportView> imported = session.Library.Import(StringOf(body.RootElement, "source"));
    if (imported.IsError)
    {
        await WriteErrors(context, StatusCodes.Status400BadRequest, imported.ErrorsOrEmptyList);

        return;
    }

    await WriteJson(context, JsonText.Imported(imported.Value));
});
Get("/api/sessions", async context =>
    await WriteJson(context, JsonText.Sessions(session.Assistant.All())));
Post("/api/sessions", async context =>
{
    ErrorOr<SessionView> created = session.Assistant.Create();
    if (created.IsError)
    {
        await WriteErrors(context, StatusCodes.Status400BadRequest, created.ErrorsOrEmptyList);

        return;
    }

    await WriteJson(context, JsonText.Session(created.Value));
});
Get("/api/sessions/active", async context =>
{
    if (session.Assistant.Active is not { } active)
    {
        context.Response.StatusCode = StatusCodes.Status204NoContent;

        return;
    }

    await WriteJson(context, JsonText.Session(active));
});
Post("/api/sessions/{id}/select", async context =>
    await WriteSuccess(context, session.Assistant.SwitchSession(new TaskId(Route(context, "id")))));
Post("/api/sessions/{id}/mode", async context =>
{
    using JsonDocument body = await ReadBody(context);

    await WriteSuccess(context, session.Assistant.ChangeMode(new TaskId(Route(context, "id")), StringOf(body.RootElement, "mode")));
});
Post("/api/sessions/{id}/rename", async context =>
{
    using JsonDocument body = await ReadBody(context);

    await WriteSuccess(context, session.Assistant.Rename(new TaskId(Route(context, "id")), StringOf(body.RootElement, "title")));
});
Get("/api/sessions/{id}/history", async context =>
{
    ErrorOr<DialogueHistoryView> history = await session.Assistant.HistoryAsync(new TaskId(Route(context, "id")));
    if (history.IsError)
    {
        await WriteErrors(context, StatusCodes.Status404NotFound, history.ErrorsOrEmptyList);

        return;
    }

    await WriteJson(context, JsonText.History(history.Value));
});
Post("/api/sessions/{id}/send", async context =>
{
    using JsonDocument body = await ReadBody(context);
    ErrorOr<Success> sent = await session.Assistant.Send(new TaskId(Route(context, "id")), StringOf(body.RootElement, "input"));

    await WriteSuccess(context, sent);
});
Delete("/api/sessions/{id}", async context =>
    await WriteSuccess(context, await session.Assistant.DeleteAsync(new TaskId(Route(context, "id")))));
Get("/api/catalog", async context =>
    await WriteJson(context, JsonText.Catalog(session.Catalog.Read())));
Post("/api/catalog/providers", async context =>
{
    using JsonDocument body = await ReadBody(context);
    JsonElement root = body.RootElement;

    await WriteSuccess(context, session.Catalog.AddProvider(
        StringOf(root, "name"),
        StringOf(root, "endpoint"),
        StringOf(root, "credential")));
});
Post("/api/catalog/models", async context =>
{
    using JsonDocument body = await ReadBody(context);
    JsonElement root = body.RootElement;

    await WriteSuccess(context, session.Catalog.AddModel(
        StringOf(root, "model"),
        StringOf(root, "provider"),
        StringOf(root, "providerModel")));
});
Post("/api/catalog/models/{model}/select", async context =>
{
    ErrorOr<ModelSelectionView> selected = session.Catalog.SelectModel(Route(context, "model"));
    if (selected.IsError)
    {
        await WriteErrors(context, StatusCodes.Status400BadRequest, selected.ErrorsOrEmptyList);

        return;
    }

    await WriteJson(context, JsonText.Selection(selected.Value));
});
Get("/api/settings", async context =>
    await WriteJson(context, JsonText.Settings(session.Settings.UserLayerFile, session.Settings.Sections())));
Put("/api/settings", async context =>
{
    using JsonDocument body = await ReadBody(context);
    JsonElement root = body.RootElement;
    ErrorOr<ChangeEffectView> changed = session.Settings.Change(StringOf(root, "path"), StringOf(root, "value"));
    if (changed.IsError)
    {
        await WriteErrors(context, StatusCodes.Status400BadRequest, changed.ErrorsOrEmptyList);

        return;
    }

    await WriteJson(context, JsonText.Effect(changed.Value));
});
Get("/api/tools", async context =>
    await WriteJson(context, JsonText.Tools(session.Tools.All())));
Post("/api/restore", async context =>
    await WriteJson(context, JsonText.Restore(session.Restore())));
Map("/api/events", async context =>
{
    context.Response.ContentType = "text/event-stream; charset=utf-8";
    CancellationToken cancellationToken = context.RequestAborted;
    Channel<(string Name, string Json)> events = Channel.CreateUnbounded<(string Name, string Json)>();
    void Notice(ExecutionNotice value) => events.Writer.TryWrite(("notice", JsonText.Notice(value)));
    void Changed(TaskId value) => events.Writer.TryWrite(("task", JsonText.TaskIdEvent(value)));
    void Turn(DialogueTurnArrival value) => events.Writer.TryWrite(("turn", JsonText.TurnEvent(value)));
    void Stream(DialogueStreamUpdate value) => events.Writer.TryWrite(("stream", JsonText.StreamEvent(value)));
    session.Notified += Notice;
    session.TaskChanged += Changed;
    session.TurnCompleted += Turn;
    session.StreamChanged += Stream;
    try
    {
        await WriteEventAsync(context.Response, "ready", "{}", cancellationToken);
        await foreach ((string name, string json) in events.Reader.ReadAllAsync(cancellationToken))
        {
            await WriteEventAsync(context.Response, name, json, cancellationToken);
        }
    }
    catch (OperationCanceledException)
    {
    }
    catch (IOException)
    {
    }
    finally
    {
        session.Notified -= Notice;
        session.TaskChanged -= Changed;
        session.TurnCompleted -= Turn;
        session.StreamChanged -= Stream;
        events.Writer.TryComplete();
    }
});

try
{
    await app.RunAsync();
}
finally
{
    await session.DisposeAsync();
}

return 0;

void Get(string pattern, RequestDelegate handler) => app.MapGet(pattern, handler);

void Post(string pattern, RequestDelegate handler) => app.MapPost(pattern, handler);

void Put(string pattern, RequestDelegate handler) => app.MapPut(pattern, handler);

void Delete(string pattern, RequestDelegate handler) => app.MapDelete(pattern, handler);

void Map(string pattern, RequestDelegate handler) => app.Map(pattern, handler);

static string Route(HttpContext context, string name) =>
    context.Request.RouteValues.TryGetValue(name, out object? value) ? value?.ToString() ?? string.Empty : string.Empty;

static string StringOf(JsonElement element, string name)
{
    if (element.ValueKind != JsonValueKind.Object)
    {
        throw new RequestException([Error.Validation(FlowErrorCodes.RequestInvalid, "请求体必须是 JSON 对象。")]);
    }

    return element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
        ? value.GetString() ?? string.Empty
        : string.Empty;
}

static async Task<JsonDocument> ReadBody(HttpContext context)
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
                throw new RequestException([Error.Validation(FlowErrorCodes.RequestInvalid, "请求体必须是 JSON 对象。")]);
            }
        }

        return document;
    }
    catch (JsonException exception)
    {
        throw new RequestException([Error.Validation(FlowErrorCodes.RequestInvalid, $"请求体不是合法 JSON：{exception.Message}")]);
    }
}

static async Task WriteJson(HttpContext context, string json)
{
    context.Response.ContentType = "application/json; charset=utf-8";
    await context.Response.WriteAsync(json, context.RequestAborted);
}

static async Task WriteErrors(HttpContext context, int status, IReadOnlyList<Error> errors)
{
    if (errors.Count == 0)
    {
        context.Response.StatusCode = StatusCodes.Status204NoContent;

        return;
    }

    context.Response.StatusCode = status;
    await WriteJson(context, JsonText.Error(errors));
}

static async Task WriteSuccess(HttpContext context, ErrorOr<Success> outcome)
{
    if (outcome.IsError)
    {
        await WriteErrors(context, StatusCodes.Status400BadRequest, outcome.ErrorsOrEmptyList);

        return;
    }

    context.Response.StatusCode = StatusCodes.Status204NoContent;
}

static async Task WriteEventAsync(HttpResponse response, string name, string json, CancellationToken cancellationToken)
{
    await response.WriteAsync($"event: {name}\ndata: {json}\n\n", cancellationToken);
    await response.Body.FlushAsync(cancellationToken);
}


/// <summary>请求内容不合法，由中间件折算为 400。</summary>
internal sealed class RequestException(IReadOnlyList<Error> errors) : Exception
{
    /// <summary>错误列表。</summary>
    public IReadOnlyList<Error> Errors { get; } = errors;
}
