using ErrorOr;
using Kuroe.Kernel.Execution.Shared.Errors;
using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Output;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.Request;
using Xunit;

namespace Kuroe.Kernel.Execution.Shared.Tests;

/// <summary>执行输出的完整性：执行请求声明的每个输出端口都必须产出，不分契约段与执行器段，也不分必填与否。</summary>
public sealed class ExecutionOutputRulesTests
{
    private static readonly ExecutionPortName Text = new("正文");
    private static readonly ExecutionPortName Signal = new("结论");
    private static readonly ExecutionPortName Optional = new("补充");

    [Fact(DisplayName = "没有输出端口时视为齐备")]
    public void A_request_without_output_ports_is_complete() =>
        Assert.False(ExecutionOutputRules.EnsureComplete(Request(), ExecutionOutputCache.Empty).IsError);

    [Fact(DisplayName = "缺端口按声明序报出")]
    public void Missing_ports_follow_the_declaration_order()
    {
        ExecutionRequest request = Request(
            Port(Text, ExecutionOutputOrigin.Contract),
            Port(Signal, ExecutionOutputOrigin.Executor),
            Port(Optional, ExecutionOutputOrigin.Contract, required: false));

        IReadOnlyList<ExecutionOutputPort> missing = ExecutionOutputRules.Missing(request, ExecutionOutputCache.Empty);

        Assert.Equal([Text, Signal, Optional], missing.Select(port => port.Name));
    }

    [Fact(DisplayName = "两段产出的端口都算已产出")]
    public void Ports_from_both_sections_count_as_produced()
    {
        ExecutionRequest request = Request(
            Port(Text, ExecutionOutputOrigin.Contract),
            Port(Signal, ExecutionOutputOrigin.Executor));
        ExecutionOutputCache cache = ExecutionOutputCache.Empty
            .WriteTo(ExecutionOutputOrigin.Contract, [new ExecutionOutputValue(Text, "正文")])
            .WriteTo(ExecutionOutputOrigin.Executor, [new ExecutionOutputValue(Signal, null)]);

        Assert.False(ExecutionOutputRules.EnsureComplete(request, cache).IsError);
        Assert.Empty(ExecutionOutputRules.Missing(request, cache));
    }

    [Fact(DisplayName = "非必填端口缺失同样算不完整")]
    public void A_missing_optional_port_is_still_incomplete()
    {
        ExecutionRequest request = Request(Port(Optional, ExecutionOutputOrigin.Contract, required: false));

        ErrorOr<Success> complete = ExecutionOutputRules.EnsureComplete(request, ExecutionOutputCache.Empty);

        Assert.True(complete.IsError);
        Assert.Equal(ExecutionErrorCodes.OutputIncomplete, complete.FirstError.Code);
        Assert.Contains(Optional.Value, complete.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "执行器端口缺失同样算不完整")]
    public void A_missing_executor_port_is_still_incomplete()
    {
        ExecutionRequest request = Request(Port(Signal, ExecutionOutputOrigin.Executor));

        ErrorOr<Success> complete = ExecutionOutputRules.EnsureComplete(request, ExecutionOutputCache.Empty);

        Assert.True(complete.IsError);
        Assert.Equal(ExecutionErrorCodes.OutputIncomplete, complete.FirstError.Code);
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
        ExecutionOutputOrigin origin,
        bool required = true) =>
        new(name, ExecutionPortKind.Text, required, false)
        {
            Origin = origin,
        };
}