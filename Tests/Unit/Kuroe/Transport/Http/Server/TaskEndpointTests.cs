using System.Net;
using System.Text;
using System.Text.Json;
using ErrorOr;
using Kuroe.Application.Contract;
using Kuroe.Application.Model;
using Xunit;

namespace Kuroe.Transport.Http.Server.Tests;

/// <summary>任务与执行路由：查询、提交、动作、等待交付与错误状态码折算。</summary>
public sealed class TaskEndpointTests
{
    [Fact(DisplayName = "摘要与任务列表写出概要字段")]
    public async Task SummaryAndTaskListWriteTheirViews()
    {
        StubSession session = Session();
        session.Tasks = new StubTaskReader();
        ((StubTaskReader)session.Tasks).TaskSummaries.Add(ServerSnapshots.Summary());
        await using ServerHarness server = await ServerHarness.StartAsync(session);

        using JsonDocument summary = await GetJson(server, "/api/summary");
        Assert.Equal("示例模型", summary.RootElement.GetProperty("model").GetString());
        Assert.Equal(1, summary.RootElement.GetProperty("providers").GetInt32());
        Assert.Equal(2, summary.RootElement.GetProperty("models").GetInt32());

        using JsonDocument tasks = await GetJson(server, "/api/tasks");
        JsonElement task = tasks.RootElement[0];
        Assert.Equal(new TaskId(1).Value, task.GetProperty("id").GetString());
        Assert.Equal("示例任务", task.GetProperty("title").GetString());
        Assert.Equal("默认", task.GetProperty("flow").GetString());
        Assert.Equal("Running", task.GetProperty("state").GetString());
        Assert.Equal(0, task.GetProperty("pending").GetInt32());
        Assert.False(task.TryGetProperty("executions", out _));
    }

    [Fact(DisplayName = "任务详情与执行列表按任务号查询")]
    public async Task TaskDetailAndExecutionsAreQueriedById()
    {
        StubSession session = Session();
        StubTaskReader tasks = new();
        tasks.Tasks.Add(ServerSnapshots.Task());
        session.Tasks = tasks;
        await using ServerHarness server = await ServerHarness.StartAsync(session);

        using JsonDocument detail = await GetJson(server, $"/api/tasks/{new TaskId(1).Value}");
        Assert.Equal("示例任务", detail.RootElement.GetProperty("title").GetString());
        Assert.Equal("节点甲", detail.RootElement.GetProperty("pendingSteps")[0].GetProperty("path").GetString());
        Assert.Equal(7, detail.RootElement.GetProperty("executions")[0].GetProperty("id").GetInt32());

        using JsonDocument executions = await GetJson(server, $"/api/tasks/{new TaskId(1).Value}/executions");
        Assert.Equal(7, executions.RootElement[0].GetProperty("id").GetInt32());
    }

    [Fact(DisplayName = "任务号格式不合法返回 400，找不到返回 404")]
    public async Task TaskIdValidationAndNotFoundUseDistinctStatuses()
    {
        StubSession session = Session();
        session.Tasks = new StubTaskReader();
        await using ServerHarness server = await ServerHarness.StartAsync(session);

        HttpResponseMessage invalid = await server.GetAsync("/api/tasks/不是任务号");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(FlowErrorCodes.TaskNotFound, await ErrorCode(invalid));

        HttpResponseMessage missing = await server.GetAsync($"/api/tasks/{new TaskId(2).Value}");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(FlowErrorCodes.TaskNotFound, await ErrorCode(missing));
    }

    [Fact(DisplayName = "执行号必须为正整数，格式不合法返回 400，找不到返回 404")]
    public async Task ExecutionIdValidationAndNotFound()
    {
        StubSession session = Session();
        session.Tasks = new StubTaskReader();
        await using ServerHarness server = await ServerHarness.StartAsync(session);

        foreach (string malformed in new[] { "0", "-1", "不是执行号", "999999999999999999999" })
        {
            HttpResponseMessage invalid = await server.GetAsync($"/api/executions/{malformed}");
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
            Assert.Equal(FlowErrorCodes.ExecutionNotFound, await ErrorCode(invalid));

            HttpResponseMessage invalidStop = await server.PostAsync($"/api/executions/{malformed}/stop", Json("{}"));
            Assert.Equal(HttpStatusCode.BadRequest, invalidStop.StatusCode);
            Assert.Equal(FlowErrorCodes.ExecutionNotFound, await ErrorCode(invalidStop));
        }

        HttpResponseMessage missing = await server.GetAsync("/api/executions/7");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(FlowErrorCodes.ExecutionNotFound, await ErrorCode(missing));
    }

