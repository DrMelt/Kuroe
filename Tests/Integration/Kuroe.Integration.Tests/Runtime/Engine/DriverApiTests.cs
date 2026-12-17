using Kuroe.Host.Ability.Tool.Surface.Contract.Argument;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Kernel.TaskModel.Contract;
using Xunit;

namespace Kuroe.Integration.Tests.Runtime.Engine;

/// <summary>宿主直接调用的任务侧接口：改名、清理与提交校验。</summary>
public sealed class DriverApiTests
{
    [Fact(DisplayName = "设置标题与清空保持列表与步骤")]
    public void TitleAndClearKeepTheListInStep()
    {
        using TestEnvironment environment = TestEnvironment.Create();

        TaskId id = environment.Submit("补齐 README");
        environment.Settle(id);
        environment.Tasks.Rename(id, "文档补齐").ThrowIfError();

        Assert.Equal("文档补齐", environment.Snapshot(id).Title);
        Assert.Single(environment.Tasks.ClearSettled().ThrowIfError());
        Assert.Empty(environment.TaskReader.Snapshots());
    }

    [Fact(DisplayName = "提交必须来自正确角色的活跃执行")]
    public void SubmissionMustComeFromALiveExecutionOfTheRightRole()
    {
        using TestEnvironment environment = TestEnvironment.Create();

        TaskSnapshot done = environment.Settle(environment.Submit("补齐 README"));
        ExecutionSnapshot implement = Assert.Single(environment.GraphExecutions(done, 1));
        ExecutionId implementExecution = implement.Id;

        ToolFunction submit = environment.PortToolFor(implementExecution);
        string receipt = ToolResult.Render(submit.Invoke(
            new ToolCallArguments(new Dictionary<string, object?> { ["valuesJson"] = """{ "计划": "改一下" }""" })));

        Assert.Contains("没有可交回的端口声明", receipt);
    }

    [Fact(DisplayName = "未知端口名被拒绝且步骤不关闭")]
    public void UnknownPortNameIsRefusedAndLeavesTheStepUnclosed()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        environment.Runner.PortValuesJson = """{ "别的端口": "值" }""";

        TaskSnapshot blocked = environment.Settle(environment.Submit("补齐 README"));
        ExecutionSnapshot plan = Assert.Single(environment.GraphExecutions(blocked, 0));

        Assert.Equal(TaskState.Blocked, blocked.State);
        Assert.Contains(environment.Runner.Submissions, text => text.Contains("不认识端口 别的端口"));
        Assert.Contains(plan.Failures, failure => failure.Message.Contains("执行输出不完整"));
    }
}
