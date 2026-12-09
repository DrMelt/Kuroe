using System.Text.Json;
using Kuroe.Flow.Graph.Shared.RuntimeGraph.Execution;
using Kuroe.Host.Ability.Tool.Contract.Shared.Arguments;
using Kuroe.Host.Ability.Tool.Contract.Shared.Contracts;
using Kuroe.Host.Ability.Tool.Contract.Shared.Parameters;
using Kuroe.Host.Ability.Tool.Contract.Shared.Tools;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;

namespace Kuroe.Integration.Tests.Runtime.Engine;

/// <summary>执行的接口契约：需交回的产出由交回工具的参数 schema 给出，查看工具报出本轮状态，上报无法完成使本轮停驻待重新执行。</summary>
public sealed class ExecutionContractTests
{
    [Fact(DisplayName = "契约工具各自声明路径：交回工具的参数 schema 带端口，上报与查看工具不带")]
    public void Contract_tools_declare_their_own_paths()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.PortFlow);

        TaskId id = environment.Submit("目标");
        environment.Settle(id);

        IGraphExecution ported = Ported(environment);
        ITool port = environment.PortToolFor(ported.Id);
        ITool cannotComplete = environment.CannotCompleteToolFor(ported.Id);
        ITool withdraw = environment.WithdrawCannotCompleteToolFor(ported.Id);
        ITool status = environment.StatusToolFor(ported.Id);

        ITool[] tools = [port, cannotComplete, withdraw, status];

        Assert.Equal(
            [
                ContractToolPaths.Port,
                ContractToolPaths.CannotComplete,
                ContractToolPaths.WithdrawCannotComplete,
                ContractToolPaths.Status,
            ],
            tools.Select(tool => Assert.Single(tool.Functions).Definition.Path.Value));

        ToolParameter parameter = Assert.Single(Assert.Single(port.Functions).Definition.Parameters);
        JsonElement schema = SchemaOf(parameter);
        JsonElement properties = schema.GetProperty("properties");
        Assert.True(properties.TryGetProperty("结论", out _));
        Assert.True(properties.TryGetProperty("理由", out _));
        Assert.False(schema.TryGetProperty("required", out _));
        Assert.Equal(1, schema.GetProperty("minProperties").GetInt32());
        Assert.Contains("本轮执行契约状态", Assert.Single(status.Functions).Definition.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "交回回执在产出齐备时说明已齐备")]
    public void A_collected_round_receipt_reports_the_outputs_as_complete()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.PortFlow);

        TaskId id = environment.Submit("目标");
        environment.Settle(id);

        Assert.Contains(environment.Runner.Submissions,
            text => text.Contains("本轮产出已齐备。", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "上报无法完成：本轮停驻阻塞，执行记为失败，回执让撤回后再交回")]
    public void Cannot_complete_report_stops_without_asking_again()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.PortFlow);
        environment.Runner.SubmitsPorts = false;
        environment.Runner.CannotComplete = true;

        TaskId id = environment.Submit("目标");
        TaskSnapshot blocked = environment.Settle(id);

        Assert.Equal(TaskState.Blocked, blocked.State);

        IGraphExecution execution = Ported(environment);
        Assert.Equal(ExecutionState.Failed, execution.State);
        Assert.Contains("模型报告无法完成：缺少输入资料", string.Join('；', execution.Snapshot().Failures), StringComparison.Ordinal);
        Assert.Contains(environment.Runner.Submissions, text =>
            text.Contains("撤回后才能交回：端口「结论」、「理由」", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "上报无法完成后撤回：交回端口并正常收口")]
    public void Withdrawing_the_report_allows_outputs_and_success()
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
            text => text.Contains("本轮仍需交回", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "上报无法完成后未撤回：交回端口被拒绝")]
    public void Submitting_after_the_report_is_rejected()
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
    public void Reporting_after_the_outputs_is_rejected()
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
    public void Cannot_complete_report_without_a_reason_is_rejected()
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
    public void Without_a_report_the_round_settles_on_what_came_back()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.PortFlow);

        TaskId id = environment.Submit("目标");
        TaskSnapshot done = environment.Settle(id);

        Assert.Equal(TaskState.Done, done.State);
        Assert.DoesNotContain(environment.Runner.Submissions, text => text.Contains("无法完成", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "查看工具绑定执行后报出本轮的缺口与节点状态")]
    public void Status_tool_reports_the_round_contract()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.PortFlow);
        environment.Runner.SubmitsPorts = false;

        TaskId id = environment.Submit("目标");
        environment.Settle(id);

        ITool tool = environment.StatusToolFor(Ported(environment).Id);
        ToolFunction function = Assert.Single(tool.Functions);

        JsonElement data = function.Invoke(new ToolArguments(new Dictionary<string, object?>())).Value.Data;

        Assert.Equal(2, data.GetProperty("outstanding").GetArrayLength());
        Assert.Equal("Failed", data.GetProperty("state").GetString());
    }

    /// <summary>声明了输出端口的那个执行，端口相关的系统指令与工具描述都在它身上。</summary>
    private static IGraphExecution Ported(TestEnvironment environment) =>
        environment.Runner.Started.First(execution => execution.Input.OutputPorts.Count > 0);
    /// <summary>写出参数 schema 的属性对象。</summary>
    private static JsonElement SchemaOf(ToolParameter parameter)
    {
        using MemoryStream buffer = new();
        using (Utf8JsonWriter writer = new(buffer))
        {
            parameter.WriteSchema(writer);
        }

        using JsonDocument document = JsonDocument.Parse(buffer.ToArray());

        return document.RootElement.Clone();
    }
}
