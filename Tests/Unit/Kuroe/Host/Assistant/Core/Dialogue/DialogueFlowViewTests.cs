using Kuroe.Host.Assistant.Dialogue;
using Kuroe.Host.Assistant.Dialogue.Flow;
using Kuroe.Kernel.Control.Shared;
using Kuroe.Kernel.Execution.Shared.Journal;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;

namespace Kuroe.Host.Assistant.Tests.Dialogue;

/// <summary>对话流程的视图：对话页面形态、对话表现段与 Llm 执行器身份。</summary>
public sealed class DialogueFlowViewTests
{
    [Fact(DisplayName = "对话流程视图取对话页面形态与对话实现标识")]
    public void Dialogue_view_carries_chat_page_and_dialogue_implementation()
    {
        FlowView view = DialogueFlowView.Build(new StubTask());

        Assert.Equal("dialogue", view.Implementation.Value);
        Assert.Equal(FlowPageShapes.Chat, view.Page);
    }

    [Fact(DisplayName = "对话流程的表现段覆盖模型、回复语言、模式与轮次")]
    public void Dialogue_sections_cover_model_language_mode_and_rounds()
    {
        FlowView view = DialogueFlowView.Build(new StubTask());

        FlowPresentationSection section = Assert.Single(view.Sections);
        string[] names = [.. section.Elements.Select(element => Assert.IsType<FlowSectionElement.Field>(element).Name)];

        Assert.Equal(["模型", "回复语言", "模式", "轮次"], names);
        Assert.Contains("示例模型", FieldText(section, "模型"), StringComparison.Ordinal);
        Assert.Equal(DialogueMode.Read.DisplayName, FieldText(section, "模式"));
    }

    [Fact(DisplayName = "对话流程的步骤取 Llm 执行器身份")]
    public void Dialogue_step_carries_the_llm_executor()
    {
        FlowStepView step = Assert.Single(DialogueFlowView.Build(new StubTask()).Steps);

        Assert.Equal(DialogueFlow.Executor, step.Executor);
        Assert.Equal("host.ability.runner.llm", step.Executor.Value);
    }

    private static string FieldText(FlowPresentationSection section, string name) =>
        section.Elements
            .OfType<FlowSectionElement.Field>()
            .Single(field => field.Name == name)
            .Value;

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

        public IReadOnlyList<JournalEntry> JournalEntries => [];

        public int DroppedJournal => 0;

        public IReadOnlyList<FlowPendingStep> Pending => [];
    }
}