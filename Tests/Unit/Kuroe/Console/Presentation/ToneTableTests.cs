using Kuroe.Console.Presentation;
using Kuroe.Kernel.Execution.Contract.Record;
using Kuroe.Kernel.Execution.Contract.Notice;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.Kernel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Contract;
using Xunit;

namespace Kuroe.Console.Tests.Presentation;

/// <summary>色调语义表：状态类与层级各落到预期色调，键名与执行中同色，四个层级两两不同。</summary>
public sealed class ToneTableTests
{
    [Fact(DisplayName = "完成类状态用成功色，执行中用执行色")]
    public void DoneStatesUseSuccessAndRunningUsesRunning()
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
    public void BlockedStatesUseWarningAndFailuresUseError()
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
    public void KeyAndRunningShareOneColor()
    {
        Assert.Equal(ToneTable.ColorOf(Tone.Running), ToneTable.ColorOf(Tone.Key));
    }

    [Fact(DisplayName = "层级四档与正文两两不同")]
    public void HierarchyTiersUseFourDistinctColors()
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
    public void MenuAndFormTitleDoNotFallBackToTheBodyColor()
    {
        ToneColor body = ToneTable.ColorOf(Tone.Normal);

        Assert.NotEqual(body, ToneTable.ColorOf(Tone.Menu));
        Assert.NotEqual(body, ToneTable.ColorOf(Tone.Input));
        Assert.NotEqual(ToneTable.ColorOf(Tone.Section), ToneTable.ColorOf(Tone.Input));
    }

    [Fact(DisplayName = "状态名取自 InfoLabels")]
    public void StateLabelsComeFromTheSharedSource()
    {
        Assert.Equal(InfoLabels.Of(TaskState.Running), Labels.Of(TaskState.Running));
        Assert.Equal(InfoLabels.Of(FlowItemState.Pending), Labels.Of(FlowItemState.Pending));
        Assert.Equal(InfoLabels.Of(ExecutionState.Queued), Labels.Of(ExecutionState.Queued));
    }
}