using ErrorOr;
using Kuroe.Host.Ability.Runner.Approval;
using Kuroe.Host.Ability.Runner.Command;
using Kuroe.Host.Ability.Runner.File;
using Kuroe.Host.Ability.Runner.Input;
using Kuroe.Host.Ability.Runner.Llm;
using Kuroe.Host.FlowIntegration.GraphFlow.NodeExecution;
using Kuroe.Kernel.Presentation.Shared;
using Xunit;

namespace Kuroe.Host.Composition.Tests.Workflows.Presentations;

/// <summary>内置执行表现提供者的装配：六种身份各登记一次，重复身份使装配失败。</summary>
public sealed class ExecutionPresentationRegistrationTests
{
    [Fact(DisplayName = "六种内置执行器身份各登记一个提供者")]
    public void The_six_builtin_identities_are_registered_once_each()
    {
        ExecutionPresentationCatalog catalog = new();

        Assert.False(FlowExecutionPresentations.Register(catalog).IsError);

        Assert.Equal(
            [
                LlmExecutionReports.Executor,
                CommandExecutionReports.Executor,
                FileExecutionReports.ReadExecutor,
                FileExecutionReports.WriteExecutor,
                InputExecutionReports.Executor,
                ApprovalExecutionReports.Executor,
            ],
            catalog.Providers.Select(provider => provider.Executor));
    }

    [Fact(DisplayName = "重复登记同一身份使装配失败")]
    public void A_duplicate_identity_fails_the_assembly()
    {
        ExecutionPresentationCatalog catalog = new();
        Assert.False(FlowExecutionPresentations.Register(catalog).IsError);

        ErrorOr<Success> again = FlowExecutionPresentations.Register(catalog);

        Assert.True(again.IsError);
        Assert.Equal(PresentationErrorCodes.Provider, again.FirstError.Code);
        Assert.Equal(6, catalog.Providers.Count);
    }
}