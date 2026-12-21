using Kuroe.Kernel.Execution.Contract.Restore;
using Kuroe.Kernel.TaskModel.Contract;
using Xunit;

namespace Kuroe.Integration.Tests.Runtime.Engine;

/// <summary>门控推进：阻塞、恢复与 From 汇合。</summary>
public sealed class GateAdvanceTests
{
    [Fact(DisplayName = "组保持门控直到来源发布新版本")]
    public void GroupStaysGatedUntilSourceReleasesNewVersion()
    {
        using TestEnvironment environment = TestEnvironment.Create(FreshGateFlow);
        environment.Runner.RestoreData = new Kuroe.Kernel.Execution.Contract.Data.ExecutionPayload("test", "state");
        environment.Runner.Reply = execution => execution.Input.Node.Label.Value switch
        {
            "计划" => "计划产出",
            "修订" => execution.Input.ExecutionCount == 1 ? "修订产出不够好" : "修订产出已通过",
            _ => "汇合产出",
        };
        environment.Runner.PortValuesJsonFor = execution =>
        {
            if (execution.Input.Node.Label.Value != "修订")
            {
                return null;
            }

            return execution.Input.ExecutionCount == 1
                ? "{}"
                : """{"结论": "修订产出已通过"}""";
        };

        TaskId id = environment.Submit("补齐 README");
        TaskSnapshot paused = environment.Settle(id);
        Assert.Equal(TaskState.Paused, paused.State);
        Assert.Empty(paused.View.Steps[2].Executions);

        environment.Tasks.ResumeTask(id).ThrowIfError();
        TaskSnapshot done = environment.Wait(id, snapshot => snapshot.State == TaskState.Done);

        Assert.Equal(TaskState.Done, done.State);
        Assert.Single(done.View.Steps[2].Executions);
    }

    [Fact(DisplayName = "汇合的 From 来源依赖同一上游的两个端口，单端口先齐备时 From 未齐备不得启动；两个来源都齐备后启动一次")]
    public void GroupMustBeReadyBeforeStart()
    {
        using TestEnvironment environment = TestEnvironment.Create(FromGateFlow);
        environment.Runner.Reply = execution => execution.Input.Node.Label.Value switch
        {
            "成员" => "成员产出",
            "目标" => "目标产出",
            _ => "汇合产出",
        };

        TaskId id = environment.Submit("补齐 README");
        TaskSnapshot done = environment.Settle(id);

        Assert.Equal(TaskState.Done, done.State);
        Assert.Single(done.View.Steps[2].Executions);
    }

    [Fact(DisplayName = "容器来源按修订等待与恢复")]
    public async Task ContainerSourceWaitsAndResumesWithRevision()
    {
        using TestEnvironment environment = TestEnvironment.Create(ContainerGateFlow);
        environment.Runner.RestoreData = new Kuroe.Kernel.Execution.Contract.Data.ExecutionPayload("test", "state");
        environment.Runner.Reply = execution => execution.Input.Node.Label.Value switch
        {
            "成员" => execution.Input.ExecutionCount == 1 ? "成员产出不达标" : "成员产出已通过",
            _ => "闸门产出",
        };
        environment.Runner.PortValuesJsonFor = execution =>
        {
            if (execution.Input.Node.Label.Value != "成员")
            {
                return null;
            }

            return execution.Input.ExecutionCount == 1
                ? "{}"
                : """{"结论": "成员产出已通过"}""";
        };

        TaskId id = environment.Submit("补齐 README");
        TaskSnapshot paused = await environment.SettleAsync(id);

        Assert.Equal(TaskState.Paused, paused.State);
        Assert.Equal(FlowItemState.Blocked, Assert.Single(paused.View.Steps, step => step.Label == "成员").State);
        Assert.Empty(paused.View.Steps.Single(step => step.Label == "闸门").Executions);

        environment.Tasks.ResumeTask(id).ThrowIfError();
        TaskSnapshot done = await environment.WaitAsync(id, snapshot => snapshot.State == TaskState.Done);

        Assert.Equal(TaskState.Done, done.State);
        Assert.Equal(2, done.View.Steps.Single(step => step.Label == "成员").Executions.Count);
        Assert.Single(done.View.Steps.Single(step => step.Label == "闸门").Executions);
    }

    /// <summary>汇合的 From 来源依赖同一上游的两个端口，单端口先齐备时 From 未齐备不得启动；两个来源都齐备后启动一次。</summary>
    private const string FromGateFlow = """
        { "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }], "Root": { "Name": "整体", "Kind": "Container", "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "From": [ { "目标": "@目标" } ], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Nodes": [
          { "Name": "成员", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "结论", "Type": "Text" }], "From": [ { "结论": "目标@结论" } ] },
          { "Name": "目标", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "结论", "Type": "Text" }], "From": [ { "目标": "@目标" } ] },
          { "Name": "汇合", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "成员": "成员@结论", "目标": "目标@结论" } ] }
        ] } } ] }
        """;

    private const string FreshGateFlow = """
        { "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }], "Root": { "Name": "整体", "Kind": "Container", "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "From": [ { "目标": "@目标" } ], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Nodes": [
          { "Name": "计划", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "结论", "Type": "Text" }], "From": [ { "目标": "@目标" } ] },
          { "Name": "修订", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "结论", "Type": "Text" }], "From": [ { "结论": "计划@结论" } ] },
          { "Name": "汇合", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "结论": "修订@结论" } ] }
        ] } } ] }
        """;

    /// <summary>容器作组来源：成员阻塞时容器不可用，成员恢复齐备后按容器代数驱动启动。</summary>
    private const string ContainerGateFlow = """
        { "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }], "Root": { "Name": "整体", "Kind": "Container", "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "From": [ { "目标": "@目标" } ], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Nodes": [
          { "Name": "汇聚", "Kind": "Container", "Outputs": [{"Name": "结论"}], "Publish": { "Sources": { "结论": "成员@结论" } }, "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ], "Nodes": [
            { "Name": "成员", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "结论", "Type": "Text" }], "From": [ { "目标": "@目标" } ] }
          ] },
          { "Name": "闸门", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "结论": "汇聚@结论" } ] }
        ] } } ] }
        """;
}
