using ErrorOr;
using Kuroe.Application.Model;
using Kuroe.TestSupport;
using Kuroe.Transport.Contract;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

using Kuroe.EventGateway.Configuration;
using Kuroe.EventGateway.Inbox;
using Kuroe.EventGateway.Processing;
using Kuroe.EventGateway.Webhook;
namespace Kuroe.EventGateway.Tests;

/// <summary>后台工作器：一轮处理消耗全部待处理回执并回写状态。</summary>
public sealed class GatewayWorkerTests : IDisposable
{
    private readonly string _root = FixedTestRoot.Reset("gateway-worker-tests");

    public void Dispose() => FixedTestRoot.Remove("gateway-worker-tests");

    [Fact(DisplayName = "一轮处理把待处理回执推进到最终状态")]
    public async Task DrainProcessesPendingReceipts()
    {
        GatewayConfig config = GatewayConfigLoader.Parse("""
            {
              "Sources": {
                "github": {
                  "SecretEnvironment": "SECRET",
                  "Rules": [
                    {
                      "Name": "忽略",
                      "Event": "unmatched",
                      "Flow": "不提交"
                    }
                  ]
                }
              }
            }
            """).Value;
        EventInbox inbox = new(Path.Combine(_root, "inbox"));
        inbox.Add(new NormalizedEvent(
            "github",
            "delivery-1",
            "push",
            null,
            "DrMelt/Kuroe",
            TestTime.At,
            "{}"));
        StubClientSession session = new();
        EventProcessor processor = new(config, inbox, new GatewayClient(session));
        using EventWorker worker = new(inbox, processor, TimeSpan.FromHours(1), NullLogger.Instance);

        await worker.DrainOnceAsync(TestContext.Current.CancellationToken);

        Assert.Empty(inbox.Pending().Value);
        Assert.Empty(session.Submitted);
        string file = Path.Combine(inbox.Directory, "github-delivery-1.json");
        Assert.Contains("\"status\":\"ignored\"", File.ReadAllText(file), StringComparison.Ordinal);
    }

    [Fact(DisplayName = "会话提交失败时回执保持待处理以便重试")]
    public async Task SubmitFailureKeepsReceiptPending()
    {
        GatewayConfig config = GatewayConfigLoader.Parse("""
            {
              "Sources": {
                "github": {
                  "SecretEnvironment": "SECRET",
                  "Rules": [
                    {
                      "Name": "提交",
                      "Event": "push",
                      "Flow": "构建",
                      "Implementation": "graph",
                      "Inputs": { "仓库": "$repository" }
                    }
                  ]
                }
              }
            }
            """).Value;
        EventInbox inbox = new(Path.Combine(_root, "inbox"));
        inbox.Add(new NormalizedEvent(
            "github",
            "delivery-1",
            "push",
            null,
            "DrMelt/Kuroe",
            TestTime.At,
            "{}"));
        StubClientSession session = new([Flow("构建", "graph")])
        {
            Submit = (_, _) => [Error.Failure(TransportErrorCodes.Connection, "连接被拒绝")],
        };
        EventProcessor processor = new(config, inbox, new GatewayClient(session));
        using EventWorker worker = new(inbox, processor, TimeSpan.FromHours(1), NullLogger.Instance);

        await worker.DrainOnceAsync(TestContext.Current.CancellationToken);

        EventReceipt receipt = Assert.Single(inbox.Pending().Value);
        Assert.Equal("pending", receipt.Status);
    }

    [Fact(DisplayName = "启动后收到信号立即扫描，停止后循环退出")]
    public async Task WorkerScansWhenSignaledAndStops()
    {
        GatewayConfig config = GatewayConfigLoader.Parse("""
            {
              "Sources": {
                "github": {
                  "SecretEnvironment": "SECRET",
                  "Rules": [
                    {
                      "Name": "忽略",
                      "Event": "unmatched",
                      "Flow": "不提交"
                    }
                  ]
                }
              }
            }
            """).Value;
        EventInbox inbox = new(Path.Combine(_root, "inbox"));
        inbox.Add(new NormalizedEvent(
            "github",
            "delivery-1",
            "push",
            null,
            "DrMelt/Kuroe",
            TestTime.At,
            "{}"));
        StubClientSession session = new();
        EventProcessor processor = new(config, inbox, new GatewayClient(session));
        using EventWorker worker = new(inbox, processor, TimeSpan.FromHours(1), NullLogger.Instance);

        worker.Start();
        worker.Signal();
        await WaitUntilAsync(() => inbox.Pending().Value.Count == 0);
        await worker.StopAsync();

        Assert.Empty(inbox.Pending().Value);
    }

    private static FlowTemplateView Flow(string name, string implementation) =>
        new(name, null, [], [], [], new FlowImplementation(implementation));

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        while (!condition())
        {
            await Task.Delay(10, timeout.Token);
        }
    }
}
