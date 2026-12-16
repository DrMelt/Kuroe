using ErrorOr;
using Kuroe.Host.Ability.Runner.Contract;
using Kuroe.Host.Platform;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.FlowIntegration.HostInput.Tests;

/// <summary>宿主开始输入：模型输入取当前选择，未选择时拒绝。输入名是否受支持由宿主开始输入表判定。</summary>
public sealed class KuroeTaskStartTests
{
    private static readonly PortName Model = new("MODEL_NAME");

    [Fact(DisplayName = "模型输入采用当前选择")]
    public void ModelInputTakesTheCurrentSelection()
    {
        ErrorOr<IPortTexts> values = Start(() => "fake").Prepare(
            new TaskId(1),
            new Dictionary<PortName, string> { [Model] = StartSources.Model });

        Assert.False(values.IsError, string.Join("；", values.ErrorsOrEmptyList.Select(error => error.Description)));
        Assert.Equal("fake", values.Value.Text(Model));
    }

    [Fact(DisplayName = "没有选择时模型输入被拒绝")]
    public void ModelInputWithoutASelectionIsRejected()
    {
        ErrorOr<IPortTexts> values = Start(() => null).Prepare(
            new TaskId(1),
            new Dictionary<PortName, string> { [Model] = StartSources.Model });

        values.AssertError(ModelErrorCodes.NotSelected, "当前未选择模型。");
    }

    [Fact(DisplayName = "未知的宿主输入名返回错误，不抛异常")]
    public void UnknownHostInputIsRejected()
    {
        ErrorOr<IPortTexts> values = Start(() => "fake").Prepare(
            new TaskId(1),
            new Dictionary<PortName, string> { [Model] = "NOPE" });

        values.AssertErrorCode(ErrorCodes.TaskStartInput);
        Assert.Contains("未知的宿主开始输入 NOPE", values.FirstError.Description, StringComparison.Ordinal);
    }

    private static KuroeTaskStart Start(Func<string?> currentModel) =>
        new(FixedTestRoot.Of("kuroe-task-start-tests"), null, currentModel);
}