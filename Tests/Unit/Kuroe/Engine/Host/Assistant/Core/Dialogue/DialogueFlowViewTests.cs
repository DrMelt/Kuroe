using Kuroe.Host.Assistant.Dialogue;
using Kuroe.Host.Assistant.Dialogue.Flow;
using Kuroe.Kernel.Control.Contract;
using Kuroe.Kernel.Execution.Contract.Record;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.Kernel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Contract;
using Xunit;

namespace Kuroe.Host.Assistant.Tests.Dialogue;

/// <summary>对话流程的视图：对话实现标识、流程属性与 Llm 执行器身份。</summary>
public sealed class DialogueFlowViewTests
{
    [Fact(DisplayName = "对话流程视图带对话实现标识")]
    public void DialogueViewCarriesDialogueImplementation()
    {
        FlowView view = DialogueFlowView.Build(new StubTask());

        Assert.Equal("dialogue", view.Implementation.Value);
    }

    [Fact(DisplayName = "对话流程的属性覆盖模型、回复语言、模式与轮次")]
    public void DialogueAttributesCoverModelLanguageModeAndRounds()
    {
        FlowView view = DialogueFlowView.Build(new StubTask());
        Dictionary<string, string> attributes = view.Attributes.ToDictionary(attribute => attribute.Name, attribute => attribute.Value);

        Assert.Equal(["model", "language", "mode", "tools", "rounds"], attributes.Keys);
        Assert.Contains("示例模型", attributes["model"], StringComparison.Ordinal);
        Assert.Equal(DialogueMode.Read.Key, attributes["mode"]);
        Assert.Equal("0", attributes["rounds"]);
    }

    [Fact(DisplayName = "对话流程的步骤取 Llm 执行器身份")]
    public void DialogueStepCarriesTheLlmExecutor()
    {
        FlowStepView step = Assert.Single(DialogueFlowView.Build(new StubTask()).Steps);

        Assert.Equal(DialogueFlow.Executor, step.Executor);
        Assert.Equal("host.ability.runner.llm", step.Executor.Value);
    }

    private sealed class StubTask : ITaskFlowView
    {
        public TaskId Id { get; } = new(1);

        public DateTimeOffset CreatedAt { get; } = DateTimeOffset.UnixEpoch;

        public DateTimeOffset LastActivityAt { get; } = DateTimeOffset.UnixEpoch;

        public StartInputs Inputs { get; } = new([]);

        public IFlowState FlowState { get; } = new DialogueFlowState(
            new StartInputs([]),
            "工作区",
            "示例模型",
            "中文",
            DialogueMode.Read);

        public string Title => "对话";

        public TaskState State => TaskState.Running;

        public TaskLifecycle Lifecycle => TaskLifecycle.Active;

        public IReadOnlyList<IExecution> Executions => [];

        public IReadOnlyList<ProcessRecordEntry> RecordEntries => [];

        public IReadOnlyList<FlowPendingStep> Pending => [];
    }
}