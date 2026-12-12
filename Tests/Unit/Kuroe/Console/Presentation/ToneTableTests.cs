using Kuroe.Console.Presentation;
using Kuroe.Kernel.Execution.Shared.Records;
using Kuroe.Kernel.Execution.Shared.Notice;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;

namespace Kuroe.Console.Tests.Presentation;

/// <summary>色调语义表：状态类与层级各落到预期色调，键名与执行中同色，四个层级两两不同。</summary>
public sealed class ToneTableTests
{
    [Fact(DisplayName = "完成类状态用成功色，执行中用执行色")]
    public void Done_states_use_success_and_running_uses_running()
    {
        Assert.Equal(Tone.Success, ToneTable.Of(TaskState.Done));
        Assert.Equal(Tone.Success, ToneTable.Of(FlowItemState.Done));
        Assert.Equal(Tone.Success, ToneTable.Of(ExecutionState.Succeeded));

        Assert.Equal(Tone.Running, ToneTable.Of(TaskState.Running));
        Assert.Equal(Tone.Running, ToneTable.Of(FlowItemState.Running));
        Assert.Equal(Tone.Running, ToneTable.Of(ExecutionState.Running));
        Assert.Equal(Tone.Running, ToneTable.Of(ExecutionState.Queued));
    }

    [Fact(DisplayName = "阻塞与等待用警告色，失败用错误色")]
    public void Blocked_states_use_warning_and_failures_use_error()
    {
        Assert.Equal(Tone.Warning, ToneTable.Of(TaskState.Blocked));
        Assert.Equal(Tone.Warning, ToneTable.Of(TaskState.Paused));
        Assert.Equal(Tone.Warning, ToneTable.Of(FlowItemState.Blocked));
        Assert.Equal(Tone.Warning, ToneTable.Of(ExecutionState.Interrupted));
        Assert.Equal(Tone.Warning, ToneTable.Of(ProcessRecordLevel.Warning));
        Assert.Equal(Tone.Warning, ToneTable.Of(NoticeLevel.Warning));

        Assert.Equal(Tone.Error, ToneTable.Of(ExecutionState.Failed));
        Assert.Equal(Tone.Error, ToneTable.Of(ProcessRecordLevel.Error));
        Assert.Equal(Tone.Error, ToneTable.Of(NoticeLevel.Error));
    }

    [Fact(DisplayName = "键名与执行中同色")]
    public void Key_and_running_share_one_color()
    {
        Assert.Equal(ToneTable.ColorOf(Tone.Running), ToneTable.ColorOf(Tone.Key));
    }

    [Fact(DisplayName = "层级四档与正文两两不同")]
    public void Hierarchy_tiers_use_four_distinct_colors()
    {
        ToneColor[] tiers =
        [
            ToneTable.ColorOf(Tone.Page),
            ToneTable.ColorOf(Tone.Section),
            ToneTable.ColorOf(Tone.Menu),
            ToneTable.ColorOf(Tone.Input),
        ];

        Assert.Equal(tiers.Length, tiers.Distinct().Count());
        Assert.DoesNotContain(ToneTable.ColorOf(Tone.Normal), tiers);
    }

    [Fact(DisplayName = "菜单项与表单项标题各取独立色")]
    public void Menu_and_form_title_do_not_fall_back_to_the_body_color()
    {
        ToneColor body = ToneTable.ColorOf(Tone.Normal);

        Assert.NotEqual(body, ToneTable.ColorOf(Tone.Menu));
        Assert.NotEqual(body, ToneTable.ColorOf(Tone.Input));
        Assert.NotEqual(ToneTable.ColorOf(Tone.Section), ToneTable.ColorOf(Tone.Input));
    }

    [Fact(DisplayName = "状态名取自 InfoLabels")]
    public void State_labels_come_from_the_shared_source()
    {
        Assert.Equal(InfoLabels.Of(TaskState.Running), Labels.Of(TaskState.Running));
        Assert.Equal(InfoLabels.Of(FlowItemState.Pending), Labels.Of(FlowItemState.Pending));
        Assert.Equal(InfoLabels.Of(ExecutionState.Queued), Labels.Of(ExecutionState.Queued));
    }
}