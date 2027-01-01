using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Host.Ability.GitLab.Client;
using Kuroe.Host.Ability.Runner.GitLab;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Xunit;

namespace Kuroe.Host.Ability.Node.GitLab.Tests;

/// <summary>GitLab 节点的执行器绑定。返回 GitLab 执行参数与执行器身份。</summary>
public sealed class GitLabNodeExecutionTests
{
    [Fact(DisplayName = "GitLab 节点绑定返回 GitLab 执行器身份与参数")]
    public void BindReturnsExecutorAndParameters()
    {
        GitLabNodeType node = new(new GitLabNodeParameters
        {
            Operation = GitLabOperation.ListIssues,
            Namespace = "group",
            Project = "project",
            Fields = new Dictionary<string, string> { ["state"] = "closed" },
            Variables = new Dictionary<string, string> { ["state"] = "状态" },
        });

        IExecutionBinder? binder = GitLabNodeExecution.Bind(node, new FakeRunnerFactory());
        Assert.NotNull(binder);
        Assert.Equal(GitLabExecutionReports.Executor, binder.Executor);
        ExecutionParameterContext context = new(new ExecutionOwnerId("1"), new ExecutionStepId("node"), 1, 1, [], [], [], null);
        GitLabExecutionParameters parameters = Assert.IsType<GitLabExecutionParameters>(binder.Parameters(context).Value);
        Assert.Equal(GitLabOperation.ListIssues, parameters.Operation);
        Assert.Equal("group", parameters.Namespace);
        Assert.Equal("project", parameters.Project);
        Assert.Equal("closed", parameters.Fields["state"]);
        Assert.Equal("状态", parameters.Variables["state"]);
    }

    [Fact(DisplayName = "非 GitLab 节点类型返回空绑定")]
    public void NonGitLabNodeReturnsNull()
    {
        INodeType other = new OtherNodeType();

        Assert.Null(GitLabNodeExecution.Bind(other, new FakeRunnerFactory()));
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
