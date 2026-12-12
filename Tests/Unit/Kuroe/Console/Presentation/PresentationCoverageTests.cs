using Kuroe.Console.Navigation;
using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;

namespace Kuroe.Console.Tests.Presentation;

/// <summary>呈现的其余缺口：任务列表与概览的截断标注、待处理与阻塞的省略提示、会话尾部执行的省略提示、
/// 只读页的页名与内容范围、以及没有内容时的各自提示。全程以替身与固定时钟驱动，不启动终端。</summary>
public sealed class PresentationCoverageTests
{
    private static readonly StartupSummary Summary = new("示例模型", 1, 1, 1, 1);

    [Fact(DisplayName = "任务列表的超长标题截断并标注")]
    public void Task_list_truncates_long_titles()
    {
        TaskSnapshot task = TaskSnapshots.Settled(1) with
        {
            Title = new string('题', Truncation.TitleLimit + 10),
        };

        string cell = Assert.Single(Assert.Single(TaskList.Table([task]).Rows).Cells.Skip(1).Take(1));

        Assert.Contains(Truncation.Mark, cell, StringComparison.Ordinal);
        Assert.DoesNotContain(task.Title, cell, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "概览的待处理提问与阻塞原因超长时截断并标注")]
    public void Overview_truncates_questions_and_blocks()
    {
        TaskSnapshot task = TaskSnapshots.Waiting(1, new PendingStepView(
            "节点甲",
            PendingStepKind.Approve,
            new string('问', Truncation.QuestionLimit + 5))) with
        {
            View = TaskSnapshots.View(
                [TaskSnapshots.Blocked("节点乙") with { Block = new string('堵', Truncation.BlockLimit + 5) }]),
        };

        IReadOnlyList<PageSegment> segments = TaskOverview.Segments(task, TaskSnapshots.Created);
        PageSegment.Table pending = Assert.Single(
            segments.OfType<PageSegment.Table>(),
            segment => segment.Title?.StartsWith("待处理", StringComparison.Ordinal) == true);
        PageSegment.Table blocked = Assert.Single(
            segments.OfType<PageSegment.Table>(),
            segment => segment.Title?.StartsWith("阻塞", StringComparison.Ordinal) == true);

        Assert.Contains(pending.Value.Rows, row => row.Cells[2].Contains(Truncation.Mark, StringComparison.Ordinal));
        Assert.Contains(blocked.Value.Rows, row => row.Cells[0] == "节点乙"
            && row.Cells[2].Contains(Truncation.Mark, StringComparison.Ordinal));
    }

    [Fact(DisplayName = "节点树的等待提问与阻塞原因超长时截断并标注")]
    public void Node_tree_truncates_questions_and_blocks()
    {
        TaskSnapshot task = TaskSnapshots.Waiting(1, new PendingStepView(
            "节点甲",
            PendingStepKind.Input,
            new string('问', Truncation.QuestionLimit + 5))) with
        {
            View = TaskSnapshots.View(
                [
                    TaskSnapshots.Step("节点甲", FlowItemState.Running),
                    TaskSnapshots.Blocked("节点乙") with { Block = new string('堵', Truncation.BlockLimit + 5) },
                ]),
        };

        IReadOnlyList<string> texts = PageViews.TreeTexts(TreeNodeLines.Tree(task, TaskSnapshots.Created));

        Assert.Contains(texts, text => text.Contains(Labels.Of(PendingStepKind.Input), StringComparison.Ordinal)
            && text.EndsWith(Truncation.Mark, StringComparison.Ordinal));
        Assert.Contains(texts, text => text.Contains("阻塞原因", StringComparison.Ordinal)
            && text.EndsWith(Truncation.Mark, StringComparison.Ordinal));
    }

    [Fact(DisplayName = "设置项的取值完整进入单元格，不在呈现层截断")]
    public void Setting_entries_keep_long_values()
    {
        string value = new('值', 80);
        SettingEntryView entry = new(
            "Assistant:Language",
            "回复语言",
            value,
            false);

        PageTableRow row = SettingLines.Row("助手", entry);

        Assert.Equal(value, row.Cells[2]);
        Assert.DoesNotContain(Truncation.Mark, row.Cells[2], StringComparison.Ordinal);
        Assert.Equal(SettingLines.Unset, row.Cells[3]);
    }

