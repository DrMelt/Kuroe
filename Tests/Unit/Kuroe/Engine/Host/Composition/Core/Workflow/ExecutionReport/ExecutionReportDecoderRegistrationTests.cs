using ErrorOr;
using Kuroe.Host.Ability.Runner.Approval;
using Kuroe.Host.Ability.Runner.Command;
using Kuroe.Host.Ability.Runner.File;
using Kuroe.Host.Ability.Runner.Input;
using Kuroe.Host.Ability.Runner.Llm;
using Kuroe.Host.FlowIntegration.GraphFlow.NodeExecution;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Composition.Tests.Workflow.ExecutionReportDecoding;

/// <summary>内置执行报告解码器的装配：六种身份各登记一次，重复身份使装配失败。</summary>
public sealed class ExecutionReportDecoderRegistrationTests
{
    [Fact(DisplayName = "六种内置执行器身份各登记一个解码器")]
    public void TheSixBuiltinIdentitiesAreRegisteredOnceEach()
    {
        ExecutionReportDecoderCatalog catalog = new();

        Assert.False(ExecutionReportDecoders.Register(catalog).IsError);

        Assert.Equal(
            [
                LlmExecutionReports.Executor,
                CommandExecutionReports.Executor,
                FileExecutionReports.ReadExecutor,
                FileExecutionReports.WriteExecutor,
                InputExecutionReports.Executor,
                ApprovalExecutionReports.Executor,
            ],
            catalog.Decoders.Select(provider => provider.Executor));
    }

    [Fact(DisplayName = "重复登记同一身份使装配失败")]
    public void ADuplicateIdentityFailsTheAssembly()
    {
        ExecutionReportDecoderCatalog catalog = new();
        Assert.False(ExecutionReportDecoders.Register(catalog).IsError);

        ErrorOr<Success> again = ExecutionReportDecoders.Register(catalog);

        again.AssertErrorCode(ExecutionReportErrorCodes.Provider);
        Assert.Equal(6, catalog.Decoders.Count);
    }
}