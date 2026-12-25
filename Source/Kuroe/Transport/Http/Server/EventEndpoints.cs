using System.Threading.Channels;
using Kuroe.Application.Contract;
using Kuroe.Application.Model;
using Kuroe.Transport.Http.Protocol;

namespace Kuroe.Transport.Http.Server;

/// <summary>事件流路由：执行通知、任务变化、对话轮次完成与流式更新以 SSE 推送；队列有界，满时丢弃最旧事件，断开时退订。</summary>
internal static class EventEndpoints
{
    /// <summary>单个连接缓冲的事件条数上限。</summary>
    public const int EventCapacity = 256;

    /// <summary>挂上事件流路由；每个连接从就绪事件开始按到达次序局部单调编号。</summary>
    public static void Map(WebApplication app, IKuroeSession session) =>
        app.MapGet("/api/events", context => WriteEventsAsync(context, session));

    private static async Task WriteEventsAsync(HttpContext context, IKuroeSession session)
    {
        long sequence = 0;
        long readySequence = Interlocked.Increment(ref sequence);
        context.Response.ContentType = "text/event-stream; charset=utf-8";
        CancellationToken cancellationToken = context.RequestAborted;
        Channel<(long Sequence, string Name, string Json)> events = Channel.CreateBounded<(long Sequence, string Name, string Json)>(
            new BoundedChannelOptions(EventCapacity)
            {
                SingleReader = true,
                SingleWriter = false,
                FullMode = BoundedChannelFullMode.DropOldest,
            });
        void Write(string name, string json) =>
            events.Writer.TryWrite((Interlocked.Increment(ref sequence), name, json));
        void Notice(ExecutionNotice value) => Write("notice", TransportJson.Notice(value));
        void Changed(TaskId value) => Write("task", TransportJson.TaskIdEvent(value));
        void Turn(DialogueTurnArrival value) => Write("turn", TransportJson.TurnEvent(value));
        void Stream(DialogueStreamUpdate value) => Write("stream", TransportJson.StreamEvent(value));
        session.Notified += Notice;
        session.TaskChanged += Changed;
        session.TurnCompleted += Turn;
        session.StreamChanged += Stream;
        try
        {
            await WriteEventAsync(context.Response, "ready", "{}", readySequence, cancellationToken);
            await foreach ((long eventSequence, string name, string json) in events.Reader.ReadAllAsync(cancellationToken))
            {
                await WriteEventAsync(context.Response, name, json, eventSequence, cancellationToken);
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
        long sequence,
        CancellationToken cancellationToken)
    {
        await response.WriteAsync($"id: {sequence}\nevent: {name}\ndata: {json}\n\n", cancellationToken);
        await response.Body.FlushAsync(cancellationToken);
    }
}
