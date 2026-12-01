using Kuroe.FlowDescription.Definition.Shared.Model;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;

namespace Kuroe.Integration.Tests.Runtime.Engine;

/// <summary>独立节点在并发额度内并行。</summary>
public sealed class ConcurrencyTests
{
    [Fact(DisplayName = "独立节点在并发额度内并行")]
    public async Task Independent_nodes_run_in_parallel_within_the_limit()
    {
        using TestEnvironment environment = TestEnvironment.Create(ParallelFlow);
        NodePath first = NodePath.Of("整体", "成员");
        NodePath second = NodePath.Of("整体", "目标");
        environment.Runner.Gate.HoldAll();

        TaskId id = environment.Submit("补齐 README");

        await environment.Runner.Gate.Entered([first, second]);
        Assert.Equal(TaskState.Running, environment.Snapshot(id).State);

        environment.Runner.Gate.ClearHolds();

        Assert.Equal(TaskState.Done, (await environment.SettleAsync(id)).State);
    }

    [Fact(DisplayName = "多个任务在读取时并发运行")]
    public void Several_tasks_run_concurrently_while_being_read()
    {
        using TestEnvironment environment = TestEnvironment.Create();

        TaskId[] ids = [environment.Submit("任务一"), environment.Submit("任务二"), environment.Submit("任务三")];

        // 边推进边读快照，正是宿主浏览时的形态
        foreach (TaskId id in ids)
        {
            TaskSnapshot done = environment.Settle(id);

            Assert.Equal(TaskState.Done, done.State);
            Assert.Equal(2, done.View.Steps.Sum(step => step.Executions.Count));
        }

        Assert.Equal(3, environment.Registry.ClearSettled().Count);
    }

    /// <summary>两个并行执行节点同取开始入口，可同时在跑。</summary>
    private const string ParallelFlow = """
        {
          "Flows": [
            {
              "Name": "默认",
              "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }],
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text", "Role": "Configuration" }], "From": [ { "目标": "@目标" } ], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Nodes": [
                  { "Name": "成员", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ] },
                  { "Name": "目标", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ] }
                ]
              }
            }
          ]
        }
        """;
}
