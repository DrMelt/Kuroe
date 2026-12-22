using Xunit;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.ErrorModel;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.TestSupport;

namespace Kuroe.Kernel.Execution.Contract.Tests;

/// <summary>执行端口的构造、请求装配、契约与产出默认行为。</summary>
public sealed class ExecutionPortTests
{
    [Fact(DisplayName = "创建时去掉端口名两侧空白")]
    public void CreateTrimsPortName()
    {
        ExecutionPortName name = ExecutionPortName.Create("  input  ").Value;

        Assert.Equal("input", name.Value);
    }

    [Fact(DisplayName = "创建拒绝空白或 at 符号")]
    public void CreateRejectsBlankOrAtSign()
    {
        ExecutionPortName.Create("   ").AssertErrorCode(ExecutionErrorCodes.Port);
        ExecutionPortName.Create("input@host").AssertErrorCode(ExecutionErrorCodes.Port);
    }

    [Fact(DisplayName = "请求保留执行端口与值")]
    public void RequestKeepsExecutionPortsAndValues()
    {
        ExecutionPortName input = new("input");
        ExecutionPortName output = new("output");
        ExecutionRequest request = new(
            new ExecutionOwnerId("task"),
            new ExecutionStepId("step"),
            new ExecutorIdentity("test.executor"),
            [new ExecutionInputPort(input, ExecutionPortKind.Text, true, null)],
            [new ExecutionInputValue(input, "hello", "start")],
            [new ExecutionOutputPort(output, ExecutionPortKind.Signal, true, true)]);

        Assert.Equal("task", request.Owner.Value);
        Assert.Equal("step", request.Step.Value);
        Assert.Equal("test.executor", request.Executor.Value);
        Assert.Equal(input, Assert.Single(request.InputPorts).Name);
        Assert.Equal("hello", Assert.Single(request.Inputs).Text);
        Assert.Equal("hello", request.Text(input));
        Assert.True(Assert.Single(request.OutputPorts).CarriesTrigger);
    }

    [Fact(DisplayName = "空契约没有输出")]
    public void ContractEmptyHasNoOutputs()
    {
        Assert.Null(ExecutionContract.Empty.Outputs);
        Assert.Null(ExecutionContract.Empty.CannotComplete);
    }

    [Fact(DisplayName = "输出值默认触发")]
    public void OutputValueFiresByDefault()
    {
        ExecutionOutputValue value = new(new ExecutionPortName("output"), "done");

        Assert.True(value.Fires);
    }

    [Fact(DisplayName = "输出可以不带端口携带内容")]
    public void OutputCanCarryContentWithoutPorts()
    {
        ExecutionOutput output = ExecutionOutput.FromContent("done");

        Assert.Equal(ExecutionOutputKind.Content, output.Kind);
        Assert.Empty(output.Values);
        Assert.Equal("done", output.Content);
    }
}
