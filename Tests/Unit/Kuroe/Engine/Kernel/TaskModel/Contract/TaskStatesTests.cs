using Xunit;

namespace Kuroe.Kernel.TaskModel.Contract.Tests;

/// <summary>任务状态的判定。</summary>
public sealed class TaskStatesTests
{
    [Fact(DisplayName = "暂停任务未收口")]
    public void PausedTaskIsNotSettled()
    {
        Assert.False(TaskState.Paused.IsSettled());
    }

    [Fact(DisplayName = "终止任务已收口")]
    public void TerminatedTaskIsSettled()
    {
        Assert.True(TaskState.Terminated.IsSettled());
    }

    [Fact(DisplayName = "完成任务已收口")]
    public void DoneTaskIsSettled()
    {
        Assert.True(TaskState.Done.IsSettled());
    }
}
