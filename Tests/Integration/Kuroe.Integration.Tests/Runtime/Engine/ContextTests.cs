using Kuroe.Host.FlowIntegration.GraphFlow.NodeExecution;
using ApiHub.Shared.Models;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;
using Kuroe.FlowDescription.Definition.Shared.Model;
using Kuroe.Flow.Graph.Shared.RuntimeGraph.Execution;
using Kuroe.Flow.TestSupport;
using Xunit;

namespace Kuroe.Integration.Tests.Runtime.Engine;

/// <summary>输入取值只由上游装配：每个执行看到的内容与出处都可追溯。</summary>
public sealed class ContextTests
{
    [Fact(DisplayName = "首步只从开始端口取得目标")]
    public void First_step_gets_goal_from_start_port_and_nothing_else()
    {
        using TestEnvironment environment = TestEnvironment.Create();

        TaskSnapshot done = environment.Settle(environment.Submit("补齐 README"));
        GraphExecutionSnapshot plan = Assert.Single(environment.GraphExecutions(done, 0));

        InputValue goal = Assert.Single(plan.Input.Inputs, value => value.Port == new PortName("目标"));
        Assert.Equal("补齐 README", goal.Value.Text);
        Assert.IsType<StartSource>(goal.Value.Origin);
        Assert.Equal(ModelName.Create("fake").Value, Assert.IsType<KuroeNodeDeclaration>(plan.Input.Declaration).Model);
    }

    [Fact(DisplayName = "实施上下文携带计划产出及出处")]
    public void Implement_context_carries_the_plan_output_and_its_origin()
    {
        using TestEnvironment environment = TestEnvironment.Create();

        TaskSnapshot done = environment.Settle(environment.Submit("补齐 README"));
        GraphExecutionSnapshot plan = Assert.Single(environment.GraphExecutions(done, 0));
        GraphExecutionSnapshot implement = Assert.Single(environment.GraphExecutions(done, 1));

        InputValue value = Assert.Single(implement.Input.Inputs, input => input.Port == new PortName("计划"));
        Assert.Equal("计划产出", value.Value.Text);
        Assert.Equal(plan.Id, Assert.IsType<ExecutionSource>(value.Value.Origin).FromExecution);
    }

    [Fact(DisplayName = "开始常量端口向下游提供内容而不是目标")]
    public void Start_constant_port_feeds_downstream_instead_of_goal()
    {
        using TestEnvironment environment = TestEnvironment.Create(StartConstantFlow);

        TaskSnapshot done = environment.Settle(environment.Submit("补齐 README"));
        GraphExecutionSnapshot execution = Assert.Single(environment.GraphExecutions(done, 0));

        InputValue seed = Assert.Single(execution.Input.Inputs, value => value.Port == new PortName("背景"));
        Assert.Equal("固定背景", seed.Value.Text);
        Assert.Equal(new PortName("背景"), Assert.IsType<StartSource>(seed.Value.Origin).Port);
    }

    [Fact(DisplayName = "多个开始端口按声明顺序提供给下游")]
    public void Multiple_start_ports_feed_downstream_in_the_declared_order()
    {
        using TestEnvironment environment = TestEnvironment.Create(MultiStartFlow);

        TaskSnapshot done = environment.Settle(environment.Submit(new StartInputs(
        [
            new StartInput(new PortName("目标"), "补齐 README"),
            new StartInput(new PortName("风格"), "技术文档风格"),
        ])));

        GraphExecutionSnapshot execution = Assert.Single(environment.GraphExecutions(done, 0));
        IReadOnlyList<InputValue> inputs =
        [
            .. execution.Input.Inputs.Where(value => value.Port != new PortName("MODEL_NAME")),
        ];
        Assert.Equal(["补齐 README", "技术文档风格"], inputs.Select(value => value.Text));
        Assert.Equal(new PortName("风格"), Assert.IsType<StartSource>(inputs[1].Origin).Port);
    }

    [Fact(DisplayName = "Signal 开始端口不承载内容，任务启动时自动放行，不需要提交输入")]
    public void Signal_start_port_releases_without_input()
    {
        using TestEnvironment environment = TestEnvironment.Create(SignalStartFlow);

        TaskId id = environment.Submit("补齐 README");
        TaskSnapshot done = environment.Settle(id);

        Assert.Equal(TaskState.Done, done.State);
        Assert.Single(done.View.Steps[0].Executions);
        Assert.Null(done.Inputs.Text(new PortName("启动")));
    }

