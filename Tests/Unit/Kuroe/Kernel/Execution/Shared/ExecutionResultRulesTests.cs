using Kuroe.Kernel.Execution.Shared.Contract;
using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.Request;
using Xunit;

namespace Kuroe.Kernel.Execution.Shared.Tests;

/// <summary>执行结果合法性：执行器端口可以缺失，契约端口与值形状必须合法。</summary>
public sealed class ExecutionResultRulesTests
{
    private static readonly ExecutionPortName TextPort = new("文本");
    private static readonly ExecutionPortName SignalPort = new("信号");
    private static readonly ExecutionPortName ContextPort = new("上下文");

    [Fact(DisplayName = "空执行器结果合法")]
    public void Empty_executor_result_is_legal()
    {
        ExecutionRequest request = Request(Port(TextPort, ExecutionPortKind.Text, ExecutionOutputOrigin.Executor));

        var result = ExecutionResultRules.Assemble(request, ExecutionContract.Empty, ExecutionOutput.FromPorts([]));

        Assert.False(result.IsError);
        Assert.Empty(result.Value.Values);
    }

    [Fact(DisplayName = "可省略执行器端口")]
    public void Missing_executor_port_is_legal()
    {
        ExecutionRequest request = Request(
            Port(TextPort, ExecutionPortKind.Text, ExecutionOutputOrigin.Executor),
            Port(SignalPort, ExecutionPortKind.Signal, ExecutionOutputOrigin.Executor));

        var result = ExecutionResultRules.Assemble(
            request,
            ExecutionContract.Empty,
            ExecutionOutput.FromPorts([Value(TextPort, "内容")]));

        Assert.False(result.IsError);
        Assert.Single(result.Value.Values);
    }

    [Fact(DisplayName = "内容展开到执行器文本与信号端口")]
    public void Content_expands_to_executor_text_and_signal_ports()
    {
        ExecutionRequest request = Request(
            Port(TextPort, ExecutionPortKind.Text, ExecutionOutputOrigin.Executor),
            Port(SignalPort, ExecutionPortKind.Signal, ExecutionOutputOrigin.Executor),
            Port(ContextPort, ExecutionPortKind.Context, ExecutionOutputOrigin.Executor));

        var result = ExecutionResultRules.Assemble(
            request,
            ExecutionContract.Empty,
            ExecutionOutput.FromContent("命令输出"));

        Assert.False(result.IsError);
        Assert.Equal(2, result.Value.Values.Count);
        Assert.Equal("命令输出", result.Value.Values.Single(value => value.Port == TextPort).Text);
        Assert.Null(result.Value.Values.Single(value => value.Port == SignalPort).Text);
    }

    [Fact(DisplayName = "执行器不能产出契约端口")]
    public void Executor_cannot_produce_contract_port()
    {
        ExecutionRequest request = Request(Port(TextPort, ExecutionPortKind.Text, ExecutionOutputOrigin.Contract));

        var result = ExecutionResultRules.Assemble(
            request,
            ExecutionContract.Empty,
            ExecutionOutput.FromPorts([Value(TextPort, "内容")]));

        Assert.True(result.IsError);
    }

    [Fact(DisplayName = "契约不能交回执行器端口")]
    public void Contract_cannot_submit_executor_port()
    {
        ExecutionRequest request = Request(Port(TextPort, ExecutionPortKind.Text, ExecutionOutputOrigin.Executor));
        ExecutionContract contract = new(new Dictionary<ExecutionPortName, ExecutionOutputValue>
        {
            [TextPort] = Value(TextPort, "内容"),
        });

        var result = ExecutionResultRules.Assemble(request, contract, ExecutionOutput.FromPorts([]));

        Assert.True(result.IsError);
    }

    [Fact(DisplayName = "拒绝重复与未声明端口")]
    public void Duplicate_and_undeclared_ports_are_illegal()
    {
        ExecutionRequest request = Request(Port(TextPort, ExecutionPortKind.Text, ExecutionOutputOrigin.Executor));

        Assert.True(ExecutionResultRules.Assemble(
            request,
            ExecutionContract.Empty,
            ExecutionOutput.FromPorts([Value(TextPort, "一"), Value(TextPort, "二")])).IsError);
        Assert.True(ExecutionResultRules.Assemble(
            request,
            ExecutionContract.Empty,
            ExecutionOutput.FromPorts([Value(new ExecutionPortName("其他"), "内容")])).IsError);
    }

    [Fact(DisplayName = "必填契约端口缺失非法")]
    public void Missing_required_contract_port_is_illegal()
    {
        ExecutionRequest request = Request(Port(TextPort, ExecutionPortKind.Text, ExecutionOutputOrigin.Contract));

        var result = ExecutionResultRules.Assemble(request, ExecutionContract.Empty, ExecutionOutput.FromPorts([]));

        Assert.True(result.IsError);
    }

    [Fact(DisplayName = "无法完成跳过必填契约端口")]
    public void Cannot_complete_skips_required_contract_port()
    {
        ExecutionRequest request = Request(Port(TextPort, ExecutionPortKind.Text, ExecutionOutputOrigin.Contract));
        ExecutionContract contract = new(CannotComplete: new CannotCompleteReport("无法完成"));

        var result = ExecutionResultRules.Assemble(request, contract, ExecutionOutput.FromPorts([]));

        Assert.False(result.IsError);
        Assert.Empty(result.Value.Values);
    }

    [Fact(DisplayName = "Context 文本需要内容段与来源")]
    public void Context_text_requires_parts_with_source()
    {
        ExecutionRequest request = Request(Port(ContextPort, ExecutionPortKind.Context, ExecutionOutputOrigin.Executor));

        Assert.True(ExecutionResultRules.Assemble(
            request,
            ExecutionContract.Empty,
            ExecutionOutput.FromPorts([Value(ContextPort, "上下文")])).IsError);

        var legal = ExecutionResultRules.Assemble(
            request,
            ExecutionContract.Empty,
            ExecutionOutput.FromPorts(
            [
                Value(ContextPort, "上下文") with
                {
                    Parts = [new ExecutionValuePart("上下文", "来源", "source")],
                },
            ]));

        Assert.False(legal.IsError);
    }

    [Fact(DisplayName = "非触发端口不能静默")]
    public void Non_trigger_port_cannot_be_silent()
    {
        ExecutionRequest request = Request(Port(TextPort, ExecutionPortKind.Text, ExecutionOutputOrigin.Executor));

        var result = ExecutionResultRules.Assemble(
            request,
            ExecutionContract.Empty,
            ExecutionOutput.FromPorts([new ExecutionOutputValue(TextPort, "内容", Fires: false)]));

        Assert.True(result.IsError);
    }

    private static ExecutionRequest Request(params ExecutionOutputPort[] ports) =>
        new(
            new ExecutionOwnerId("task"),
            new ExecutionStepId("step"),
            new ExecutorIdentity("test.executor"),
            [],
            [],
            ports);

    private static ExecutionOutputPort Port(
        ExecutionPortName name,
        ExecutionPortKind kind,
        ExecutionOutputOrigin origin,
        bool required = true,
        bool trigger = false) =>
        new(name, kind, required, trigger)
        {
            Origin = origin,
        };

    private static ExecutionOutputValue Value(ExecutionPortName port, string? text) =>
        new(port, text);
}
