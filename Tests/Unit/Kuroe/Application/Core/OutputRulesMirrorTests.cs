using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Output;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Request;
using Xunit;
using App = Kuroe.Application.Model;
using CoreOutputRules = Kuroe.Kernel.Execution.Contract.Output.ExecutionOutputRules;

namespace Kuroe.Application.Tests;

/// <summary>代码接口与内核的输出端口规则行为一致：缺失判定不能各自漂移。</summary>
public sealed class OutputRulesMirrorTests
{
    [Fact(DisplayName = "输出端口缺失判定与内核规则一致")]
    public void OutputRulesMatchTheKernelBehavior()
    {
        ExecutionPortName first = new("甲");
        ExecutionPortName second = new("乙");
        ExecutionRequest coreRequest = new(
            new ExecutionOwnerId("root"),
            new ExecutionStepId("节点"),
            new ExecutorIdentity("test"),
            [],
            [],
            [
                new ExecutionOutputPort(first, ExecutionPortKind.Text, true, true),
                new ExecutionOutputPort(second, ExecutionPortKind.Signal, false, true),
            ]);
        ExecutionOutputCache coreOutput = ExecutionOutputCache.Empty.WriteTo(
            ExecutionOutputOrigin.Contract,
            [new ExecutionOutputValue(second, "值")]);
        App.ExecutionRequest appRequest = new(
            new App.ExecutionOwnerId("root"),
            new App.ExecutionStepId("节点"),
            new App.ExecutorIdentity("test"),
            [],
            [],
            [
                new App.ExecutionOutputPort(new App.PortName("甲"), App.ExecutionPortKind.Text, true, true),
                new App.ExecutionOutputPort(new App.PortName("乙"), App.ExecutionPortKind.Signal, false, true),
            ]);
        App.ExecutionOutputCache appOutput = new App.ExecutionOutputCache().WriteTo(
            App.ExecutionOutputOrigin.Contract,
            [new App.ExecutionOutputValue(new App.PortName("乙"), "值")]);

        Assert.Equal(
            CoreOutputRules.Missing(coreRequest, coreOutput).Select(port => port.Name.Value),
            App.ExecutionOutputRules.Missing(appRequest, appOutput).Select(port => port.Name.Value));
    }
}
