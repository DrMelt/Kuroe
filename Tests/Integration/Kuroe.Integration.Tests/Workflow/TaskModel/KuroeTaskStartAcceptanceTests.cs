using ErrorOr;
using Kuroe.Kernel.TaskModel.Contract;
using Xunit;

namespace Kuroe.Integration.Tests.Workflow.TaskModel;

/// <summary>宿主开始输入接入任务提交：流程使用模型宿主输入但没有选择模型时，提交阶段报模型未选择。</summary>
public sealed class KuroeTaskStartAcceptanceTests
{
    [Fact(DisplayName = "未选择模型时提交报告该错误")]
    public void SubmitWithoutASelectedModelReportsIt()
    {
        using TestEnvironment environment = TestEnvironment.Create(seedCatalog: false);

        ErrorOr<TaskSnapshot> submitted = environment.Tasks.Submit(
            new StartInputs(new PortName("目标"), "目标"),
            new FlowName("默认"),
            null);

        Assert.True(submitted.IsError);
        Assert.Equal("Runtime.Model", submitted.FirstError.Code);
        Assert.Equal("当前未选择模型。", submitted.FirstError.Description);
    }
}