    [Fact(DisplayName = "未预期异常返回固定内部错误且不泄露异常说明")]
    public async Task UnexpectedExceptionReturnsFixedInternalError()
    {
        StubSession session = Session();
        session.Tasks = new FailingTaskReader("秘密的内部异常");
        await using ServerHarness server = await ServerHarness.StartAsync(session);

        HttpResponseMessage response = await server.GetAsync("/api/tasks");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        string text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.DoesNotContain("秘密的内部异常", text, StringComparison.Ordinal);
        using JsonDocument document = JsonDocument.Parse(text);
        JsonElement error = Assert.Single(document.RootElement.GetProperty("errors").EnumerateArray());
        Assert.Equal(ServerErrorCodes.Internal, error.GetProperty("code").GetString());
        Assert.Equal("请求处理失败。", error.GetProperty("description").GetString());
    }

    [Fact(DisplayName = "多个错误按最高的状态码折算")]
    public async Task MixedErrorsUseTheHighestStatus()
    {
        StubSession session = Session();
        StubTaskActions actions = new();
        actions.Results.Enqueue(
        [
            Error.Validation(FlowErrorCodes.TaskInput, "参数不合法。"),
            Error.Conflict(FlowErrorCodes.TaskAlreadyPaused, "任务已暂停。"),
        ]);
        session.Actions = actions;
        await using ServerHarness server = await ServerHarness.StartAsync(session);

        HttpResponseMessage response = await server.PostAsync(
            $"/api/tasks/{new TaskId(1).Value}/pause",
            Json("{}"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using JsonDocument document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(2, document.RootElement.GetProperty("errors").GetArrayLength());
    }

    [Fact(DisplayName = "提交任务按流程名与实现查模板，并把开始输入转给端口")]
    public async Task SubmitResolvesTheFlowTemplateAndPassesInputs()
    {
        StubSession session = Session();
        StubTaskActions actions = new();
        session.Actions = actions;
        session.Flows = new StubFlowTemplates(ServerSnapshots.Template("默认"));
        await using ServerHarness server = await ServerHarness.StartAsync(session);

        HttpResponseMessage response = await server.PostAsync(
            "/api/tasks",
            Json("""{"flow":"默认","implementation":"graph","inputs":{"目标":"做点事"}}"""));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(["submit"], actions.Calls);
        Assert.Equal("graph", actions.SubmittedFlow?.Implementation.Value);
        StartInput input = Assert.Single(actions.SubmittedInputs?.Values ?? []);
        Assert.Equal("目标", input.Port.Value);
        Assert.Equal("做点事", input.Text);
    }

    [Fact(DisplayName = "提交任务的流程不存在返回 400")]
    public async Task SubmitUnknownFlowReturnsValidation()
    {
        StubSession session = Session();
        await using ServerHarness server = await ServerHarness.StartAsync(session);

        HttpResponseMessage response = await server.PostAsync("/api/tasks", Json("""{"flow":"没有"}"""));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(FlowErrorCodes.FlowNotFound, await ErrorCode(response));
    }

    [Fact(DisplayName = "动作端口返回状态冲突时折算为 409")]
    public async Task ConflictErrorsMapTo409()
    {
        StubSession session = Session();
        StubTaskActions actions = new();
        actions.Results.Enqueue([Error.Conflict(FlowErrorCodes.TaskAlreadyPaused, "任务已暂停。")]);
        session.Actions = actions;
        await using ServerHarness server = await ServerHarness.StartAsync(session);

        HttpResponseMessage response = await server.PostAsync(
            $"/api/tasks/{new TaskId(1).Value}/pause",
            Json("{}"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(FlowErrorCodes.TaskAlreadyPaused, await ErrorCode(response));
    }

    [Fact(DisplayName = "动作端口返回失败或未预期错误时折算为 500")]
    public async Task FailureAndUnexpectedErrorsMapTo500()
    {
        StubSession session = Session();
        StubTaskActions actions = new();
        actions.Results.Enqueue([Error.Failure(FlowErrorCodes.RecordWrite, "写盘失败。")]);
        session.Actions = actions;
        await using ServerHarness server = await ServerHarness.StartAsync(session);

        HttpResponseMessage failed = await server.PostAsync(
            $"/api/tasks/{new TaskId(1).Value}/stop",
            Json("{}"));
        Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
        Assert.Equal(FlowErrorCodes.RecordWrite, await ErrorCode(failed));

        actions.Results.Enqueue([Error.Unexpected(ServerErrorCodes.Internal, "未预期。")]);
        HttpResponseMessage unexpected = await server.PostAsync(
            $"/api/tasks/{new TaskId(1).Value}/resume",
            Json("{}"));
        Assert.Equal(HttpStatusCode.InternalServerError, unexpected.StatusCode);
    }

    [Fact(DisplayName = "暂停、恢复、停止与改名把任务号交给端口")]
    public async Task TaskActionsReceiveTheParsedTaskId()
    {
        StubSession session = Session();
        StubTaskActions actions = new();
        session.Actions = actions;
        await using ServerHarness server = await ServerHarness.StartAsync(session);
        string id = new TaskId(1).Value;

        Assert.Equal(HttpStatusCode.NoContent, (await server.PostAsync($"/api/tasks/{id}/pause", Json("{}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await server.PostAsync($"/api/tasks/{id}/resume", Json("{}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await server.PostAsync($"/api/tasks/{id}/stop", Json("{}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await server.PostAsync($"/api/tasks/{id}/rename", Json("""{"title":"新标题"}"""))).StatusCode);

        Assert.Equal(["pause", "resume", "stopTask", "rename"], actions.Calls);
        Assert.Equal(new TaskId(1), actions.LastTask);
        Assert.Equal("新标题", actions.RenamedTitle);
    }

    [Fact(DisplayName = "动作路由的任务号格式不合法返回 400 且不调用端口")]
    public async Task ActionRoutesRejectMalformedTaskIds()
    {
        StubSession session = Session();
        StubTaskActions actions = new();
        session.Actions = actions;
        StubPendingDelivery delivery = new();
        session.Delivery = delivery;
        await using ServerHarness server = await ServerHarness.StartAsync(session);

        HttpResponseMessage pause = await server.PostAsync("/api/tasks/坏/pause", Json("{}"));
        HttpResponseMessage stop = await server.PostAsync("/api/executions/0/stop", Json("{}"));
        HttpResponseMessage approve = await server.PostAsync("/api/tasks/坏/approve", Json("{}"));

        Assert.Equal(HttpStatusCode.BadRequest, pause.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, stop.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, approve.StatusCode);
        Assert.Empty(actions.Calls);
        Assert.Empty(delivery.Calls);
    }

    [Fact(DisplayName = "等待交付把节点路径、回答与批准交给端口")]
    public async Task PendingDeliveryReceivesItsArguments()
    {
        StubSession session = Session();
        StubPendingDelivery delivery = new();
        session.Delivery = delivery;
        await using ServerHarness server = await ServerHarness.StartAsync(session);
        string id = new TaskId(1).Value;

        Assert.Equal(HttpStatusCode.NoContent, (await server.PostAsync($"/api/tasks/{id}/answer", Json("""{"node":"节点甲","answer":"好"}"""))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await server.PostAsync($"/api/tasks/{id}/answer", Json("""{"answer":"好"}"""))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await server.PostAsync($"/api/tasks/{id}/approve", Json("{}"))).StatusCode);

        Assert.Equal(["answer", "answer", "approve"], delivery.Calls.Select(call => call.Kind));
        Assert.Equal("节点甲", delivery.Calls[0].NodePath);
        Assert.Equal(string.Empty, delivery.Calls[1].NodePath);
        Assert.Equal("好", delivery.Calls[1].Answer);
    }

    [Fact(DisplayName = "清理返回已清理的任务号")]
    public async Task ClearReturnsClearedTaskIds()
    {
        StubSession session = Session();
        StubTaskActions actions = new() { ClearedCount = 2 };
        session.Actions = actions;
        await using ServerHarness server = await ServerHarness.StartAsync(session);

        using JsonDocument cleared = await GetJson(server, "/api/tasks/clear", HttpMethod.Post);

        Assert.Equal(2, cleared.RootElement.GetProperty("cleared").GetArrayLength());
        Assert.Equal(["clear"], actions.Calls);
    }

    [Fact(DisplayName = "停止执行把执行号交给端口")]
    public async Task StopExecutionReceivesTheExecutionId()
    {
        StubSession session = Session();
        StubTaskActions actions = new();
        session.Actions = actions;
        await using ServerHarness server = await ServerHarness.StartAsync(session);

        HttpResponseMessage response = await server.PostAsync("/api/executions/7/stop", Json("{}"));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(new ExecutionId(7), actions.StoppedExecution);
    }

    [Fact(DisplayName = "请求体不是合法 JSON 或不是对象时返回 400 请求不合法")]
    public async Task MalformedBodiesReturnRequestInvalid()
    {
        await using ServerHarness server = await ServerHarness.StartAsync();
        string id = new TaskId(1).Value;

        HttpResponseMessage broken = await server.PostAsync($"/api/tasks/{id}/rename", new StringContent("{", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, broken.StatusCode);
        Assert.Equal(FlowErrorCodes.RequestInvalid, await ErrorCode(broken));
        using (JsonDocument document = JsonDocument.Parse(
            await broken.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)))
        {
            Assert.Equal(
                "请求体不是合法 JSON。",
                document.RootElement.GetProperty("errors")[0].GetProperty("description").GetString());
        }

        HttpResponseMessage array = await server.PostAsync($"/api/tasks/{id}/rename", Json("[]"));
        Assert.Equal(HttpStatusCode.BadRequest, array.StatusCode);
        Assert.Equal(FlowErrorCodes.RequestInvalid, await ErrorCode(array));
    }

    [Fact(DisplayName = "必填字段缺失或不是字符串时返回 400 请求不合法")]
    public async Task MissingOrWrongFieldTypesReturnRequestInvalid()
    {
        await using ServerHarness server = await ServerHarness.StartAsync();
        string id = new TaskId(1).Value;

        HttpResponseMessage missing = await server.PostAsync($"/api/tasks/{id}/rename", Json("{}"));
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Equal(FlowErrorCodes.RequestInvalid, await ErrorCode(missing));

        HttpResponseMessage number = await server.PostAsync($"/api/tasks/{id}/rename", Json("""{"title":3}"""));
        Assert.Equal(HttpStatusCode.BadRequest, number.StatusCode);
        Assert.Equal(FlowErrorCodes.RequestInvalid, await ErrorCode(number));
    }

    [Fact(DisplayName = "开始输入不是对象或值不是字符串时返回 400 请求不合法")]
    public async Task InvalidStartInputsReturnRequestInvalid()
    {
        StubSession session = Session();
        session.Flows = new StubFlowTemplates(ServerSnapshots.Template("默认"));
        await using ServerHarness server = await ServerHarness.StartAsync(session);

        HttpResponseMessage notObject = await server.PostAsync("/api/tasks", Json("""{"flow":"默认","inputs":[]}"""));
        Assert.Equal(HttpStatusCode.BadRequest, notObject.StatusCode);
        Assert.Equal(FlowErrorCodes.RequestInvalid, await ErrorCode(notObject));

        HttpResponseMessage notString = await server.PostAsync("/api/tasks", Json("""{"flow":"默认","inputs":{"目标":1}}"""));
        Assert.Equal(HttpStatusCode.BadRequest, notString.StatusCode);
        Assert.Equal(FlowErrorCodes.RequestInvalid, await ErrorCode(notString));
    }

    [Fact(DisplayName = "执行列表给出在跑执行")]
    public async Task LiveExecutionsAreWritten()
    {
        StubSession session = Session();
        StubTaskReader tasks = new();
        tasks.Live.Add(ServerSnapshots.Execution());
        session.Tasks = tasks;
        await using ServerHarness server = await ServerHarness.StartAsync(session);

        using JsonDocument live = await GetJson(server, "/api/tasks/live");

        Assert.Equal(7, live.RootElement[0].GetProperty("id").GetInt32());
    }

    private static StubSession Session() => new(ServerSnapshots.EmptyReport, []);

    private static StringContent Json(string json) => new(json, Encoding.UTF8, "application/json");

    private static async Task<JsonDocument> GetJson(ServerHarness server, string path, HttpMethod? method = null)
    {
        using HttpRequestMessage request = new(method ?? HttpMethod.Get, path);
        using HttpResponseMessage response = await server.SendAsync(request);
        Assert.True(response.IsSuccessStatusCode, $"GET {path} 返回 {(int)response.StatusCode}。");

        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    private static async Task<string?> ErrorCode(HttpResponseMessage response)
    {
        using JsonDocument document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

        return document.RootElement.GetProperty("errors")[0].GetProperty("code").GetString();
    }

    /// <summary>查询即抛出异常的任务查询替身，用于验证未预期异常不向响应体泄露说明。</summary>
    private sealed class FailingTaskReader(string message) : ITaskReader
    {
        /// <inheritdoc/>
        public ErrorOr<TaskSnapshot> Find(TaskId id) => throw new InvalidOperationException(message);

        /// <inheritdoc/>
        public ErrorOr<TaskSnapshot> FindByReference(string reference) => throw new InvalidOperationException(message);

        /// <inheritdoc/>
        public ErrorOr<ExecutionSnapshot> FindExecution(ExecutionId id) => throw new InvalidOperationException(message);

        /// <inheritdoc/>
        public ErrorOr<(TaskSnapshot Task, ExecutionSnapshot Execution)> FindOwnedExecution(ExecutionId id) =>
            throw new InvalidOperationException(message);

        /// <inheritdoc/>
        public IReadOnlyList<ExecutionSnapshot> LiveExecutions() => throw new InvalidOperationException(message);

        /// <inheritdoc/>
        public IReadOnlyList<TaskSnapshot> Snapshots() => throw new InvalidOperationException(message);

        /// <inheritdoc/>
        public IReadOnlyList<TaskSummary> Summaries() => throw new InvalidOperationException(message);
    }
}
