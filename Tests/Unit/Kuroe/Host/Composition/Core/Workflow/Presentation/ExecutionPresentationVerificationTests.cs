using ErrorOr;
using Kuroe.Host.Ability.Runner.Llm;
using Kuroe.Host.FlowIntegration.GraphFlow.NodeExecution;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.Kernel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Composition.Tests.Workflow.Presentation;

/// <summary>流程装配处的表现目录校验：按全部模板步骤的执行器身份校验，缺提供者时一次给出全部缺失身份并让装配失败，
/// 不补默认提供者，也不跳过未识别身份。</summary>
public sealed class ExecutionPresentationVerificationTests
{
    private static readonly ExecutorIdentity UnknownFirst = new("test.executor.unknown.first");
    private static readonly ExecutorIdentity UnknownSecond = new("test.executor.unknown.second");

    [Fact(DisplayName = "缺提供者时一次给出全部缺失身份并使装配失败")]
    public void EveryMissingIdentityIsReportedOnce()
    {
        ExecutionPresentationCatalog catalog = Registered();
        IReadOnlyList<FlowTemplateView> templates =
        [
            Template(UnknownFirst, UnknownSecond),
            Template(UnknownFirst),
        ];

        ErrorOr<Success> verified = FlowExecutionPresentations.Verify(catalog, templates);

        verified.AssertErrorCode(PresentationErrorCodes.Provider);
        Error error = Assert.Single(verified.ErrorsOrEmptyList);
        Assert.Equal(PresentationErrorCodes.Provider, error.Code);
        Assert.Contains(UnknownFirst.Value, error.Description, StringComparison.Ordinal);
        Assert.Contains(UnknownSecond.Value, error.Description, StringComparison.Ordinal);
        Assert.DoesNotContain("host.ability.runner.llm", error.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "校验不补默认提供者也不跳过未识别身份")]
    public void VerificationNeitherAddsProvidersNorSkipsUnknownIdentities()
    {
        ExecutionPresentationCatalog catalog = Registered();
        int before = catalog.Providers.Count;

        FlowExecutionPresentations.Verify(catalog, [Template(UnknownFirst)])
            .AssertErrorCode(PresentationErrorCodes.Provider);
        Assert.Equal(before, catalog.Providers.Count);
        Assert.DoesNotContain(catalog.Providers, provider => provider.Executor == UnknownFirst);
        catalog.Section(Snapshot(UnknownFirst)).AssertErrorCode(PresentationErrorCodes.Provider);
    }

    [Fact(DisplayName = "全部步骤身份都有提供者时校验通过")]
    public void VerificationPassesWhenEveryStepHasAProvider()
    {
        ExecutionPresentationCatalog catalog = Registered();

        Assert.False(FlowExecutionPresentations.Verify(
            catalog,
            [Template(LlmExecutionReports.Executor)]).IsError);
    }

    /// <summary>登记了 Llm 提供者的执行表现目录。</summary>
    private static ExecutionPresentationCatalog Registered()
    {
        ExecutionPresentationCatalog catalog = new();
        catalog.Register(new LlmExecutionPresentationProvider());

        return catalog;
    }

    /// <summary>占位执行快照，只用来取执行器身份。</summary>
    /// <param name="executor">执行器身份。</param>
    private static ExecutionSnapshot Snapshot(ExecutorIdentity executor) =>
        ExecutionSnapshots.With(
            executor,
            ExecutionReport.NotRecorded(executor));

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
            new FlowImplementation("graph"),
            FlowPageShapes.Block,
            []);
}