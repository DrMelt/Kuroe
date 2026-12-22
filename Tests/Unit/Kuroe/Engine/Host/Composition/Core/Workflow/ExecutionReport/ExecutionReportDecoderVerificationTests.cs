using ErrorOr;
using Kuroe.Host.Ability.Runner.Llm;
using Kuroe.Host.FlowIntegration.GraphFlow.NodeExecution;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.Kernel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Composition.Tests.Workflow.ExecutionReportDecoding;

/// <summary>流程装配处的执行报告解码目录校验：按全部模板步骤的执行器身份校验，缺解码器时一次给出全部缺失身份并让装配失败，
/// 不补默认解码器，也不跳过未识别身份。</summary>
public sealed class ExecutionReportDecoderVerificationTests
{
    private static readonly ExecutorIdentity UnknownFirst = new("test.executor.unknown.first");
    private static readonly ExecutorIdentity UnknownSecond = new("test.executor.unknown.second");

    [Fact(DisplayName = "缺解码器时一次给出全部缺失身份并使装配失败")]
    public void EveryMissingIdentityIsReportedOnce()
    {
        ExecutionReportDecoderCatalog catalog = Registered();
        IReadOnlyList<FlowTemplateView> templates =
        [
            Template(UnknownFirst, UnknownSecond),
            Template(UnknownFirst),
        ];

        ErrorOr<Success> verified = ExecutionReportDecoders.Verify(catalog, templates);

        verified.AssertErrorCode(ExecutionReportErrorCodes.Provider);
        Error error = Assert.Single(verified.ErrorsOrEmptyList);
        Assert.Equal(ExecutionReportErrorCodes.Provider, error.Code);
        Assert.Contains(UnknownFirst.Value, error.Description, StringComparison.Ordinal);
        Assert.Contains(UnknownSecond.Value, error.Description, StringComparison.Ordinal);
        Assert.DoesNotContain("host.ability.runner.llm", error.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "校验不补默认解码器也不跳过未识别身份")]
    public void VerificationNeitherAddsProvidersNorSkipsUnknownIdentities()
    {
        ExecutionReportDecoderCatalog catalog = Registered();
        int before = catalog.Decoders.Count;

        ExecutionReportDecoders.Verify(catalog, [Template(UnknownFirst)])
            .AssertErrorCode(ExecutionReportErrorCodes.Provider);
        Assert.Equal(before, catalog.Decoders.Count);
        Assert.DoesNotContain(catalog.Decoders, provider => provider.Executor == UnknownFirst);
        catalog.Decode(Snapshot(UnknownFirst)).AssertErrorCode(ExecutionReportErrorCodes.Provider);
    }

    [Fact(DisplayName = "全部步骤身份都有解码器时校验通过")]
    public void VerificationPassesWhenEveryStepHasAProvider()
    {
        ExecutionReportDecoderCatalog catalog = Registered();

        Assert.False(ExecutionReportDecoders.Verify(
            catalog,
            [Template(LlmExecutionReports.Executor)]).IsError);
    }

    /// <summary>登记了 Llm 解码器的执行解码目录。</summary>
    private static ExecutionReportDecoderCatalog Registered()
    {
        ExecutionReportDecoderCatalog catalog = new();
        catalog.Register(new LlmExecutionReportDecoder());

        return catalog;
    }

    /// <summary>占位执行快照，只用来取执行器身份。</summary>
    /// <param name="executor">执行器身份。</param>
    private static ExecutionSnapshot Snapshot(ExecutorIdentity executor) =>
        ExecutionSnapshots.With(
            executor,
            ExecutionData.Empty);

    /// <summary>按给定的步骤执行器身份构造一张模板，模板的其余字段取固定值。</summary>
    /// <param name="executors">步骤执行器身份。</param>
    private static FlowTemplateView Template(params ExecutorIdentity[] executors) =>
        new(
            "示例",
            null,
            [],
            [
                .. executors.Select((executor, index) => new FlowStepView(
                    $"步骤{index}",
                    $"步骤{index}",
                    "Llm",
                    FlowItemState.Pending,
                    [],
                    [],
                    [],
                    FlowStepView.DefaultMaxExecutions,
                    executor)),
            ],
            [],
            new FlowImplementation("graph"));
}