    [Fact(DisplayName = "会话尾部的执行过多时只显示最近一段并给省略提示")]
    public void Assistant_tails_are_cut_with_a_hint()
    {
        List<DialogueTailView> tail =
            [.. Enumerable.Range(0, AssistantLines.TailLimit + 3)
                .Select(index => new DialogueTailView($"第 {index} 轮", ExecutionState.Succeeded, []))];
        StubAssistantSessions assistant = new()
        {
            CurrentSession = StubAssistantSessions.Session("第一次对话"),
            HistoryView = new DialogueHistoryView([], tail, []),
        };

        PageDocument view = Content(assistant).Read(AssistantPath());

        Assert.Contains(PageViews.Texts(view), line => line.Text == AssistantLines.TailOmitted);
        Assert.Contains(PageViews.Texts(view), line => line.Text == $"第 {AssistantLines.TailLimit + 2} 轮");
        Assert.DoesNotContain(PageViews.Texts(view), line => line.Text == "第 0 轮");
    }

    [Fact(DisplayName = "会话列表的超长标题截断并标注")]
    public void Session_list_truncates_long_titles()
    {
        StubAssistantSessions assistant = new();
        assistant.Sessions.Add(StubAssistantSessions.Session(new string('题', Truncation.TitleLimit + 5)));
        TuiPageContent content = Content(assistant);

        PageDocument view = content.Read(AssistantPath().Append(PageNames.SessionList));

        PageLine line = Assert.Single(PageViews.Texts(view));
        Assert.Contains(Truncation.Mark, line.Text, StringComparison.Ordinal);
        Assert.Contains(AssistantLines.WaitingInput, line.Text, StringComparison.Ordinal);
        Assert.Equal(ToneTable.Of(TaskState.Running), line.Tone);
    }

    [Fact(DisplayName = "会话页空闲而任务在运行时说明在等输入，忙碌时说明正在执行")]
    public void Session_status_distinguishes_waiting_from_running()
    {
        StubAssistantSessions waiting = new() { CurrentSession = StubAssistantSessions.Session("第一次对话") };
        StubAssistantSessions busy = new()
        {
            CurrentSession = StubAssistantSessions.Session("第一次对话", busy: true),
        };

        Assert.Contains(
            PageViews.Texts(Content(waiting).Read(AssistantPath())),
            line => line.Text == $"状态：{AssistantLines.WaitingInput}");
        Assert.Contains(
            PageViews.Texts(Content(busy).Read(AssistantPath())),
            line => line.Text == $"状态：{AssistantLines.Busy}");
    }

    [Fact(DisplayName = "节点树与过程记录两页各给自我页名，内容取该任务的数据")]
    public void Read_only_pages_name_themselves()
    {
        TaskSnapshot task = TaskSnapshots.With(1, TaskState.Running, [TaskSnapshots.Step("节点甲", FlowItemState.Running)]);
        TuiPageContent content = Content(new StubAssistantSessions(), task);
        PagePath overview = PagePath.Empty
            .Append(PageNames.Root)
            .Append(PageNames.Tasks)
            .Append(PageKeys.Task(task.Id));

        PageDocument tree = content.Read(overview.Append(PageKeys.TreeNode(task.Id)));
        PageDocument recordWriter = content.Read(overview.Append(PageKeys.Records(task.Id)));

        Assert.Equal(PageNames.NodeTree, tree.Name);
        Assert.Equal(PageNames.Records, recordWriter.Name);
        Assert.Contains(PageViews.TreeTexts(tree), text => text.StartsWith("开始端口：", StringComparison.Ordinal));
        Assert.Contains(PageViews.Texts(recordWriter), line => line.Text == "还没有记录。");
        Assert.Empty(tree.Commands);
        Assert.Empty(recordWriter.Commands);
    }

    /// <summary>助手页的层级路径。</summary>
    private static PagePath AssistantPath() => PagePath.Empty.Append(PageNames.Root).Append(PageNames.Assistant);

    /// <summary>按给定段进入助手页或任务页的内容来源。</summary>
    private static TuiPageContent Content(StubAssistantSessions assistant, TaskSnapshot? task = null) => new(
        new StubTaskReader(task ?? TaskSnapshots.Settled(1)),
        Summary,
        FakeTime.At(),
        assistant,
        new StubFlowTemplates(),
        new StubFlowLibrary(),
        new StubToolCatalog(),
        new StubCatalogPort(),
        new StubSettingsPort(),
        TestPresentations.Catalog(),
        new ProcessRecordPresentationCatalog(),
        TestPageShapes.Registry());
}