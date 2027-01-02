using System.Text.Json;
using ErrorOr;
using Kuroe.Application.Contract;
using Kuroe.Application.Model;
using Kuroe.Transport.Http.Protocol;

namespace Kuroe.Transport.Http.Server;

/// <summary>内置助手会话路由：列表、模式、当前会话、创建、切换、模式切换、工具清单修改、改名、历史、发送与删除。</summary>
internal static class SessionEndpoints
{
    /// <summary>挂上会话路由。</summary>
    public static void Map(WebApplication app, IKuroeSession session)
    {
        app.MapGet("/api/sessions", async context =>
            await ServerHttp.WriteJson(context, TransportJson.Sessions(session.Assistant.All())));
        app.MapGet("/api/sessions/modes", async context =>
            await ServerHttp.WriteJson(context, TransportJson.SessionModes(session.Assistant.Modes)));
        app.MapPost("/api/sessions", async context =>
        {
            ErrorOr<SessionView> created = session.Assistant.Create();
            if (created.IsError)
            {
                await ServerHttp.WriteErrors(context, created.ErrorsOrEmptyList);

                return;
            }

            await ServerHttp.WriteJson(context, TransportJson.Session(created.Value));
        });
        app.MapGet("/api/sessions/active", async context =>
        {
            if (session.Assistant.Active is not { } active)
            {
                context.Response.StatusCode = StatusCodes.Status204NoContent;

                return;
            }

            await ServerHttp.WriteJson(context, TransportJson.Session(active));
        });
        app.MapPost("/api/sessions/{id}/select", async (HttpContext context, string id) =>
            await WriteSessionAction(context, id, sessionId => session.Assistant.SwitchSession(sessionId)));
        app.MapPost("/api/sessions/{id}/mode", async (HttpContext context, string id) =>
        {
            ErrorOr<TaskId> sessionId = ServerHttp.TaskOf(id);
            if (sessionId.IsError)
            {
                await ServerHttp.WriteErrors(context, sessionId.ErrorsOrEmptyList);

                return;
            }

            using JsonDocument body = await ServerHttp.ReadBody(context);
            await ServerHttp.WriteSuccess(
                context,
                session.Assistant.ChangeMode(sessionId.Value, ServerHttp.RequiredString(body.RootElement, "mode")));
        });
        app.MapPost("/api/sessions/{id}/tools", async (HttpContext context, string id) =>
        {
            ErrorOr<TaskId> sessionId = ServerHttp.TaskOf(id);
            if (sessionId.IsError)
            {
                await ServerHttp.WriteErrors(context, sessionId.ErrorsOrEmptyList);

                return;
            }

            using JsonDocument body = await ServerHttp.ReadBody(context);
            await ServerHttp.WriteSuccess(
                context,
                session.Assistant.ChangeTools(sessionId.Value, ServerHttp.RequiredString(body.RootElement, "tools")));
        });
        app.MapPost("/api/sessions/{id}/rename", async (HttpContext context, string id) =>
        {
            ErrorOr<TaskId> sessionId = ServerHttp.TaskOf(id);
            if (sessionId.IsError)
            {
                await ServerHttp.WriteErrors(context, sessionId.ErrorsOrEmptyList);

                return;
            }

            using JsonDocument body = await ServerHttp.ReadBody(context);
            await ServerHttp.WriteSuccess(
                context,
                session.Assistant.Rename(sessionId.Value, ServerHttp.RequiredString(body.RootElement, "title")));
        });
        app.MapGet("/api/sessions/{id}/history", async (HttpContext context, string id) =>
        {
            ErrorOr<TaskId> sessionId = ServerHttp.TaskOf(id);
            if (sessionId.IsError)
            {
                await ServerHttp.WriteErrors(context, sessionId.ErrorsOrEmptyList);

                return;
            }

            ErrorOr<DialogueHistoryView> history = await session.Assistant.HistoryAsync(sessionId.Value);
            if (history.IsError)
            {
                await ServerHttp.WriteErrors(context, history.ErrorsOrEmptyList);

                return;
            }

            await ServerHttp.WriteJson(context, TransportJson.History(history.Value));
        });
        app.MapPost("/api/sessions/{id}/send", async (HttpContext context, string id) =>
        {
            ErrorOr<TaskId> sessionId = ServerHttp.TaskOf(id);
            if (sessionId.IsError)
            {
                await ServerHttp.WriteErrors(context, sessionId.ErrorsOrEmptyList);

                return;
            }

            using JsonDocument body = await ServerHttp.ReadBody(context);
            ErrorOr<Success> sent = await session.Assistant.Send(
                sessionId.Value,
                ServerHttp.RequiredString(body.RootElement, "input"));
            await ServerHttp.WriteSuccess(context, sent);
        });
        app.MapDelete("/api/sessions/{id}", async (HttpContext context, string id) =>
        {
            ErrorOr<TaskId> sessionId = ServerHttp.TaskOf(id);
            if (sessionId.IsError)
            {
                await ServerHttp.WriteErrors(context, sessionId.ErrorsOrEmptyList);

                return;
            }

            await ServerHttp.WriteSuccess(context, await session.Assistant.DeleteAsync(sessionId.Value));
        });
    }

    private static async Task WriteSessionAction(
        HttpContext context,
        string id,
        Func<TaskId, ErrorOr<Success>> action)
    {
        ErrorOr<TaskId> sessionId = ServerHttp.TaskOf(id);
        if (sessionId.IsError)
        {
            await ServerHttp.WriteErrors(context, sessionId.ErrorsOrEmptyList);

            return;
        }

        await ServerHttp.WriteSuccess(context, action(sessionId.Value));
    }
}
