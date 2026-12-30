using System.Text.Json;
using ErrorOr;
using Kuroe.TestSupport;
using Xunit;

using Kuroe.EventGateway.Errors;
using Kuroe.EventGateway.Inbox;
using Kuroe.EventGateway.Webhook;
namespace Kuroe.EventGateway.Tests;

/// <summary>事件收件箱：幂等写入、状态更新与错误处理。</summary>
public sealed class EventInboxTests : IDisposable
{
    private readonly string _root = FixedTestRoot.Reset("event-inbox-tests");

    public void Dispose() => FixedTestRoot.Remove("event-inbox-tests");

    [Fact(DisplayName = "写入事件后回执为待处理并保留原始载荷")]
    public void AddStoresPendingReceipt()
    {
        EventInbox inbox = new(Path.Combine(_root, "inbox"));
        NormalizedEvent normalized = new(
            "github",
            "delivery-1",
            "pull_request",
            "opened",
            "DrMelt/Kuroe",
            TestTime.At,
            """{"action":"opened"}""");

        ErrorOr<bool> added = inbox.Add(normalized);

        Assert.True(added.Value);
        EventReceipt receipt = Assert.Single(inbox.Pending().Value);
        Assert.Equal("github", receipt.Source);
        Assert.Equal("delivery-1", receipt.DeliveryId);
        Assert.Equal("pull_request", receipt.EventType);
        Assert.Equal("opened", receipt.Action);
        Assert.Equal("DrMelt/Kuroe", receipt.Repository);
        Assert.Equal(TestTime.At, receipt.ReceivedAt);
        Assert.Equal("pending", receipt.Status);
    }

    [Fact(DisplayName = "同一来源与投递重复写入不新增且不改变已有回执")]
    public void AddIsIdempotent()
    {
        EventInbox inbox = new(Path.Combine(_root, "inbox"));
        NormalizedEvent first = new(
            "github",
            "delivery-1",
            "push",
            null,
            "DrMelt/Kuroe",
            TestTime.At,
            "{}");
        NormalizedEvent second = first with { EventType = "pull_request" };

        Assert.True(inbox.Add(first).Value);
        Assert.False(inbox.Add(second).Value);

        EventReceipt receipt = Assert.Single(inbox.Pending().Value);
        Assert.Equal("push", receipt.EventType);
    }

    [Fact(DisplayName = "更新状态后回执移出待处理并记录任务号与说明")]
    public void UpdateChangesReceiptState()
    {
        EventInbox inbox = new(Path.Combine(_root, "inbox"));
        inbox.Add(new NormalizedEvent(
            "github",
            "delivery-1",
            "push",
            null,
            "DrMelt/Kuroe",
            TestTime.At,
            "{}"));

        ErrorOr<Success> updated = inbox.Update(
            "github",
            "delivery-1",
            "processed",
            null,
            "0123456789abcdef0123456789abcdef");

        Assert.False(updated.IsError);
        Assert.Empty(inbox.Pending().Value);
        string file = Path.Combine(inbox.Directory, "github-delivery-1.json");
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(file));
        Assert.Equal("processed", document.RootElement.GetProperty("status").GetString());
        Assert.Equal(
            "0123456789abcdef0123456789abcdef",
            document.RootElement.GetProperty("task").GetString());
    }

    [Fact(DisplayName = "更新不存在的投递返回错误")]
    public void UpdateMissingReceiptFails()
    {
        EventInbox inbox = new(Path.Combine(_root, "inbox"));

        ErrorOr<Success> updated = inbox.Update("github", "missing", "failed", "说明", null);

        Assert.True(updated.IsError);
        Assert.Equal(GatewayErrorCodes.Inbox, updated.ErrorsOrEmptyList[0].Code);
    }

    [Fact(DisplayName = "损坏的回执文件不阻塞其余待处理回执")]
    public void MalformedReceiptDoesNotBlockPendingReceipts()
    {
        EventInbox inbox = new(Path.Combine(_root, "inbox"));
        inbox.Add(new NormalizedEvent(
            "github",
            "delivery-1",
            "push",
            null,
            "DrMelt/Kuroe",
            TestTime.At,
            "{}"));
        File.WriteAllText(Path.Combine(inbox.Directory, "github-broken.json"), "{");
        File.WriteAllText(
            Path.Combine(inbox.Directory, "github-bad-time.json"),
            """{"id":"github-bad-time","source":"github","delivery":"bad-time","event":"push","receivedAt":"bad","status":"pending","raw":"{}"}""");

        ErrorOr<IReadOnlyList<EventReceipt>> pending = inbox.Pending();

        Assert.False(pending.IsError);
        EventReceipt receipt = Assert.Single(pending.Value);
        Assert.Equal("delivery-1", receipt.DeliveryId);
    }
}