    [Fact(DisplayName = "Signal 开始端口不接受提交输入")]
    public void Signal_start_port_rejects_submitted_input()
    {
        using TestEnvironment environment = TestEnvironment.Create(SignalStartFlow);

        var submitted = environment.Tasks.Submit(new StartInputs(
        [
            new StartInput(new PortName("目标"), "补齐 README"),
            new StartInput(new PortName("启动"), "开始"),
        ]), new FlowName("默认"), null);

        Assert.Contains(submitted.ErrorsOrEmptyList,
            error => error.Description.Contains("开始端口 启动 不承载内容，不接受提交输入。"));
    }

    [Theory]
    [InlineData("missing", Label = "缺少输入")]
    [InlineData("duplicate", Label = "重复输入")]
    [InlineData("fixed", Label = "覆盖固定值")]
    public void Submit_validates_start_inputs(string kind)
    {
        (string flow, StartInputs inputs, string expected) = kind switch
        {
            "missing" => (
                MultiStartFlow,
                StartInputs.Single(new PortName("目标"), "补齐 README"),
                "开始端口 风格 没有输入。"),
            "duplicate" => (
                MultiStartFlow,
                new StartInputs(
                [
                    new StartInput(new PortName("目标"), "成员"),
                    new StartInput(new PortName("目标"), "目标"),
                    new StartInput(new PortName("风格"), "第三个值"),
                ]),
                "开始端口 目标 的输入重复。"),
            _ => (
                StartConstantFlow,
                StartInputs.Single(new PortName("背景"), "覆盖"),
                "开始端口 背景 带固定值"),
        };

        using TestEnvironment environment = TestEnvironment.Create(flow);

        var submitted = environment.Tasks.Submit(inputs, new FlowName("默认"), null);

        Assert.Contains(submitted.ErrorsOrEmptyList,
            error => error.Description.Contains(expected));
    }

    [Fact(DisplayName = "省略带默认值的开始端口时，任务输入与执行输入使用默认值")]
    public void Omitted_start_port_falls_back_to_default()
    {
        using TestEnvironment environment = TestEnvironment.Create(StartDefaultFlow);

        TaskSnapshot done = environment.Settle(environment.Submit(
            StartInputs.Single(new PortName("目标"), "补齐 README")));
        ExecutionSnapshot execution = Assert.Single(environment.GraphExecutions(done, 0));

        Assert.Equal("main", done.Inputs.Text(new PortName("分支")));
        Assert.Equal(
            ["补齐 README", "main"],
            execution.Input.Inputs
                .Where(value => value.Port.Value != "MODEL_NAME")
                .Select(value => value.Text));
    }

    [Fact(DisplayName = "提交值优先于开始端口默认值")]
    public void Submitted_start_port_wins_over_default()
    {
        using TestEnvironment environment = TestEnvironment.Create(StartDefaultFlow);

        TaskSnapshot done = environment.Settle(environment.Submit(new StartInputs(
        [
            new StartInput(new PortName("目标"), "补齐 README"),
            new StartInput(new PortName("分支"), "feature/x"),
        ])));
        ExecutionSnapshot execution = Assert.Single(environment.GraphExecutions(done, 0));

        Assert.Equal("feature/x", done.Inputs.Text(new PortName("分支")));
        Assert.Equal(
            ["补齐 README", "feature/x"],
            execution.Input.Inputs
                .Where(value => value.Port.Value != "MODEL_NAME")
                .Select(value => value.Text));
    }

    [Fact(DisplayName = "带默认值的端口提交空白值仍被拒绝")]
    public void Blank_submitted_default_port_is_rejected()
    {
        using TestEnvironment environment = TestEnvironment.Create(StartDefaultFlow);

        var submitted = environment.Tasks.Submit(new StartInputs(
        [
            new StartInput(new PortName("目标"), "补齐 README"),
            new StartInput(new PortName("分支"), " "),
        ]), new FlowName("默认"), null);

        Assert.Contains(submitted.ErrorsOrEmptyList,
            error => error.Description.Contains("开始端口 分支 的输入不能为空。"));
    }

