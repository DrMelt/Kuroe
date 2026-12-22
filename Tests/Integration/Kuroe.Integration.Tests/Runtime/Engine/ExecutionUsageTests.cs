using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.Kernel.Execution.Contract.Data;
using Xunit;

namespace Kuroe.Integration.Tests.Runtime.Engine;

/// <summary>执行器写出的执行数据进入执行快照，运行中为当前值，收口后为最终值。</summary>
public sealed class ExecutionUsageTests
{
    [Fact(DisplayName = "运行器执行数据进入执行快照")]
    public void RunnerDataReachesTheExecutionSnapshot()
    {
        using TestEnvironment environment = TestEnvironment.Create(SingleNodeFlow);
        ExecutionPayload data = new("test.data.v1", """{"requests":3}""");
        environment.Runner.Payloads.Add(data);

        TaskId id = environment.Submit("统计用量");
        TaskSnapshot done = environment.Settle(id);

        ExecutionSnapshot execution = Assert.Single(environment.GraphExecutions(done, 0));
        Assert.Equal(data, execution.Data!.Find(data.Format));
    }

    [Fact(DisplayName = "执行运行期间执行数据可见")]
    public void RunnerDataIsVisibleWhileTheExecutionRuns()
    {
        using TestEnvironment environment = TestEnvironment.Create(SingleNodeFlow);
        ExecutionPayload data = new("test.data.v1", """{"requests":1}""");
        environment.Runner.Payloads.Add(data);
        environment.Runner.Gate.HoldAll();

        TaskId id = environment.Submit("统计用量");
        TaskSnapshot running = environment.Wait(
            id,
            snapshot => snapshot.Executions
                .Any(execution => execution.State == ExecutionState.Running));

        Assert.Equal(data, Assert.Single(environment.GraphExecutions(running, 0)).Data!.Find(data.Format));

        environment.Runner.Gate.ClearHolds();
        TaskSnapshot done = environment.Settle(id);

        Assert.Equal(data, Assert.Single(environment.GraphExecutions(done, 0)).Data!.Find(data.Format));
    }

    /// <summary>单个执行节点。</summary>
    private const string SingleNodeFlow = """
        {
          "Flows": [
            {
              "Name": "默认",
              "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }],
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "From": [ { "目标": "@目标" } ], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Nodes": [
                  { "Name": "干活", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ] }
                ]
              }
            }
          ]
        }
        """;
}
