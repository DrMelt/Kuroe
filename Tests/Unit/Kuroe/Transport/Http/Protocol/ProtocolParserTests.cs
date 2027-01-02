using ErrorOr;
using Kuroe.Application.Model;
using Xunit;

namespace Kuroe.Transport.Http.Protocol.Tests;

/// <summary>协议解析：任务与执行往返、握手、错误种类与事件体。</summary>
public sealed class ProtocolParserTests
{
    [Fact(DisplayName = "任务与执行写出后可以完整读回")]
    public void TaskAndExecutionRoundTrip()
    {
        ExecutionSnapshot execution = new(
            new ExecutionId(7),
            new ExecutionRequest(
                new ExecutionOwnerId("task-1"),
                new ExecutionStepId("节点甲"),
                new ExecutorIdentity("executor"),
                [],
                [],
                []),
            ExecutionState.Succeeded,
            "完成",
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch,
            [],
            ExecutionUsage.None,
            ExecutionOutputState.Empty,
            ExecutionReportView.Of(new ExecutionReportData(
                new ExecutorIdentity("executor"),
                ExecutionReportKinds.Command,
                ExecutionReportPhase.Succeeded,
                [new ExecutionReportField(ExecutionReportFields.ExitCode, new ExecutionReportValue.Count(0))],
                null)),
            null);
        TaskSnapshot task = new(
            new TaskId(1),
            "示例任务",
            new StartInputs([new StartInput(new PortName("目标"), "做点事")]),
            new FlowView("默认", "graph", null, [], [], [], new FlowImplementation("graph")),
            TaskState.Done,
            0,
            [],
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch)
        {
            Executions = [execution],
        };

        string json = TransportJson.Task(task);
        ErrorOr<TaskSnapshot> parsed = ProtocolParser.Task(json);
        Assert.False(parsed.IsError);
        TaskSnapshot back = parsed.Value;
        Assert.Equal("示例任务", back.Title);
        Assert.Equal("节点甲", back.Executions[0].Request.Step.Value);
        Assert.Equal(ExecutionState.Succeeded, back.Executions[0].State);
        Assert.Equal(0, Assert.IsType<ExecutionReportValue.Count>(back.Executions[0].Report.Data!.Fields[0].Value).Value);
    }

    [Fact(DisplayName = "事件体认出就绪事件")]
    public void EventBodyRecognizesReady()
    {
        ErrorOr<ClientEvent> parsed = ProtocolParser.Event(new TransportEventMessage("ready", "{}"));

        Assert.False(parsed.IsError);
        Assert.IsType<ClientEvent.Ready>(parsed.Value);
    }

    [Fact(DisplayName = "执行写出不含只写不读的最终产出段，已产出端口仍在输出状态里")]
    public void ExecutionWritesOutputsWithoutTheDerivedFinalOutput()
    {
        ExecutionSnapshot execution = new(
            new ExecutionId(7),
            new ExecutionRequest(
                new ExecutionOwnerId("task-1"),
                new ExecutionStepId("节点甲"),
                new ExecutorIdentity("executor"),
                [],
                [],
                [new ExecutionOutputPort(new PortName("结论"), ExecutionPortKind.Text, true, true)]),
            ExecutionState.Succeeded,
            "完成",
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch,
            [],
            ExecutionUsage.None,
            new ExecutionOutputState(
                ExecutionOutputCache.Empty.WriteTo(
                    ExecutionOutputOrigin.Contract,
                    [new ExecutionOutputValue(new PortName("结论"), "完成")])),
            ExecutionReportView.Of(new ExecutionReportData(
                new ExecutorIdentity("executor"),
                ExecutionReportKinds.Command,
                ExecutionReportPhase.Succeeded,
                [],
                null)),
            null);

        using System.Text.Json.JsonDocument document = System.Text.Json.JsonDocument.Parse(TransportJson.ExecutionList([execution]));
        System.Text.Json.JsonElement written = document.RootElement[0];
        Assert.False(written.TryGetProperty("output", out _));
        Assert.Equal(
            "完成",
            written.GetProperty("outputs").GetProperty("contract")[0].GetProperty("text").GetString());

        ErrorOr<IReadOnlyList<ExecutionSnapshot>> parsed = ProtocolParser.Executions(
            TransportJson.ExecutionList([execution]));
        Assert.False(parsed.IsError);
        Assert.Equal("完成", parsed.Value[0].OutputValues[0].Text);
    }