    [Fact(DisplayName = "组内省略带默认值的输入端口时，执行输入追加声明值")]
    public void Omitted_input_port_falls_back_to_declared_default()
    {
        using TestEnvironment environment = TestEnvironment.Create(DefaultInputFlow);

        TaskSnapshot done = environment.Settle(environment.Submit("补齐 README"));
        ExecutionSnapshot execution = Implement(environment, done);

        InputValue[] values =
        [
            .. execution.Input.Inputs.Where(value => value.Port.Value != "MODEL_NAME"),
        ];
        Assert.Equal(["计划产出", "固定格式"], values.Select(value => value.Text));
        Assert.IsType<ExecutionSource>(values[0].Origin);
        DefaultSource fallback = Assert.IsType<DefaultSource>(values[1].Origin);
        Assert.Equal(new PortName("格式"), fallback.Port);
    }

    [Fact(DisplayName = "显式连接优先，默认值不进入执行输入")]
    public void Connected_input_wins_over_default()
    {
        using TestEnvironment environment = TestEnvironment.Create(ConnectedDefaultInputFlow);

        TaskSnapshot done = environment.Settle(environment.Submit("补齐 README"));
        ExecutionSnapshot execution = Implement(environment, done);

        Assert.Equal(
            ["计划产出", "计划产出"],
            execution.Input.Inputs
                .Where(value => value.Port.Value != "MODEL_NAME")
                .Select(value => value.Text));
        Assert.DoesNotContain(execution.Input.Inputs, value => value.Origin is DefaultSource);
    }

    [Fact(DisplayName = "多组时只取生效组的连接，默认值补齐该组未连接的端口")]
    public async Task Effective_group_limits_inputs_to_its_own_connections()
    {
        using TestEnvironment environment = TestEnvironment.Create(ActiveGroupDefaultFlow);
        NodePath slow = NodePath.Of("整体", "准备成员");
        NodePath implement = NodePath.Of("整体", "实施");
        environment.Runner.Gate.Hold(slow);
        environment.Runner.Gate.Hold(implement);
        environment.Runner.PortValuesJsonFor = execution =>
        {
            if (execution.Input.Node.Value.Contains("准备成员", StringComparison.Ordinal))
            {
                return "{ \"结论\": \"成员产出\" }";
            }

            return execution.Input.Node.Value.Contains("准备目标", StringComparison.Ordinal)
                ? "{ \"结论\": \"目标产出\" }"
                : null;
        };

        TaskId id = environment.Submit("补齐 README");

        // 目标先齐备，实施按已完成的组启动；成员在实施运行期间才发布
        ExecutionHandle implementHandle = await environment.Runner.Gate.Entered(implement);
        environment.Runner.Gate.Open(slow);
        await environment.WaitAsync(id, snapshot => snapshot.View.Steps.Any(step =>
            step.Label == "准备成员"
            && step.Executions.Any(execution => execution.State == Kuroe.Kernel.Execution.Shared.State.ExecutionState.Succeeded)));
        environment.Runner.Gate.Open(implementHandle);

        TaskSnapshot done = await environment.SettleAsync(id);
        ExecutionSnapshot execution = Implement(environment, done);

        InputValue[] values =
        [
            .. execution.Input.Inputs.Where(value => value.Port.Value != "MODEL_NAME"),
        ];
        Assert.Equal(["目标产出", "默认依据", "默认附加"], values.Select(value => value.Text));
        Assert.DoesNotContain(values, value => value.Text.Contains("成员产出", StringComparison.Ordinal));
        Assert.All(values.Skip(1), value => Assert.IsType<DefaultSource>(value.Origin));
    }

    /// <summary>取实施节点的唯一一次执行。</summary>
    private static GraphExecutionSnapshot Implement(TestEnvironment environment, TaskSnapshot done) =>
        Assert.Single(environment.GraphExecutions(done, "实施"));

    /// <summary>实施节点声明一个默认值端口，From 只连接计划。</summary>
    private const string DefaultInputFlow = """
        {
          "Flows": [
            {
              "Name": "默认",
              "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }],
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "From": [ { "目标": "@目标" } ], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Nodes": [
                  { "Name": "制定计划", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "计划", "Type": "Text" }], "From": [ { "目标": "@目标" } ] },
                  {
                    "Name": "实施", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                    "Inputs": [{ "Name": "任务" }, { "Name": "格式", "Default": "固定格式" }],
                    "From": [ { "任务": "制定计划@计划" } ]
                  }
                ]
              }
            }
          ]
        }
        """;

    /// <summary>实施节点的两个输入都显式连接，默认值不生效。</summary>
    private const string ConnectedDefaultInputFlow = """
        {
          "Flows": [
            {
              "Name": "默认",
              "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }],
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "From": [ { "目标": "@目标" } ], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Nodes": [
                  { "Name": "制定计划", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "计划", "Type": "Text" }], "From": [ { "目标": "@目标" } ] },
                  {
                    "Name": "实施", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                    "Inputs": [{ "Name": "任务" }, { "Name": "格式", "Default": "固定格式" }],
                    "From": [ { "任务": "制定计划@计划", "格式": "制定计划@计划" } ]
                  }
                ]
              }
            }
          ]
        }
        """;

