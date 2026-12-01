using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;
using NeutralExecutionUsage = Kuroe.Kernel.Execution.Shared.Usage.ExecutionUsage;
using NeutralTokenUsage = Kuroe.Kernel.Execution.Shared.Usage.TokenUsage;

namespace Kuroe.Integration.Tests.Runtime.Engine;

/// <summary>执行器上报的用量进入执行快照，运行中为当前累计，收口后为最终值。</summary>
public sealed class ExecutionUsageTests
{
    [Fact(DisplayName = "运行器用量进入执行快照")]
    public void Runner_usage_reaches_the_execution_snapshot()
    {
        using TestEnvironment environment = TestEnvironment.Create(SingleNodeFlow);
        NeutralExecutionUsage usage = new(3, 1, new NeutralTokenUsage(120, 30, 150, 80, 5)) { ContextTokens = 120 };
        environment.Runner.Usage = usage;

        TaskId id = environment.Submit("统计用量");
        TaskSnapshot done = environment.Settle(id);

        ExecutionSnapshot execution = Assert.Single(environment.GraphExecutions(done, 0));
        Assert.Equal(usage, execution.Usage);
    }

    [Fact(DisplayName = "执行运行期间用量可见")]
    public void Runner_usage_is_visible_while_the_execution_runs()
    {
        using TestEnvironment environment = TestEnvironment.Create(SingleNodeFlow);
        NeutralExecutionUsage usage = new(1, 0, new NeutralTokenUsage(12, 3, 15, 4, 1)) { ContextTokens = 12 };
        environment.Runner.Usage = usage;
        environment.Runner.Gate.HoldAll();

        TaskId id = environment.Submit("统计用量");
        TaskSnapshot running = environment.Wait(
            id,
            snapshot => snapshot.Executions
                .Any(execution => execution.State == Kuroe.Kernel.Execution.Shared.State.ExecutionState.Running));

        Assert.Equal(usage, Assert.Single(environment.GraphExecutions(running, 0)).Usage);

        environment.Runner.Gate.ClearHolds();
        TaskSnapshot done = environment.Settle(id);

        Assert.Equal(usage, Assert.Single(environment.GraphExecutions(done, 0)).Usage);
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
                "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text", "Role": "Configuration" }], "From": [ { "目标": "@目标" } ], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Nodes": [
                  { "Name": "干活", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ] }
                ]
              }
            }
          ]
        }
        """;
}
