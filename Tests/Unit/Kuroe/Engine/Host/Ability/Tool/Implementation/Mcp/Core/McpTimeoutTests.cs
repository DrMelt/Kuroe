using System.Text.Json;
using ErrorOr;
using Kuroe.Host.Ability.Tool.Implementation.Mcp.Config;
using Kuroe.Host.Ability.Tool.Implementation.Mcp.Connection;
using Kuroe.Host.Ability.Tool.Implementation.Mcp.Tool;
using Kuroe.Host.Ability.Tool.Surface.Contract.Argument;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Implementation.Mcp.Tests;

/// <summary>工具调用超时：超时转换为执行错误，外部取消仍向上传播。</summary>
public sealed class McpTimeoutTests
{
    private static readonly McpServerDefinition Timed = new("files", McpTransportKind.Stdio) { TimeoutSeconds = 1 };

    private static McpWorkingContext Working() =>
        McpWorkingContext.At(FixedTestRoot.Of("mcp-timeout-tests"));

    [Fact(DisplayName = "调用超时转换为执行错误")]
    public async Task CallTimeoutBecomesExecuteError()
    {
        FakeSession session = new();
        McpToolProvider provider = new([Timed], new FakeConnector(session), TestTime.Clock());
        McpToolPreparation prepared = (await provider.PrepareAsync(
            [new ToolPath("mcp/files/read")],
            [],
            Working(), TestContext.Current.CancellationToken)).Value;

        ErrorOr<ToolPayload> result = await Assert.Single(prepared.Functions).InvokeAsync(
            new ToolCallArguments(new Dictionary<string, object?>()),
            TestContext.Current.CancellationToken);

        result.AssertErrorCode(ToolErrorCodes.Execute);
        Assert.Contains("超时", result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "外部取消优先于超时并向上传播")]
    public async Task ExternalCancellationPropagates()
    {
        FakeSession session = new();
        McpToolProvider provider = new([Timed], new FakeConnector(session), TestTime.Clock());
        McpToolPreparation prepared = (await provider.PrepareAsync(
            [new ToolPath("mcp/files/read")],
            [],
            Working(), TestContext.Current.CancellationToken)).Value;
        using CancellationTokenSource canceled = new();
        canceled.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await Assert.Single(prepared.Functions).InvokeAsync(
                new ToolCallArguments(new Dictionary<string, object?>()),
                canceled.Token));
    }

    private sealed class FakeConnector(FakeSession session) : IMcpServerConnector
    {
        public Task<IMcpToolSession> ConnectAsync(McpServerDefinition server, CancellationToken cancellationToken) =>
            Task.FromResult<IMcpToolSession>(session);
    }

    private sealed class FakeSession : IMcpToolSession
    {
        public ValueTask<IReadOnlyList<McpToolDescriptor>> ListToolsAsync(CancellationToken cancellationToken)
        {
            JsonElement schema = JsonDocument.Parse("""{"type":"object"}""").RootElement.Clone();

            return ValueTask.FromResult<IReadOnlyList<McpToolDescriptor>>(
                [new McpToolDescriptor("read", "读", schema, null)]);
        }

        public async ValueTask<McpCallResult> CallToolAsync(
            string name,
            IReadOnlyDictionary<string, object?> arguments,
            CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);

            return new McpCallResult([], null, false);
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
