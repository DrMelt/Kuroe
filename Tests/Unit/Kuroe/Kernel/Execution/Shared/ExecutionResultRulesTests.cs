using Kuroe.Kernel.Execution.Shared.Contract;
using Kuroe.Kernel.Execution.Shared.Errors;
using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.Request;
using Xunit;

namespace Kuroe.Kernel.Execution.Shared.Tests;

/// <summary>执行结果装配：执行请求声明的每个输出端口都必须产出，缺失按输出不完整报错；端口、产出方与值形状仍须合法。</summary>
public sealed class ExecutionResultRulesTests
{
    private static readonly ExecutionPortName TextPort = new("文本");
    private static readonly ExecutionPortName SignalPort = new("信号");
    private static readonly ExecutionPortName ContextPort = new("上下文");

    [Fact(DisplayName = "没有输出端口时装配出空结果")]
    public void A_request_without_output_ports_assembles_an_empty_result()
    {
        var result = ExecutionResultRules.Assemble(Request(), ExecutionContract.Empty, ExecutionOutput.FromPorts([]));

        Assert.False(result.IsError);
        Assert.Empty(result.Value.Values);
    }

    [Fact(DisplayName = "执行器端口缺失按输出不完整报错")]
    public void A_missing_executor_port_reports_incomplete_output()
    {
        ExecutionRequest request = Request(
            Port(TextPort, ExecutionPortKind.Text, ExecutionOutputOrigin.Executor),
            Port(SignalPort, ExecutionPortKind.Signal, ExecutionOutputOrigin.Executor));

        var result = ExecutionResultRules.Assemble(
            request,
            ExecutionContract.Empty,
            ExecutionOutput.FromPorts([Value(TextPort, "内容")]));

        Assert.True(result.IsError);
        Assert.Equal(ExecutionErrorCodes.OutputIncomplete, result.FirstError.Code);
        Assert.Contains(SignalPort.Value, result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "全部执行器端口齐备时装配成功")]
    public void A_complete_executor_result_assembles()
    {
        ExecutionRequest request = Request(
            Port(TextPort, ExecutionPortKind.Text, ExecutionOutputOrigin.Executor),
            Port(SignalPort, ExecutionPortKind.Signal, ExecutionOutputOrigin.Executor));

        var result = ExecutionResultRules.Assemble(
            request,
            ExecutionContract.Empty,
            ExecutionOutput.FromPorts([Value(TextPort, "内容"), new ExecutionOutputValue(SignalPort, null)]));

        Assert.False(result.IsError);
        Assert.Equal(2, result.Value.Values.Count);
    }

    [Fact(DisplayName = "内容展开到执行器文本与信号端口，无法覆盖的 Context 端口按缺失报错")]
    public void Content_expands_to_text_and_signal_ports_and_leaves_context_missing()
    {
        ExecutionRequest request = Request(
            Port(TextPort, ExecutionPortKind.Text, ExecutionOutputOrigin.Executor),
            Port(SignalPort, ExecutionPortKind.Signal, ExecutionOutputOrigin.Executor),
            Port(ContextPort, ExecutionPortKind.Context, ExecutionOutputOrigin.Executor));

        var result = ExecutionResultRules.Assemble(
            request,
            ExecutionContract.Empty,
            ExecutionOutput.FromContent("命令输出"));

        Assert.True(result.IsError);
        Assert.Equal(ExecutionErrorCodes.OutputIncomplete, result.FirstError.Code);
        Assert.Contains(ContextPort.Value, result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "内容展开覆盖全部承载内容的执行器端口")]
    public void Content_expands_to_every_content_bearing_executor_port()
    {
        ExecutionRequest request = Request(
            Port(TextPort, ExecutionPortKind.Text, ExecutionOutputOrigin.Executor),
            Port(SignalPort, ExecutionPortKind.Signal, ExecutionOutputOrigin.Executor));

        var result = ExecutionResultRules.Assemble(
            request,
            ExecutionContract.Empty,
            ExecutionOutput.FromContent("命令输出"));

        Assert.False(result.IsError);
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
        Assert.Equal(ExecutionErrorCodes.Contract, result.FirstError.Code);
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
        Assert.Equal(ExecutionErrorCodes.Contract, result.FirstError.Code);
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

    [Fact(DisplayName = "契约端口缺失同样按输出不完整报错，不区分必填与否")]
    public void A_missing_contract_port_reports_incomplete_output_regardless_of_required()
    {
        ExecutionRequest request = Request(
            Port(TextPort, ExecutionPortKind.Text, ExecutionOutputOrigin.Contract, required: false));

        var result = ExecutionResultRules.Assemble(request, ExecutionContract.Empty, ExecutionOutput.FromPorts([]));

        Assert.True(result.IsError);
        Assert.Equal(ExecutionErrorCodes.OutputIncomplete, result.FirstError.Code);
        Assert.Contains(TextPort.Value, result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "无法完成跳过端口齐备校验")]
    public void Cannot_complete_skips_the_completeness_check()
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

        var illegal = ExecutionResultRules.Assemble(
            request,
            ExecutionContract.Empty,
            ExecutionOutput.FromPorts([Value(ContextPort, "上下文")]));

        Assert.True(illegal.IsError);
        Assert.Equal(ExecutionErrorCodes.Contract, illegal.FirstError.Code);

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
        Assert.Equal(ExecutionErrorCodes.Contract, result.FirstError.Code);
    }

    [Fact(DisplayName = "执行器产出展开只接受执行器端口并校验值形状")]
    public void Expanding_executor_outputs_validates_values()
    {
        ExecutionRequest request = Request(
            Port(TextPort, ExecutionPortKind.Text, ExecutionOutputOrigin.Executor),
            Port(SignalPort, ExecutionPortKind.Signal, ExecutionOutputOrigin.Executor));

        var expanded = ExecutionResultRules.ExpandExecutor(
            request,
            ExecutionOutput.FromPorts([Value(TextPort, "内容"), new ExecutionOutputValue(SignalPort, null)]));

        Assert.False(expanded.IsError);
        Assert.Equal(2, expanded.Value.Count);

        Assert.True(ExecutionResultRules.ExpandExecutor(
            request,
            ExecutionOutput.FromPorts([new ExecutionOutputValue(SignalPort, "带文本")])).IsError);
        Assert.True(ExecutionResultRules.ExpandExecutor(
            request,
            ExecutionOutput.FromPorts([Value(new ExecutionPortName("其他"), "内容")])).IsError);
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