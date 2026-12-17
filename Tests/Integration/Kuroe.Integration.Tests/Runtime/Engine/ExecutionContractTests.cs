using System.Text.Json;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Execution;
using Kuroe.Host.Ability.Tool.Surface.Contract.Argument;
using Kuroe.Host.Ability.Tool.Surface.Contract.Catalog;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Kernel.Execution.Contract.ErrorModel;
using Kuroe.Kernel.TaskModel.Contract;
using Xunit;

namespace Kuroe.Integration.Tests.Runtime.Engine;

/// <summary>执行的接口契约：需交回的产出由交回工具的参数 schema 给出，查看工具报出本轮状态，上报无法完成使本轮停驻待重新执行。</summary>
public sealed class ExecutionContractTests
{
    [Fact(DisplayName = "契约工具各自声明路径：交回工具的参数 schema 带端口，上报与查看工具不带")]
    public void ContractToolsDeclareTheirOwnPaths()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.PortFlow);

        TaskId id = environment.Submit("目标");
        environment.Settle(id);

        IGraphExecution ported = Ported(environment);
        ToolFunction port = environment.PortToolFor(ported.Id);
        ToolFunction cannotComplete = environment.CannotCompleteToolFor(ported.Id);
        ToolFunction withdraw = environment.WithdrawCannotCompleteToolFor(ported.Id);
        ToolFunction status = environment.StatusToolFor(ported.Id);

        ToolFunction[] tools = [port, cannotComplete, withdraw, status];

        Assert.Equal(
            [
                ContractToolPaths.Port,
                ContractToolPaths.CannotComplete,
                ContractToolPaths.WithdrawCannotComplete,
                ContractToolPaths.Status,
            ],
            tools.Select(tool => tool.Definition.Path.Value));

        JsonElement schema = PortSchema(port.Definition);
        JsonElement properties = schema.GetProperty("properties");
        Assert.True(properties.TryGetProperty("结论", out _));
        Assert.True(properties.TryGetProperty("理由", out _));
        Assert.False(schema.TryGetProperty("required", out _));
        Assert.Equal(1, schema.GetProperty("minProperties").GetInt32());
        Assert.Contains("本轮执行契约状态", status.Definition.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "交回回执在产出齐备时说明已齐备")]
    public void ACollectedRoundReceiptReportsTheOutputsAsComplete()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.PortFlow);

        TaskId id = environment.Submit("目标");
        environment.Settle(id);

        Assert.Contains(environment.Runner.Submissions,
            text => text.Contains("\"nextAction\":\"complete\"", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "上报无法完成：本轮停驻阻塞，执行记为失败，回执让撤回后再交回")]
    public void CannotCompleteReportStopsWithoutAskingAgain()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.PortFlow);
        environment.Runner.SubmitsPorts = false;
        environment.Runner.CannotComplete = true;

        TaskId id = environment.Submit("目标");
        TaskSnapshot blocked = environment.Settle(id);

        Assert.Equal(TaskState.Blocked, blocked.State);

        IGraphExecution execution = Ported(environment);
        Assert.Equal(ExecutionState.Failed, execution.State);
        Assert.Contains(
            execution.Snapshot().Failures,
            failure => failure.Code == ExecutionErrorCodes.CannotComplete
                && failure.Message == "模型报告无法完成：缺少输入资料");
        Assert.Contains(environment.Runner.Submissions, text =>
            text.Contains("\"nextAction\":\"withdraw\"", StringComparison.Ordinal));
        Assert.Contains(environment.Runner.Submissions, text =>
            text.Contains("\"outstanding\":[\"结论\",\"理由\"]", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "上报无法完成后撤回：交回端口并正常收口")]
    public void WithdrawingTheReportAllowsOutputsAndSuccess()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.PortFlow);
        environment.Runner.CannotComplete = true;
        environment.Runner.ReportsBeforeSubmitting = true;
        environment.Runner.WithdrawsCannotComplete = true;

        TaskId id = environment.Submit("目标");
        TaskSnapshot done = environment.Settle(id);

        Assert.Equal(TaskState.Done, done.State);

        IGraphExecution execution = Ported(environment);
        Assert.Equal(ExecutionState.Succeeded, execution.State);
        Assert.Contains(environment.Runner.Submissions,
            text => text.Contains("\"nextAction\":\"submit\"", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "上报无法完成后未撤回：交回端口被拒绝")]
    public void SubmittingAfterTheReportIsRejected()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.PortFlow);
        environment.Runner.CannotComplete = true;
        environment.Runner.ReportsBeforeSubmitting = true;

        TaskId id = environment.Submit("目标");
        TaskSnapshot blocked = environment.Settle(id);

        Assert.Equal(TaskState.Blocked, blocked.State);
        Assert.Contains(environment.Runner.Submissions,
            text => text.Contains("撤回后才能交回端口产出", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "已交回端口后上报无法完成被拒绝")]
    public void ReportingAfterTheOutputsIsRejected()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.PortFlow);
        environment.Runner.CannotComplete = true;
        environment.Runner.ReportsOnPortNodesOnly = true;

        TaskId id = environment.Submit("目标");
        TaskSnapshot done = environment.Settle(id);

        Assert.Equal(TaskState.Done, done.State);
        Assert.Contains(environment.Runner.Submissions,
            text => text.Contains("不能上报无法完成", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "上报无法完成必须给出原因，缺原因时按拒绝交回，本轮照常收口")]
    public void CannotCompleteReportWithoutAReasonIsRejected()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.PortFlow);
        environment.Runner.CannotComplete = true;
        environment.Runner.CannotCompleteReason = " ";

        TaskId id = environment.Submit("目标");
        TaskSnapshot done = environment.Settle(id);

        Assert.Equal(TaskState.Done, done.State);
        Assert.Contains(environment.Runner.Submissions,
            text => text.Contains("上报无法完成时必须给出原因", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "不上报任何内容时，本轮按交回的产出收口")]
    public void WithoutAReportTheRoundSettlesOnWhatCameBack()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.PortFlow);

        TaskId id = environment.Submit("目标");
        TaskSnapshot done = environment.Settle(id);

        Assert.Equal(TaskState.Done, done.State);
        Assert.DoesNotContain(environment.Runner.Submissions, text => text.Contains("无法完成", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "查看工具绑定执行后报出本轮的缺口与节点状态")]
    public void StatusToolReportsTheRoundContract()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.PortFlow);
        environment.Runner.SubmitsPorts = false;

        TaskId id = environment.Submit("目标");
        environment.Settle(id);

        ToolFunction function = environment.StatusToolFor(Ported(environment).Id);

        JsonElement data = function.Invoke(new ToolCallArguments(new Dictionary<string, object?>())).Value.Data;

        Assert.Equal(2, data.GetProperty("outstanding").GetArrayLength());
        Assert.Equal("Failed", data.GetProperty("state").GetString());
    }

    /// <summary>声明了输出端口的那个执行，端口相关的系统指令与工具描述都在它身上。</summary>
    private static IGraphExecution Ported(TestEnvironment environment) =>
        environment.Runner.Started.First(execution => execution.Input.OutputPorts.Count > 0);
    /// <summary>取端口对象的 schema。</summary>
    private static JsonElement PortSchema(ToolDefinition definition) =>
        definition.InputSchema.Json.GetProperty("properties").GetProperty("valuesJson");
}
