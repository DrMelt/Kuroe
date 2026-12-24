using System.Threading.Channels;
using Kuroe.Application.Contract;

namespace Kuroe.Server;

/// <summary>事件流路由：执行通知、任务变化、对话轮次完成与流式更新以 SSE 推送；队列有界，满时丢弃最旧事件，断开时退订。</summary>
internal static class EventEndpoints
{
    /// <summary>单个连接缓冲的事件条数上限。</summary>
    public const int EventCapacity = 256;

    /// <summary>挂上事件流路由。</summary>
    public static void Map(WebApplication app, IKuroeSession session) =>
        app.MapGet("/api/events", context => WriteEventsAsync(context, session));

    private static async Task WriteEventsAsync(HttpContext context, IKuroeSession session)
    {
        context.Response.ContentType = "text/event-stream; charset=utf-8";
        CancellationToken cancellationToken = context.RequestAborted;
        Channel<(string Name, string Json)> events = Channel.CreateBounded<(string Name, string Json)>(
            new BoundedChannelOptions(EventCapacity)
            {
                SingleReader = true,
                SingleWriter = false,
                FullMode = BoundedChannelFullMode.DropOldest,
            });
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
    }

    private static async Task WriteEventAsync(
        HttpResponse response,
        string name,
        string json,
        CancellationToken cancellationToken)
    {
        await response.WriteAsync($"event: {name}\ndata: {json}\n\n", cancellationToken);
        await response.Body.FlushAsync(cancellationToken);
    }
}