    /// <summary>两套启动组：第一组连接附加端口，第二组省略两个默认端口。</summary>
    private const string ActiveGroupDefaultFlow = """
        {
          "Flows": [
            {
              "Name": "默认",
              "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }],
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "From": [ { "目标": "@目标" } ], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Nodes": [
                  { "Name": "准备成员", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "结论", "Type": "Text" }], "From": [ { "目标": "@目标" } ] },
                  { "Name": "准备目标", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "结论", "Type": "Text" }], "From": [ { "目标": "@目标" } ] },
                  {
                    "Name": "实施", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "MaxExecutions": 1,
                    "Inputs": [
                      { "Name": "结论" },
                      { "Name": "依据", "Default": "默认依据" },
                      { "Name": "附加", "Default": "默认附加" }
                    ],
                    "From": [
                      { "结论": "准备成员@结论", "附加": "准备成员@结论" },
                      { "结论": "准备目标@结论" }
                    ]
                  }
                ]
              }
            }
          ]
        }
        """;

    /// <summary>开始声明一个 Signal Plain 端口，任务启动即放行，下游用 Signal 输入接收。</summary>
    private const string SignalStartFlow = """
        {
          "Flows": [
            {
              "Name": "默认",
              "Ports": [
                  { "Name": "目标", "Type": "Text" },
                  { "Name": "启动", "Type": "Signal" },
                  { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }
                ],
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Inputs": [
                  { "Name": "目标" },
                  { "Name": "启动", "Type": "Signal" },
                  { "Name": "MODEL_NAME", "Type": "Text" }
                ],
                "From": [ { "目标": "@目标", "启动": "@启动" } ],
                "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                "Nodes": [
                  {
                    "Name": "实施",
                    "Kind": "Llm",
                    "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                    "Inputs": [
                      { "Name": "目标" },
                      { "Name": "触发", "Type": "Signal" }
                    ],
                    "From": [ { "目标": "@目标", "触发": "@启动" } ]
                  }
                ]
              }
            }
          ]
        }
        """;

    /// <summary>开始声明一个带默认值的提交端口，下游读取默认值。</summary>
    private const string StartDefaultFlow = """
        {
          "Flows": [
            {
              "Name": "默认",
              "Ports": [
                  { "Name": "目标", "Type": "Text" },
                  { "Name": "分支", "Type": "Text", "Default": "main" },
                  { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }
                ],
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Inputs": [
                  { "Name": "目标" },
                  { "Name": "分支" },
                  { "Name": "MODEL_NAME", "Type": "Text" }
                ],
                "From": [ { "目标": "@目标", "分支": "@分支" } ],
                "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                "Nodes": [
                  { "Name": "干活", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标", "分支": "@分支" } ] }
                ]
              }
            }
          ]
        }
        """;

    /// <summary>开始声明两个不带固定值的端口，执行节点按声明序接两个输入。</summary>
    private const string MultiStartFlow = """
        {
          "Flows": [
            {
              "Name": "默认",
              "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "风格", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }],
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Inputs": [{ "Name": "目标" }, { "Name": "风格" }, { "Name": "MODEL_NAME", "Type": "Text" }], "From": [ { "目标": "@目标", "风格": "@风格" } ], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Nodes": [
                  {
                    "Name": "干活",
                    "Kind": "Llm",
                    "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                    "Inputs": [{ "Name": "目标" }, { "Name": "风格" }],
                    "From": [{ "目标": "@目标", "风格": "@风格" }]
                  }
                ]
              }
            }
          ]
        }
        """;

    /// <summary>开始除目标外声明一个带固定值的端口，下游取固定值端口。</summary>
    private const string StartConstantFlow = """
        {
          "Flows": [
            {
              "Name": "默认",
              "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "背景", "Type": "Text", "Value": "固定背景" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }],
              "Root": { "Name": "整体", "Kind": "Container", "Inputs": [{ "Name": "背景" }, { "Name": "MODEL_NAME", "Type": "Text" }], "From": [ { "背景": "@背景" } ], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Nodes": [
                { "Name": "干活", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "背景": "@背景" } ] }
              ] }
            }
          ]
        }
        """;
}
