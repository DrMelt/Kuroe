using ErrorOr;
using Kuroe.Kernel.Control.Contract;
using Kuroe.Kernel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Record.Contract;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.Maf.Definition;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.FlowIntegration.Maf.Tests;

/// <summary>MAF 宿主开始输入：解析表项、合并开始输入与模板宿主端口标记。</summary>
public sealed class MafHostSubmissionTests
{
    private static readonly FlowName Name = new("流程");
    private static readonly PortName Goal = new("目标");
    private static readonly PortName TaskPath = new("任务目录");
    private const string TaskInput = "TASK_WORK_PATH";

    [Fact(DisplayName = "宿主开始输入并入提交输入")]
    public void HostStartInputsAreMergedIntoSubmission()
    {
        TestSubmission inner = new();
        MafHostSubmission submission = Submission(inner);

        ErrorOr<FlowSubmission> prepared = submission.Prepare(
            new TaskId(1),
            Name,
            new StartInputs([new StartInput(Goal, "做点事")]),
            "标题");

        Assert.False(prepared.IsError);
        StartInputs? inputs = inner.Inputs;
        Assert.NotNull(inputs);
        Assert.Equal("做点事", inputs.Text(Goal));
        Assert.Equal($"host:{TaskInput}", inputs.Text(TaskPath));
    }

    [Fact(DisplayName = "宿主提供值的开始端口不接受提交输入")]
    public void AHostBoundPortRejectsSubmissionInput()
    {
        MafHostSubmission submission = Submission(new TestSubmission());

        ErrorOr<FlowSubmission> prepared = submission.Prepare(
            new TaskId(1),
            Name,
            new StartInputs([new StartInput(TaskPath, "用户值")]),
            "标题");

        prepared.AssertErrorCode(FlowErrorCodes.TaskInput);
        Assert.Contains("由宿主提供", prepared.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "模板把宿主绑定端口标为由宿主给值")]
    public void TemplateMarksHostBoundPorts()
    {
        FlowTemplateView view = new(
            Name.Value,
            null,
            [new FlowStartPortView(TaskPath.Value, "Text", null, null, null, FlowStartKind.Content, null)],
            [],
            [],
            new FlowImplementation("maf"),
            FlowPageShapes.Block,
            []);
        MafHostTemplates templates = new(new TestTemplates(view), HostInputs());

        FlowTemplateView applied = Assert.Single(templates.All());
        FlowStartPortView port = Assert.Single(applied.StartPorts);

        Assert.Equal(FlowStartKind.Host, port.InputKind);
        Assert.Equal(TaskInput, port.HostInput);
    }

    private static MafHostSubmission Submission(IFlowSubmission inner) =>
        new(inner, new MafFlowCatalog([Definition()]), HostInputs(), new TestHostTaskStart());

    private static MafFlowDefinition Definition() =>
        new(Name, [new MafStartPort(Goal), new MafStartPort(TaskPath)], [], []);

    private static TestHostInputs HostInputs() =>
        new(new Dictionary<PortName, string> { [TaskPath] = TaskInput });

    private sealed class TestSubmission : IFlowSubmission
    {
        internal StartInputs? Inputs { get; private set; }

        public ErrorOr<FlowSubmission> Prepare(
            TaskId id,
            FlowName name,
            StartInputs inputs,
            string? title)
        {
            Inputs = inputs;

            return new FlowSubmission(
                new TestState(inputs),
                title ?? string.Empty,
                new FlowTexts(inputs.Values.ToDictionary(input => input.Port, input => input.Text)),
                null);
        }

        public ErrorOr<FlowRestore> Restore(TaskRecord record) =>
            [Error.Failure("Test.Restore", "测试不恢复。")];
    }

    private sealed class TestState(StartInputs inputs) : IFlowState
    {
        public StartInputs Inputs { get; } = inputs;
    }

    private sealed class TestHostInputs(Dictionary<PortName, string> bindings) : IHostStartInputs
    {
        public IReadOnlyDictionary<PortName, string> Bindings(FlowName flow) => bindings;

        public ErrorOr<IReadOnlyDictionary<PortName, string>> Resolve(
            FlowName flow,
            IReadOnlyList<HostStartPort> ports) => bindings;
    }

    private sealed class TestHostTaskStart : IHostTaskStart
    {
        public ErrorOr<IPortTexts> Prepare(
            TaskId id,
            IReadOnlyDictionary<PortName, string> bindings) =>
            new TestTexts(bindings.ToDictionary(pair => pair.Key, pair => $"host:{pair.Value}"));
    }

    private sealed class TestTexts(IReadOnlyDictionary<PortName, string> texts) : IPortTexts
    {
        public IReadOnlyDictionary<PortName, string> Texts { get; } = texts;

        public string? Text(PortName port) => Texts.GetValueOrDefault(port);
    }

    private sealed class TestTemplates(FlowTemplateView view) : IFlowTemplateSource
    {
        public IReadOnlyList<FlowTemplateView> All() => [view];

        public ErrorOr<FlowTemplateView> Find(FlowName name) =>
            name.Value == view.Name ? view : [Error.Validation("Test.NotFound", "测试模板不存在。")];
    }
}