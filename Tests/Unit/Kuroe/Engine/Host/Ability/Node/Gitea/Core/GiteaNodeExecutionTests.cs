using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Host.Ability.Gitea.Client;
using Kuroe.Host.Ability.Runner.Gitea;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Xunit;

namespace Kuroe.Host.Ability.Node.Gitea.Tests;

/// <summary>Gitea 节点的执行器绑定。返回 Gitea 执行参数与执行器身份。</summary>
public sealed class GiteaNodeExecutionTests
{
    [Fact(DisplayName = "Gitea 节点绑定返回 Gitea 执行器身份与参数")]
    public void BindReturnsExecutorAndParameters()
    {
        GiteaNodeType node = new(new GiteaNodeParameters
        {
            Operation = GiteaOperation.ListIssues,
            Owner = "acme",
            Repository = "app",
            Fields = new Dictionary<string, string> { ["state"] = "closed" },
            Variables = new Dictionary<string, string> { ["state"] = "状态" },
        });

        IExecutionBinder? binder = GiteaNodeExecution.Bind(node, new FakeRunnerFactory());
        Assert.NotNull(binder);
        Assert.Equal(GiteaExecutionReports.Executor, binder.Executor);
        ExecutionParameterContext context = new(new ExecutionOwnerId("1"), new ExecutionStepId("node"), 1, 1, [], [], [], null);
        GiteaExecutionParameters parameters = Assert.IsType<GiteaExecutionParameters>(binder.Parameters(context).Value);
        Assert.Equal(GiteaOperation.ListIssues, parameters.Operation);
        Assert.Equal("acme", parameters.Owner);
        Assert.Equal("app", parameters.Repository);
        Assert.Equal("closed", parameters.Fields["state"]);
        Assert.Equal("状态", parameters.Variables["state"]);
    }

    [Fact(DisplayName = "非 Gitea 节点类型返回空绑定")]
    public void NonGiteaNodeReturnsNull()
    {
        INodeType other = new OtherNodeType();

        Assert.Null(GiteaNodeExecution.Bind(other, new FakeRunnerFactory()));
    }

    private sealed class FakeRunnerFactory : IExecutionRunnerFactory
    {
        public IExecutionRunner Create(IExecutionParameters parameters, IExecutionRequestEntry requests) =>
            throw new NotSupportedException();
    }

    private sealed class OtherNodeType : INodeType
    {
        public NodeKind Kind => new("Other");

        public NodeTypeShape Shape => new();

        public NodeOutputOrigin OutputOrigin(Port port) => default;
    }
}
