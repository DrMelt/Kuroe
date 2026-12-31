using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Host.Ability.GitHub.Client;
using Kuroe.Host.Ability.GitHub.Configuration;
using Kuroe.Host.Ability.Runner.GitHub;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Xunit;

namespace Kuroe.Host.Ability.Node.GitHub.Tests;

/// <summary>GitHub 节点的执行器绑定。返回 GitHub 执行参数与执行器身份。</summary>
public sealed class GitHubNodeExecutionTests
{
    [Fact(DisplayName = "GitHub 节点绑定返回 GitHub 执行器身份与参数")]
    public void BindReturnsExecutorAndParameters()
    {
        GitHubNodeType node = new(new GitHubNodeParameters
        {
            Operation = GitHubOperation.ListIssues,
            Owner = "o",
            Repository = "r",
            InstallationId = 3,
            Fields = new Dictionary<string, string> { ["state"] = "closed" },
            Variables = new Dictionary<string, string> { ["state"] = "状态" },
        });

        IExecutionBinder? binder = GitHubNodeExecution.Bind(node, new FakeRunnerFactory());
        Assert.NotNull(binder);
        Assert.Equal(GitHubExecutionReports.Executor, binder.Executor);
        ExecutionParameterContext context = new(new ExecutionOwnerId("1"), new ExecutionStepId("node"), 1, 1, [], [], [], null);
        GitHubExecutionParameters parameters = Assert.IsType<GitHubExecutionParameters>(binder.Parameters(context).Value);
        Assert.Equal(GitHubOperation.ListIssues, parameters.Operation);
        Assert.Equal("o", parameters.Owner);
        Assert.Equal("r", parameters.Repository);
        Assert.Equal(3, parameters.InstallationId);
        Assert.Equal("closed", parameters.Fields["state"]);
        Assert.Equal("状态", parameters.Variables["state"]);
    }

    [Fact(DisplayName = "权限外的操作建立参数时返回错误")]
    public void PermissionOutsideGrantedRangeFails()
    {
        GitHubNodeType node = new(new GitHubNodeParameters
        {
            Operation = GitHubOperation.CreateIssue,
            Owner = "o",
            Repository = "r",
        });

        IExecutionBinder? binder = GitHubNodeExecution.Bind(
            node,
            new FakeRunnerFactory(),
            new Dictionary<string, GitHubPermissionLevel>
            {
                ["contents"] = GitHubPermissionLevel.Read,
            });
        Assert.NotNull(binder);
        ExecutionParameterContext context = new(new ExecutionOwnerId("1"), new ExecutionStepId("node"), 1, 1, [], [], [], null);
        var parameters = binder.Parameters(context);

        Assert.True(parameters.IsError);
        Assert.Contains("不在已授予的 GitHub App 权限范围内", parameters.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "非 GitHub 节点类型返回空绑定")]
    public void NonGitHubNodeReturnsNull()
    {
        INodeType other = new OtherNodeType();

        Assert.Null(GitHubNodeExecution.Bind(other, new FakeRunnerFactory()));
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
