using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Host.Ability.Forgejo.Client;
using Kuroe.Host.Ability.Forgejo.Configuration;
using Kuroe.Host.Ability.Runner.Forgejo;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Xunit;

namespace Kuroe.Host.Ability.Node.Forgejo.Tests;

/// <summary>Forgejo 节点的执行器绑定。返回 Forgejo 执行参数与执行器身份。</summary>
public sealed class ForgejoNodeExecutionTests
{
    [Fact(DisplayName = "Forgejo 节点绑定返回 Forgejo 执行器身份与参数")]
    public void BindReturnsExecutorAndParameters()
    {
        ForgejoNodeType node = new(new ForgejoNodeParameters
        {
            Operation = ForgejoOperation.ListIssues,
            Owner = "acme",
            Repository = "app",
            Fields = new Dictionary<string, string> { ["state"] = "closed" },
            Variables = new Dictionary<string, string> { ["state"] = "状态" },
        });

        IExecutionBinder? binder = ForgejoNodeExecution.Bind(node, new FakeRunnerFactory());
        Assert.NotNull(binder);
        Assert.Equal(ForgejoExecutionReports.Executor, binder.Executor);
        ExecutionParameterContext context = new(new ExecutionOwnerId("1"), new ExecutionStepId("node"), 1, 1, [], [], [], null);
        ForgejoExecutionParameters parameters = Assert.IsType<ForgejoExecutionParameters>(binder.Parameters(context).Value);
        Assert.Equal(ForgejoOperation.ListIssues, parameters.Operation);
        Assert.Equal("acme", parameters.Owner);
        Assert.Equal("app", parameters.Repository);
        Assert.Equal("closed", parameters.Fields["state"]);
        Assert.Equal("状态", parameters.Variables["state"]);
    }

    [Fact(DisplayName = "权限外的操作建立参数时返回错误")]
    public void PermissionOutsideGrantedRangeFails()
    {
        ForgejoNodeType node = new(new ForgejoNodeParameters
        {
            Operation = ForgejoOperation.CreateIssue,
            Owner = "acme",
            Repository = "app",
        });

        IExecutionBinder? binder = ForgejoNodeExecution.Bind(
            node,
            new FakeRunnerFactory(),
            new Dictionary<string, ForgejoPermissionLevel>
            {
                ["issue"] = ForgejoPermissionLevel.Read,
            });
        Assert.NotNull(binder);
        ExecutionParameterContext context = new(new ExecutionOwnerId("1"), new ExecutionStepId("node"), 1, 1, [], [], [], null);
        var parameters = binder.Parameters(context);

        Assert.True(parameters.IsError);
        Assert.Contains("不在已授予的 Forgejo 权限范围内", parameters.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "非 Forgejo 节点类型返回空绑定")]
    public void NonForgejoNodeReturnsNull()
    {
        INodeType other = new OtherNodeType();

        Assert.Null(ForgejoNodeExecution.Bind(other, new FakeRunnerFactory()));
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
