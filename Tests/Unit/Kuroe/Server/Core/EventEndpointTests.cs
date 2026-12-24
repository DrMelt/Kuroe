using System.Text;
using System.Text.Json;
using ErrorOr;
using Kuroe.Application.Contract;
using Xunit;

namespace Kuroe.Server.Tests;

/// <summary>事件流：连接先收到就绪事件，随后按到达次序写出各类事件，断开时解除全部订阅。</summary>
public sealed class EventEndpointTests
{
    [Fact(DisplayName = "事件流先写就绪事件并把四类事件按次序写出，断开后解除订阅")]
    public async Task EventsStreamWritesReadyThenEventsAndUnsubscribesOnDisconnect()
    {
        StubSession session = new(ServerSnapshots.EmptyReport, []);
        await using ServerHarness server = await ServerHarness.StartAsync(session);
        using CancellationTokenSource cancel = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);

        using HttpResponseMessage response = await server.Client.GetAsync(
            "/api/events",
            HttpCompletionOption.ResponseHeadersRead,
            cancel.Token);
        Assert.Equal("text/event-stream", response.Content.Headers.ContentType?.MediaType);
        Stream stream = await response.Content.ReadAsStreamAsync(cancel.Token);
        using StreamReader reader = new(stream, Encoding.UTF8);

        Assert.Equal("event: ready", await reader.ReadLineAsync(cancel.Token));
        Assert.Equal("data: {}", await reader.ReadLineAsync(cancel.Token));
        Assert.Equal(string.Empty, await reader.ReadLineAsync(cancel.Token));
        Assert.Equal((1, 1, 1, 1), session.Subscribers);

        session.Raise(new ExecutionNotice(NoticeLevel.Warning, "提醒"));
        session.RaiseTask(new TaskId(1));
        session.RaiseTurn(new DialogueTurnArrival(new TaskId(1), [Error.Validation(FlowErrorCodes.FlowAssembly, "失败。")]));
        session.RaiseStream(new DialogueStreamUpdate.Reply(new TaskId(1), "增"));
        List<(string Name, JsonElement Data)> events = await ReadEventsAsync(reader, cancel.Token);

        Assert.Equal(["notice", "task", "turn", "stream"], events.Select(item => item.Name));
        Assert.Equal("Warning", events[0].Data.GetProperty("level").GetString());
        Assert.Equal("提醒", events[0].Data.GetProperty("text").GetString());
        Assert.Equal(new TaskId(1).Value, events[1].Data.GetProperty("id").GetString());
        Assert.Equal(FlowErrorCodes.FlowAssembly, events[2].Data.GetProperty("errors")[0].GetProperty("code").GetString());
        Assert.Equal("reply", events[3].Data.GetProperty("kind").GetString());
        Assert.Equal("增", events[3].Data.GetProperty("delta").GetString());

        reader.Dispose();
        stream.Dispose();
        response.Dispose();
        cancel.Cancel();
        await WaitForSubscribersAsync(session, (0, 0, 0, 0));
        Assert.Equal((0, 0, 0, 0), session.Subscribers);
    }

    [Fact(DisplayName = "事件流只接受 GET，其他方法返回 405")]
    public async Task EventsOnlyAcceptsGet()
    {
        await using ServerHarness server = await ServerHarness.StartAsync();

        HttpResponseMessage response = await server.PostAsync("/api/events", new StringContent("{}", Encoding.UTF8, "application/json"));

        Assert.Equal(System.Net.HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }

    private static async Task<List<(string Name, JsonElement Data)>> ReadEventsAsync(
        StreamReader reader,
        CancellationToken cancellationToken)
    {
        List<(string Name, JsonElement Data)> events = [];
        while (events.Count < 4)
        {
            string? name = await reader.ReadLineAsync(cancellationToken);
            string? data = await reader.ReadLineAsync(cancellationToken);
            string? blank = await reader.ReadLineAsync(cancellationToken);
            if (name is null || data is null || blank is null)
            {
                break;
            }

            events.Add((name["event: ".Length..], JsonDocument.Parse(data["data: ".Length..]).RootElement.Clone()));
        }

        return events;
    }

    private static async Task WaitForSubscribersAsync(
        StubSession session,
        (int Notified, int TurnCompleted, int TaskChanged, int StreamChanged) expected)
    {
        for (int attempt = 0; attempt < 500 && session.Subscribers != expected; attempt++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.Equal(expected, session.Subscribers);
    }
}
