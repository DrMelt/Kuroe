using System.Text.Json;
using ErrorOr;
using Kuroe.Application.Contract;
using Kuroe.Application.Model;
using Kuroe.Transport.Http.Protocol;

namespace Kuroe.Transport.Http.Server;

/// <summary>任务与执行的路由：列表、详情、提交、生命周期动作、等待交付与执行停止。</summary>
internal static class TaskEndpoints
{
    /// <summary>挂上任务与执行路由。</summary>
    public static void Map(WebApplication app, IKuroeSession session)
    {
        app.MapGet("/api/tasks", async context =>
            await ServerHttp.WriteJson(context, TransportJson.TaskList(session.Tasks.Summaries())));
        app.MapGet("/api/tasks/live", async context =>
            await ServerHttp.WriteJson(context, TransportJson.ExecutionList(session.Tasks.LiveExecutions())));
        app.MapGet("/api/tasks/{id}", async (HttpContext context, string id) =>
        {
            ErrorOr<TaskId> taskId = ServerHttp.TaskOf(id);
            if (taskId.IsError)
            {
                await ServerHttp.WriteErrors(context, taskId.ErrorsOrEmptyList);

                return;
            }

            ErrorOr<TaskSnapshot> found = session.Tasks.Find(taskId.Value);
            if (found.IsError)
            {
                await ServerHttp.WriteErrors(context, found.ErrorsOrEmptyList);

                return;
            }

            await ServerHttp.WriteJson(context, TransportJson.Task(found.Value));
        });
        app.MapGet("/api/tasks/{id}/executions", async (HttpContext context, string id) =>
        {
            ErrorOr<TaskId> taskId = ServerHttp.TaskOf(id);
            if (taskId.IsError)
            {
                await ServerHttp.WriteErrors(context, taskId.ErrorsOrEmptyList);

                return;
            }

            ErrorOr<TaskSnapshot> found = session.Tasks.Find(taskId.Value);
            if (found.IsError)
            {
                await ServerHttp.WriteErrors(context, found.ErrorsOrEmptyList);

                return;
            }

            await ServerHttp.WriteJson(context, TransportJson.ExecutionList(found.Value.Executions));
        });
        app.MapGet("/api/executions/{id}", async (HttpContext context, string id) =>
        {
            ErrorOr<ExecutionId> executionId = ServerHttp.ExecutionOf(id);
            if (executionId.IsError)
            {
                await ServerHttp.WriteErrors(context, executionId.ErrorsOrEmptyList);

                return;
            }

            ErrorOr<ExecutionSnapshot> found = session.Tasks.FindExecution(executionId.Value);
            if (found.IsError)
            {
                await ServerHttp.WriteErrors(context, found.ErrorsOrEmptyList);

                return;
            }

            await ServerHttp.WriteJson(context, TransportJson.ExecutionList([found.Value]));
        });
        app.MapPost("/api/tasks", async context =>
        {
            using JsonDocument body = await ServerHttp.ReadBody(context);
            string flowName = ServerHttp.RequiredString(body.RootElement, "flow");
            string implementation = ServerHttp.OptionalString(body.RootElement, "implementation");
            FlowTemplateView? flow = session.Flows.All().FirstOrDefault(candidate =>
                string.Equals(candidate.Name, flowName, StringComparison.Ordinal)
                && (implementation.Length == 0
                    || string.Equals(candidate.Implementation.Value, implementation, StringComparison.Ordinal)));
            if (flow is null)
            {
                await ServerHttp.WriteErrors(context, [ServerErrors.FlowNotFound(flowName)]);

                return;
            }

            ErrorOr<TaskSnapshot> submitted = session.Actions.Submit(flow, ServerHttp.ReadStartInputs(body.RootElement));
            if (submitted.IsError)
            {
                await ServerHttp.WriteErrors(context, submitted.ErrorsOrEmptyList);

                return;
            }

            await ServerHttp.WriteJson(context, TransportJson.Task(submitted.Value));
        });
        app.MapPost("/api/tasks/{id}/pause", async (HttpContext context, string id) =>
            await WriteTaskAction(context, id, taskId => session.Actions.Pause(taskId)));
        app.MapPost("/api/tasks/{id}/resume", async (HttpContext context, string id) =>
            await WriteTaskAction(context, id, taskId => session.Actions.ResumeTask(taskId)));
        app.MapPost("/api/tasks/{id}/stop", async (HttpContext context, string id) =>
            await WriteTaskAction(context, id, taskId => session.Actions.StopTask(taskId)));
        app.MapPost("/api/tasks/{id}/rename", async (HttpContext context, string id) =>
        {
            ErrorOr<TaskId> taskId = ServerHttp.TaskOf(id);
            if (taskId.IsError)
            {
                await ServerHttp.WriteErrors(context, taskId.ErrorsOrEmptyList);

                return;
            }

            using JsonDocument body = await ServerHttp.ReadBody(context);
            await ServerHttp.WriteSuccess(
                context,
                session.Actions.Rename(taskId.Value, ServerHttp.RequiredString(body.RootElement, "title")));
        });
        app.MapPost("/api/tasks/clear", async context =>
        {
            ErrorOr<IReadOnlyList<TaskId>> cleared = session.Actions.ClearSettled();
            if (cleared.IsError)
            {
                await ServerHttp.WriteErrors(context, cleared.ErrorsOrEmptyList);

                return;
            }

            await ServerHttp.WriteJson(context, TransportJson.Cleared(cleared.Value));
        });
        app.MapPost("/api/executions/{id}/stop", async (HttpContext context, string id) =>
        {
            ErrorOr<ExecutionId> executionId = ServerHttp.ExecutionOf(id);
            if (executionId.IsError)
            {
                await ServerHttp.WriteErrors(context, executionId.ErrorsOrEmptyList);

                return;
            }

            await ServerHttp.WriteSuccess(context, session.Actions.StopExecution(executionId.Value));
        });
        app.MapPost("/api/tasks/{id}/answer", async (HttpContext context, string id) =>
        {
            ErrorOr<TaskId> taskId = ServerHttp.TaskOf(id);
            if (taskId.IsError)
            {
                await ServerHttp.WriteErrors(context, taskId.ErrorsOrEmptyList);

                return;
            }

            using JsonDocument body = await ServerHttp.ReadBody(context);
            await ServerHttp.WriteSuccess(
                context,
                session.Delivery.Answer(
                    taskId.Value,
                    ServerHttp.OptionalString(body.RootElement, "node"),
                    ServerHttp.RequiredString(body.RootElement, "answer")));
        });
        app.MapPost("/api/tasks/{id}/approve", async (HttpContext context, string id) =>
            await WriteTaskAction(context, id, taskId => session.Delivery.Approve(taskId)));
    }

    private static async Task WriteTaskAction(
        HttpContext context,
        string id,
        Func<TaskId, ErrorOr<Success>> action)
    {
        ErrorOr<TaskId> taskId = ServerHttp.TaskOf(id);
        if (taskId.IsError)
        {
            await ServerHttp.WriteErrors(context, taskId.ErrorsOrEmptyList);

            return;
        }

        await ServerHttp.WriteSuccess(context, action(taskId.Value));
    }
}
