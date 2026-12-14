using ErrorOr;
using Kuroe.Kernel.TaskModel.Contract;
using Xunit;

namespace Kuroe.Kernel.Input.Contract.Tests;

/// <summary>输入交付错误带任务与步骤信息。</summary>
public sealed class InputErrorsTests
{
    [Fact(DisplayName = "未知步骤错误标明任务与步骤")]
    public void UnknownStepErrorNamesTaskAndStep()
    {
        Error error = InputErrors.StepNotAwaiting(
            new TaskId(1),
            FlowStepPath.Of("整体", "收话"));

        Assert.Equal(InputErrors.NotAwaiting, error.Code);
        Assert.Contains("整体/收话", error.Description);
    }
}