    [Fact(DisplayName = "耗时报告写出后可读回小数毫秒")]
    public void ElapsedReportValueRoundTripsFractionalMilliseconds()
    {
        ExecutionSnapshot execution = new(
            new ExecutionId(7),
            new ExecutionRequest(
                new ExecutionOwnerId("task-1"),
                new ExecutionStepId("节点甲"),
                new ExecutorIdentity("executor"),
                [],
                [],
                []),
            ExecutionState.Succeeded,
            "完成",
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch,
            [],
            ExecutionUsage.None,
            ExecutionOutputState.Empty,
            ExecutionReportView.Of(new ExecutionReportData(
                new ExecutorIdentity("executor"),
                ExecutionReportKinds.Command,
                ExecutionReportPhase.Succeeded,
                [new ExecutionReportField(ExecutionReportFields.Elapsed, new ExecutionReportValue.Elapsed(TimeSpan.FromMilliseconds(12.345)))],
                null)),
            null);

        string json = TransportJson.ExecutionList([execution]);
        Assert.Contains("12.345", json, StringComparison.Ordinal);
        ErrorOr<IReadOnlyList<ExecutionSnapshot>> parsed = ProtocolParser.Executions(json);
        Assert.False(parsed.IsError);
        ExecutionReportValue.Elapsed elapsed = Assert.IsType<ExecutionReportValue.Elapsed>(
            parsed.Value[0].Report.Data!.Fields[0].Value);
        Assert.Equal(TimeSpan.FromMilliseconds(12.345), elapsed.Value);
    }

    [Fact(DisplayName = "目录名称进入路由前转义路径段")]
    public void CatalogRoutesEscapePathSegments()
    {
        Assert.Equal("POST /api/catalog/models/a%2Fb%3Fc%23d/select", ProtocolOperations.SelectModel("a/b?c#d"));
        Assert.Equal("DELETE /api/catalog/models/a%2Fb", ProtocolOperations.RemoveModel("a/b"));
        Assert.Equal("POST /api/catalog/providers/a%2Fb/key", ProtocolOperations.SetProviderKey("a/b"));
        Assert.Equal("DELETE /api/catalog/providers/a%2Fb", ProtocolOperations.RemoveProvider("a/b"));
    }

    [Fact(DisplayName = "错误体保留错误种类")]
    public void ErrorBodyCarriesErrorType()
    {
        string json = TransportJson.Error([Error.NotFound("Task.NotFound", "没有任务。")]);

        ErrorOr<IReadOnlyList<Error>> parsed = ProtocolParser.Errors(json);
        Assert.False(parsed.IsError);
        Assert.Equal(ErrorType.NotFound, Assert.Single(parsed.Value).Type);
    }

    [Fact(DisplayName = "协议版本常量存在且操作路由可拆分")]
    public void OperationsSplitIntoMethodAndPath()
    {
        Assert.True(ProtocolOperations.TrySplit(ProtocolOperations.Tasks, out string method, out string path));
        Assert.Equal("GET", method);
        Assert.Equal("/api/tasks", path);
        Assert.NotEmpty(ProtocolOperations.Version);
    }

    [Fact(DisplayName = "工具可选前缀写出后可读回")]
    public void ToolPrefixesRoundTrip()
    {
        ErrorOr<IReadOnlyList<string>> parsed = ProtocolParser.ToolPrefixes(
            TransportJson.ToolPrefixes(["mcp/files", "mcp/remote"]));

        Assert.False(parsed.IsError);
        Assert.Equal(["mcp/files", "mcp/remote"], parsed.Value);
    }
}
