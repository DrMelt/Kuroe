using ErrorOr;
using Kuroe.Kernel.Execution.Shared.Contract;
using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Report;
using Kuroe.Kernel.Execution.Shared.Request;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Kernel.Execution.Shared.Usage;
using Xunit;

namespace Kuroe.Kernel.Presentation.Shared.Tests;

/// <summary>执行表现目录：登记唯一身份，启动期校验缺失提供者，运行期解码失败返回错误。表现段只承载元素形状与语义色调。</summary>
public sealed class ExecutionPresentationCatalogTests
{
    private static readonly ExecutorIdentity First = new("test.executor.first");
    private static readonly ExecutorIdentity Second = new("test.executor.second");

    [Fact(DisplayName = "字段、文本、表格与树是表现元素的四种形状")]
    public void Section_elements_are_fields_texts_tables_and_trees()
    {
        FlowPresentationSection section = new(
            "段",
            [
                new FlowSectionElement.Field("名称", "取值"),
                new FlowSectionElement.Text(["一行", "两行"]) { Tone = FlowTone.Hint },
                new FlowSectionElement.Table(["列"], [["值"]]),
                new FlowSectionElement.Tree([new FlowSectionNode("根") { Children = [new FlowSectionNode("叶")] }]),
            ]);

        Assert.Equal("段", section.Title);
        FlowSectionElement.Field field = Assert.IsType<FlowSectionElement.Field>(section.Elements[0]);
        Assert.Equal(("名称", "取值"), (field.Name, field.Value));
        Assert.Equal(["一行", "两行"], Assert.IsType<FlowSectionElement.Text>(section.Elements[1]).Lines);
        Assert.Equal(["值"], Assert.Single(Assert.IsType<FlowSectionElement.Table>(section.Elements[2]).Rows));
        FlowSectionNode root = Assert.Single(Assert.IsType<FlowSectionElement.Tree>(section.Elements[3]).Nodes);
        Assert.Equal("叶", Assert.Single(root.Children).Label);
    }

    [Fact(DisplayName = "元素与节点的色调缺省为普通，可给出语义取值")]
    public void Tones_default_to_normal_and_carry_semantics()
    {
        Assert.Equal(FlowTone.Normal, new FlowSectionElement.Text(["文本"]).Tone);
        Assert.Equal(FlowTone.Success, new FlowSectionElement.Text(["文本"]) { Tone = FlowTone.Success }.Tone);
        Assert.Equal(FlowTone.Normal, new FlowSectionNode("节点").Tone);
        Assert.Equal(
            ["Normal", "Hint", "Warning", "Error", "Success"],
            Enum.GetValues<FlowTone>().Select(tone => tone.ToString()));
    }

    [Fact(DisplayName = "重复的执行器身份在登记期被拒绝")]
    public void Duplicate_executor_identity_is_rejected_when_registered()
    {
        ExecutionPresentationCatalog catalog = new();

        Assert.False(catalog.Register(new Provider(First, "第一")).IsError);
        ErrorOr<Success> duplicate = catalog.Register(new Provider(First, "又一个"));

        Assert.True(duplicate.IsError);
        Assert.Equal(PresentationErrorCodes.Provider, duplicate.FirstError.Code);
        Assert.Single(catalog.Providers);
    }

    [Fact(DisplayName = "启动期校验缺少提供者的执行器身份")]
    public void Startup_verification_rejects_a_missing_provider()
    {
        ExecutionPresentationCatalog catalog = new();
        catalog.Register(new Provider(First, "第一"));

        Assert.False(catalog.Verify([First]).IsError);

        ErrorOr<Success> missing = catalog.Verify([First, Second]);

        Assert.True(missing.IsError);
        Assert.Equal(PresentationErrorCodes.Provider, missing.FirstError.Code);
        Assert.Contains(Second.Value, missing.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "运行时按身份解码表现段")]
    public void Runtime_decodes_the_section_by_identity()
    {
        ExecutionPresentationCatalog catalog = new();
        catalog.Register(new Provider(First, "第一"));

        ErrorOr<FlowPresentationSection> section = catalog.Section(Snapshot(First));

        Assert.False(section.IsError);
        Assert.Equal("第一", section.Value.Title);
    }

    [Fact(DisplayName = "运行时解码失败返回错误而不退回空表现")]
    public void Runtime_returns_an_error_when_decoding_fails()
    {
        ExecutionPresentationCatalog catalog = new();
        catalog.Register(new Provider(First, "第一", failure: "坏掉的报告"));

        ErrorOr<FlowPresentationSection> failed = catalog.Section(Snapshot(First));

        Assert.True(failed.IsError);
        Assert.Equal(PresentationErrorCodes.Report, failed.FirstError.Code);
    }

    [Fact(DisplayName = "运行时不改写提供者给出的错误")]
    public void Runtime_keeps_the_error_the_provider_gives()
    {
        ExecutionPresentationCatalog catalog = new();
        catalog.Register(new Provider(First, "第一", failure: "坏掉的报告"));

        ErrorOr<FlowPresentationSection> failed = catalog.Section(Snapshot(First));

        Assert.Equal("坏掉的报告", failed.FirstError.Description);
    }

    [Fact(DisplayName = "提供者抛出异常时返回报告错误")]
    public void Runtime_turns_a_throwing_provider_into_a_report_error()
    {
        ExecutionPresentationCatalog catalog = new();
        catalog.Register(new ThrowingProvider(First));

        ErrorOr<FlowPresentationSection> failed = catalog.Section(Snapshot(First));

        Assert.True(failed.IsError);
        Assert.Equal(PresentationErrorCodes.Report, failed.FirstError.Code);
        Assert.Contains("提供者坏了", failed.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "运行时身份没有提供者时报错")]
    public void Runtime_reports_a_missing_provider()
    {
        ExecutionPresentationCatalog catalog = new();

        ErrorOr<FlowPresentationSection> missing = catalog.Section(Snapshot(Second));

        Assert.True(missing.IsError);
        Assert.Equal(PresentationErrorCodes.Provider, missing.FirstError.Code);
    }

    private static ExecutionSnapshot Snapshot(ExecutorIdentity executor) =>
        new(
            new ExecutionId(1),
            new ExecutionRequest(
                new ExecutionOwnerId("root"),
                new ExecutionStepId("节点甲"),
                executor,
                [],
                [],
                []),
            ExecutionState.Succeeded,
            string.Empty,
            new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            null,
            null,
            [],
            [],
            ExecutionUsage.None,
            null,
            ExecutionContract.Empty,
            null,
            ExecutionReport.NotRecorded(executor),
            null);

    private sealed class Provider(ExecutorIdentity executor, string title, string? failure = null)
        : IExecutionPresentationProvider
    {
        public ExecutorIdentity Executor => executor;

        public ErrorOr<FlowPresentationSection> Section(ExecutionSnapshot snapshot) =>
            failure is null
                ? new FlowPresentationSection(title, [])
                : Error.Failure(PresentationErrorCodes.Report, failure);
    }

    private sealed class ThrowingProvider(ExecutorIdentity executor) : IExecutionPresentationProvider
    {
        public ExecutorIdentity Executor => executor;

        public ErrorOr<FlowPresentationSection> Section(ExecutionSnapshot snapshot) =>
            throw new InvalidOperationException("提供者坏了");
    }
}