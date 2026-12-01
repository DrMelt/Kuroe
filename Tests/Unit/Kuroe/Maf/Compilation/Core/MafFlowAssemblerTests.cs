using ErrorOr;
using Kuroe.Host.Ability.Node.Approval;
using Kuroe.Host.Ability.Node.Input;
using Kuroe.Host.Ability.Node.Llm;
using Kuroe.Host.FlowIntegration.GraphFlow.NodeExecution;
using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.Request;
using Kuroe.Kernel.Execution.Shared.Runtime;
using Kuroe.FlowDescription.Compilation;
using Kuroe.FlowDescription.Compilation.Library;
using Kuroe.FlowDescription.Description.Shared;
using Kuroe.FlowDescription.Semantics;
using Kuroe.Maf.Definition;
using Kuroe.TestSupport;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;

namespace Kuroe.Maf.Compilation.Tests;

/// <summary>流程描述到 MAF 流程定义的装配：单链、输入装配与不能表达的结构。</summary>
public sealed class MafFlowAssemblerTests
{
    private static readonly PortName Goal = new("目标");
    private static readonly PortName Output = new("输出");
    private static readonly PortName Input = new("输入");
    private static readonly PortName Result = new("结果");
    private static readonly PortName Outline = new("大纲");
    private static readonly PortName Plan = new("计划");
    private static readonly PortName WorkPath = new("TASK_WORK_PATH");

    [Fact(DisplayName = "固定模型由步骤输入给出，流程级模型不要求")]
    public void Fixed_model_does_not_require_a_flow_model()
    {
        ErrorOr<IReadOnlyList<MafFlowDefinition>> assembled = Assemble(FixedModel());

        Assert.False(assembled.IsError, Describe(assembled.ErrorsOrEmptyList));
        MafFlowDefinition flow = Assert.Single(assembled.Value);
        Assert.False(flow.RequiresModel);
        MafStartPort fixedModel = Assert.Single(
            flow.StartPorts,
            port => port.Name == MafFlowDefinition.ModelPort);
        Assert.Equal("fixed-model", fixedModel.Value);
        Assert.False(fixedModel.RequiresInput);
        MafStep step = Assert.Single(flow.Steps);
        Assert.False(step.NeedsFlowModel);
        Assert.Equal("fixed-model", ModelStepInput(step).Text);
    }

    [Fact(DisplayName = "模型绑定别名开始端口时取该端口值")]
    public void Alias_model_takes_the_start_port_value()
    {
        PortName model = new("模型");
        ErrorOr<IReadOnlyList<MafFlowDefinition>> assembled = Assemble(AliasModel());

        Assert.False(assembled.IsError, Describe(assembled.ErrorsOrEmptyList));
        MafFlowDefinition flow = Assert.Single(assembled.Value);
        Assert.False(flow.RequiresModel);
        Assert.Contains(flow.StartPorts, port => port.Name == model);
        Assert.DoesNotContain(flow.StartPorts, port => port.Name == MafFlowDefinition.ModelPort);
        MafStep step = Assert.Single(flow.Steps);
        Assert.False(step.NeedsFlowModel);
        Assert.Equal("alias-model", ModelStepInput(step, MafFlowDefinition.ModelPort, model, "alias-model").Text);
    }

    [Fact(DisplayName = "存在开始组与上游组的步骤进入初始步骤")]
    public void A_step_with_a_start_group_is_an_initial_step()
    {
        ErrorOr<IReadOnlyList<MafFlowDefinition>> assembled = Assemble(StartGroup());

        Assert.False(assembled.IsError, Describe(assembled.ErrorsOrEmptyList));
        MafFlowDefinition flow = Assert.Single(assembled.Value);
        MafStep selector = flow.Steps.Single(step => step.Label == "选择");
        Assert.True(selector.StartsOnStart);
        Assert.Contains(flow.StartSteps(), step => step.Label == "选择");
        Assert.DoesNotContain(flow.Entries(), step => step.Label == "选择");
    }

    [Fact(DisplayName = "装配等待外部输入的步骤")]
    public void Assembles_a_waiting_input_step()
    {
        ErrorOr<IReadOnlyList<MafFlowDefinition>> assembled = Assemble(WaitingInput());

        Assert.False(assembled.IsError, Describe(assembled.ErrorsOrEmptyList));
        MafFlowDefinition flow = Assert.Single(assembled.Value);
        MafStep step = Assert.Single(flow.Steps);
        Assert.Equal("等待", step.Label);
        Assert.Contains(step, flow.StartSteps());
    }

    [Fact(DisplayName = "装配审批节点并派生输出")]
    public void Assembles_approval_with_derived_outputs()
    {
        ErrorOr<IReadOnlyList<MafFlowDefinition>> assembled = Assemble(Approval());

        Assert.False(assembled.IsError, Describe(assembled.ErrorsOrEmptyList));
        MafFlowDefinition flow = Assert.Single(assembled.Value);
        MafStep step = Assert.Single(flow.Steps);
        Assert.Equal("计划", Assert.Single(step.OutputPlan).Name.Value);
        Assert.True(step.StartsOnStart);
    }

    [Fact(DisplayName = "装配单链步骤与连接")]
    public void Assembles_a_single_chain()
    {
        ErrorOr<IReadOnlyList<MafFlowDefinition>> assembled = Assemble(Chain());

        Assert.False(assembled.IsError, Describe(assembled.ErrorsOrEmptyList));
        MafFlowDefinition flow = Assert.Single(assembled.Value);
        Assert.Equal(2, flow.Steps.Count);
        MafEdge edge = Assert.Single(flow.Edges, item => flow.Steps.Any(step => step.Id == item.To));
        Assert.Equal(flow.Steps[0].Id, edge.From);
        Assert.Equal(flow.Steps[1].Id, edge.To);
        Assert.Contains(flow.StartPorts, port => port.Name == Goal);
        Assert.Contains(flow.StartPorts, port => port.Name == MafFlowDefinition.ModelPort);
        Assert.Equal([Output.Value], flow.Steps[0].Outputs.Select(port => port.Value));
    }

    [Fact(DisplayName = "容器成员装配根实例边界")]
    public void Container_members_have_root_instance_boundary()
    {
        ErrorOr<IReadOnlyList<MafFlowDefinition>> assembled = Assemble(Chain());

        Assert.False(assembled.IsError, Describe(assembled.ErrorsOrEmptyList));
        MafFlowDefinition flow = Assert.Single(assembled.Value);
        MafContainer container = Assert.Single(flow.Containers, item => item.InstanceBoundary is null);
        Assert.All(flow.Steps, step =>
        {
            MafInstanceBoundary boundary = Assert.IsType<MafInstanceBoundary>(step.InstanceBoundary);
            Assert.Equal(container.Id, boundary.ParentContainer);
            Assert.Equal(container.Id, boundary.Container);
            Assert.True(boundary.Root);
        });
    }

    [Fact(DisplayName = "文档装配给出稳定的定义指纹")]
    public void Document_assembly_gives_a_stable_fingerprint()
    {
        MafFlowDefinition first = Assert.Single(Assemble(Chain()).Value);
        MafFlowDefinition second = Assert.Single(Assemble(Chain()).Value);

        Assert.False(string.IsNullOrEmpty(first.Fingerprint));
        Assert.Equal(first.Fingerprint, second.Fingerprint);
    }

    [Fact(DisplayName = "输入装配取开始输入与上游端口")]
    public void Inputs_take_start_inputs_and_upstream_outputs()
    {
        ErrorOr<IReadOnlyList<MafFlowDefinition>> assembled = Assemble(Chain());
        Assert.False(assembled.IsError, Describe(assembled.ErrorsOrEmptyList));
        MafFlowDefinition flow = Assert.Single(assembled.Value);
        MafStep first = flow.Steps[0];
        MafStep second = flow.Steps[1];

        Assert.Equal("做点事", Single(first, Goal, []).Text);
        Assert.Equal("test-model", Single(first, MafFlowDefinition.ModelPort, []).Text);

        MafStepInput input = Single(second, Input, [new MafStepOutput(first.Id, Output, "计划")]);
        Assert.Equal("计划", input.Text);
        Assert.Equal(first.Id, input.UpstreamNode);
    }

    [Fact(DisplayName = "文档来源按名提供装配结果")]
    public void Document_source_finds_assembled_flows()
    {
        MafFlowAssembler assembler = new(new FlowDescriptionCompiler(TestTypeFiles.Registry(), new NodeLibraryExpander(), new FlowSemanticsAnalyzer()), Executions());
        ErrorOr<MafDocumentFlowSource> created = MafDocumentFlowSource.Create(assembler, Chain());

        Assert.False(created.IsError, Describe(created.ErrorsOrEmptyList));
        Assert.Single(created.Value.All());
        Assert.True(created.Value.Find(new FlowName("单链")).IsSuccess);
        Assert.True(created.Value.Find(new FlowName("缺少")).IsError);
    }

    [Fact(DisplayName = "流程级编译失败不阻止其他流程")]
    public void Document_source_keeps_valid_flows_when_another_flow_fails()
    {
        MafFlowAssembler assembler = new(
            new FlowDescriptionCompiler(TestTypeFiles.Registry(), new NodeLibraryExpander(), new FlowSemanticsAnalyzer()),
            Executions());
        FlowDescriptionSet document = new(
            [],
            [
                Chain().Flows[0],
                new FlowEntry("坏流程", null, [], new NodeDefinitionDescription
                {
                    Name = "坏",
                    Kind = "Unknown",
                }),
            ]);

        ErrorOr<MafDocumentFlowSource> created = MafDocumentFlowSource.Create(assembler, document);

        Assert.False(created.IsError, Describe(created.ErrorsOrEmptyList));
        Assert.Single(created.Value.All());
        Assert.NotEmpty(created.Value.Failures);
        Assert.Contains(created.Value.Rejected, failure => failure.Name.Value == "坏流程");
    }

    [Fact(DisplayName = "步骤装配给出执行调用")]
    public void Steps_create_execution_invocations()
    {
        ErrorOr<IReadOnlyList<MafFlowDefinition>> assembled = Assemble(Chain());
        Assert.False(assembled.IsError, Describe(assembled.ErrorsOrEmptyList));
        MafStep step = Assert.Single(assembled.Value).Steps[0];

        ErrorOr<ExecutionInvocation> invocation = step.InvocationFactory.Create(
            step.Id,
            "test-model",
            new ExecutionParameterContext(
                new ExecutionOwnerId("1"),
                step.ExecutionStepId,
                1,
                1,
                [],
                [],
                new Dictionary<ExecutionPortName, string>(),
                [],
                "test-model"));

        Assert.False(invocation.IsError, Describe(invocation.ErrorsOrEmptyList));
        Assert.Equal(step.ExecutionStepId, invocation.Value.Step);
    }

    [Fact(DisplayName = "装配多个上游步骤")]
    public void Assembles_multiple_upstream_steps()
    {
        ErrorOr<IReadOnlyList<MafFlowDefinition>> assembled = Assemble(Merge());
        Assert.False(assembled.IsError, Describe(assembled.ErrorsOrEmptyList));

        MafFlowDefinition flow = Assert.Single(assembled.Value);
        Assert.Equal(3, flow.Steps.Count);

        MafStep first = flow.Steps.Single(step => step.Label == "成员");
        MafStep second = flow.Steps.Single(step => step.Label == "目标");
        MafStep merge = flow.Steps.Single(step => step.Label == "汇合点");
        Assert.Equal(2, flow.Edges.Count(edge => edge.To == merge.Id));
        IReadOnlyList<MafStepInput> inputs = merge.Inputs.Assemble(new MafStepInputContext(
            new ExecutionOwnerId("1"),
            merge.Id,
            [
                new MafStepOutput(first.Id, new PortName("大纲"), "成员值"),
                new MafStepOutput(second.Id, new PortName("大纲"), "目标值"),
            ],
            new Dictionary<PortName, string> { [MafFlowDefinition.ModelPort] = "test-model" },
            "test-model"));

        MafStepInput[] merged = [.. inputs.Where(input => input.Port.Value is "成员纲" or "目标纲")];
        Assert.Equal(2, merged.Length);
        Assert.All(merged, input => Assert.Equal(-1, input.Group));
        Assert.All(merged, input => Assert.Equal(MafTriggerCondition.Positive, input.Condition));
        Assert.Equal("成员值", merged.Single(input => input.Port.Value == "成员纲").Text);
        Assert.Equal("目标值", merged.Single(input => input.Port.Value == "目标纲").Text);
        Assert.All(merged, input => Assert.True(input.UpstreamNode is not null));
    }

    private static MafStepInput Single(
        MafStep step,
        PortName port,
        IReadOnlyList<MafStepOutput> upstream) =>
        step.Inputs.Assemble(new MafStepInputContext(
            new ExecutionOwnerId("1"),
            step.Id,
            upstream,
            new Dictionary<PortName, string>
            {
                [Goal] = "做点事",
                [MafFlowDefinition.ModelPort] = "test-model",
            },
            "test-model")).Single(input => input.Port == port);

    private static ErrorOr<IReadOnlyList<MafFlowDefinition>> Assemble(FlowDescriptionSet document)
    {
        FlowDescriptionCompiler compiler = new(TestTypeFiles.Registry(), new NodeLibraryExpander(), new FlowSemanticsAnalyzer());

        return new MafFlowAssembler(compiler, Executions()).Assemble(document);
    }

    private static MafNodeExecutions Executions()
    {
        MafNodeExecutions executions = new();
        executions.Register(LlmNodeTypes.Name, type => LlmNodeExecution.Bind(type, TestTypeFiles.Runners));
        executions.Register(InputNodeTypes.Name, type => InputNodeExecution.Bind(type, TestTypeFiles.Runners));
        executions.Register(ApprovalNodeTypes.Name, type => ApprovalNodeExecution.Bind(type, TestTypeFiles.Runners));

        return executions;
    }

    private static string Describe(IReadOnlyList<Error> errors) =>
        string.Join("；", errors.Select(error => error.Description));

    private static MafStepInput ModelStepInput(MafStep step) =>
        step.Inputs.Assemble(new MafStepInputContext(
            new ExecutionOwnerId("1"),
            step.Id,
            [],
            new Dictionary<PortName, string>(),
            string.Empty)).Single(input => input.Port == MafFlowDefinition.ModelPort);

    private static MafStepInput ModelStepInput(MafStep step, PortName modelPort, PortName startPort, string text) =>
        step.Inputs.Assemble(new MafStepInputContext(
            new ExecutionOwnerId("1"),
            step.Id,
            [],
            new Dictionary<PortName, string> { [startPort] = text },
            text)).Single(input => input.Port == modelPort);

    private static FlowDescriptionSet FixedModel() => new(
        [],
        [
            new FlowEntry("固定模型", null,
                [new PortDescription(MafFlowDefinition.ModelPort.Value, "Text", PortModeDescription.Constant, Value: "fixed-model")],
                new NodeDefinitionDescription
                {
                    Name = "整体",
                    Kind = "Container",
                    Inputs = [ModelInput()],
                    Bindings = ModelBinding(),
                    Nodes =
                    [
                        new NodeDefinitionDescription
                        {
                            Name = "执行",
                            Kind = "Llm",
                            Inputs = [ModelInput()],
                            Bindings = ModelBinding(),
                            Outputs = [new PortDescription(Result.Value, "Text")],
                        },
                    ],
                }),
        ]);

    private static FlowDescriptionSet AliasModel() => new(
        [],
        [
            new FlowEntry("别名模型", null,
                [new PortDescription("模型", "Text", PortModeDescription.Constant)],
                new NodeDefinitionDescription
                {
                    Name = "整体",
                    Kind = "Container",
                    Inputs = [new InputPortDescription("模型", "Text", PortModeDescription.Constant)],
                    Bindings = new Dictionary<string, string> { ["模型"] = "@模型" },
                    Nodes =
                    [
                        new NodeDefinitionDescription
                        {
                            Name = "执行",
                            Kind = "Llm",
                            Inputs = [ModelInput()],
                            Bindings = new Dictionary<string, string>
                            {
                                [MafFlowDefinition.ModelPort.Value] = "@模型",
                            },
                            Outputs = [new PortDescription(Result.Value, "Text")],
                        },
                    ],
                }),
        ]);

    private static FlowDescriptionSet StartGroup() => new(
        [],
        [
            new FlowEntry("开始组", null, [new PortDescription(Goal.Value, "Text"), ModelPort()], new NodeDefinitionDescription
            {
                Name = "整体",
                Kind = "Container",
                Inputs = [new InputPortDescription(Goal.Value, "Text"), ModelInput()],
                Bindings = ModelBinding(),
                From = [new FromGroupDescription([new FromLinkDescription(Goal.Value, $"@{Goal.Value}")])],
                Nodes =
                [
                    new NodeDefinitionDescription
                    {
                        Name = "成员",
                        Kind = "Llm",
                        Inputs = [ModelInput()],
                        Bindings = ModelBinding(),
                        Outputs = [new PortDescription(Result.Value, "Text")],
                    },
                    new NodeDefinitionDescription
                    {
                        Name = "选择",
                        Kind = "Llm",
                        Inputs = [new InputPortDescription(Input.Value, "Text"), ModelInput()],
                        Bindings = ModelBinding(),
                        From =
                        [
                            new FromGroupDescription([new FromLinkDescription(Input.Value, $"@{Goal.Value}")]),
                            new FromGroupDescription([new FromLinkDescription(Input.Value, $"成员@{Result.Value}")]),
                        ],
                        Outputs = [new PortDescription(Result.Value, "Text")],
                    },
                ],
            }),
        ]);

    private static FlowDescriptionSet WaitingInput() => new(
        [],
        [
            new FlowEntry("等待输入", null, [], new NodeDefinitionDescription
            {
                Name = "整体",
                Kind = "Container",
                Nodes =
                [
                    new NodeDefinitionDescription
                    {
                        Name = "等待",
                        Kind = "Input",
                        Outputs = [new PortDescription("回答", "Text")],
                    },
                ],
            }),
        ]);

    private static FlowDescriptionSet Approval() => new(
        [],
        [
            new FlowEntry("审批", null, [new PortDescription(Goal.Value, "Text")], new NodeDefinitionDescription
            {
                Name = "整体",
                Kind = "Container",
                Inputs = [new InputPortDescription(Goal.Value, "Text")],
                From = [new FromGroupDescription([new FromLinkDescription(Goal.Value, $"@{Goal.Value}")])],
                Nodes =
                [
                    new NodeDefinitionDescription
                    {
                        Name = "批准",
                        Kind = "Approval",
                        Inputs = [new InputPortDescription(Plan.Value, "Text")],
                        From = [new FromGroupDescription([new FromLinkDescription(Plan.Value, $"@{Goal.Value}")])],
                    },
                ],
            }),
        ]);

    private static FlowDescriptionSet Chain() => new(
        [],
        [
            new FlowEntry("单链", null, [GoalPort(), ModelPort()], new NodeDefinitionDescription
            {
                Name = "整体",
                Kind = "Container",
                Inputs = [GoalInput(), ModelInput()],
                Bindings = new Dictionary<string, string>
                {
                    [Goal.Value] = $"@{Goal.Value}",
                    [MafFlowDefinition.ModelPort.Value] = $"@{MafFlowDefinition.ModelPort.Value}",
                },
                Nodes =
                [
                    new NodeDefinitionDescription
                    {
                        Name = "第一步",
                        Kind = "Llm",
                        Inputs = [GoalInput(), ModelInput()],
                        Bindings = new Dictionary<string, string>
                        {
                            [Goal.Value] = $"@{Goal.Value}",
                            [MafFlowDefinition.ModelPort.Value] = $"@{MafFlowDefinition.ModelPort.Value}",
                        },
                        Outputs = [new PortDescription(Output.Value, "Text")],
                    },
                    new NodeDefinitionDescription
                    {
                        Name = "第二步",
                        Kind = "Llm",
                        Inputs = [new InputPortDescription(Input.Value, "Text"), ModelInput()],
                        Bindings = new Dictionary<string, string>
                        {
                            [MafFlowDefinition.ModelPort.Value] = $"@{MafFlowDefinition.ModelPort.Value}",
                        },
                        From = [new FromGroupDescription([new FromLinkDescription(Input.Value, $"第一步@{Output.Value}")])],
                        Outputs = [new PortDescription(Result.Value, "Text")],
                    },
                ],
            }),
        ]);

    private static PortDescription GoalPort() =>
        new(Goal.Value, "Text", PortModeDescription.Constant);

    private static PortDescription ModelPort() =>
        new(MafFlowDefinition.ModelPort.Value, "Text", PortModeDescription.Constant);

    private static InputPortDescription GoalInput() =>
        new(Goal.Value, "Text", PortModeDescription.Constant, Role: InputRoleDescription.Content);

    private static InputPortDescription ModelInput() =>
        new(MafFlowDefinition.ModelPort.Value, "Text", PortModeDescription.Constant);

    [Fact(DisplayName = "装配多个启动组")]
    public void Assembles_multiple_start_groups()
    {
        ErrorOr<IReadOnlyList<MafFlowDefinition>> assembled = Assemble(Groups());
        Assert.False(assembled.IsError, Describe(assembled.ErrorsOrEmptyList));

        MafFlowDefinition flow = Assert.Single(assembled.Value);
        MafStep first = flow.Steps.Single(step => step.Label == "成员");
        MafStep second = flow.Steps.Single(step => step.Label == "目标");
        MafStep selector = flow.Steps.Single(step => step.Label == "选择");
        MafStepInput[] inputs = [.. selector.Inputs.Assemble(new MafStepInputContext(
            new ExecutionOwnerId("1"),
            selector.Id,
            [
                new MafStepOutput(first.Id, new PortName("结果"), "成员值"),
                new MafStepOutput(second.Id, new PortName("结果"), "目标值"),
            ],
            new Dictionary<PortName, string> { [MafFlowDefinition.ModelPort] = "test-model" },
            "test-model")).Where(input => input.Port.Value == "输入")];

        Assert.Equal(2, inputs.Length);
        Assert.Equal([0, 1], [.. inputs.Select(input => input.Group).Order()]);
        Assert.Equal("成员值", inputs.Single(input => input.Group == 0).Text);
        Assert.Equal("目标值", inputs.Single(input => input.Group == 1).Text);
        Assert.Equal(2, flow.Edges.Count(edge => edge.To == selector.Id));
    }

    private static FlowDescriptionSet Groups() => new(
        [],
        [
            new FlowEntry("多组", null, [ModelPort()], new NodeDefinitionDescription
            {
                Name = "整体",
                Kind = "Container",
                Inputs = [ModelInput()],
                Bindings = ModelBinding(),
                Nodes =
                [
                    new NodeDefinitionDescription
                    {
                        Name = "成员",
                        Kind = "Llm",
                        Inputs = [ModelInput()],
                        Bindings = ModelBinding(),
                        Outputs = [new PortDescription("结果", "Text")],
                    },
                    new NodeDefinitionDescription
                    {
                        Name = "目标",
                        Kind = "Llm",
                        Inputs = [ModelInput()],
                        Bindings = ModelBinding(),
                        Outputs = [new PortDescription("结果", "Text")],
                    },
                    new NodeDefinitionDescription
                    {
                        Name = "选择",
                        Kind = "Llm",
                        Inputs = [new InputPortDescription("输入", "Text"), ModelInput()],
                        Bindings = ModelBinding(),
                        From =
                        [
                            new FromGroupDescription([new FromLinkDescription("输入", "成员@结果")]),
                            new FromGroupDescription([new FromLinkDescription("输入", "目标@结果")]),
                        ],
                        Outputs = [new PortDescription("结果", "Text")],
                    },
                ],
            }),
        ]);

    private static FlowDescriptionSet Merge() => new(
        [],
        [
            new FlowEntry("汇合", null, [ModelPort()], new NodeDefinitionDescription
            {
                Name = "整体",
                Kind = "Container",
                Inputs = [ModelInput()],
                Bindings = new Dictionary<string, string>
                {
                    [MafFlowDefinition.ModelPort.Value] = $"@{MafFlowDefinition.ModelPort.Value}",
                },
                Nodes =
                [
                    Constant("成员"),
                    Constant("目标"),
                    new NodeDefinitionDescription
                    {
                        Name = "汇合点",
                        Kind = "Llm",
                        Inputs =
                        [
                            new InputPortDescription("成员纲", "Text", PortModeDescription.Constant, Role: InputRoleDescription.Content),
                            new InputPortDescription("目标纲", "Text", PortModeDescription.Constant, Role: InputRoleDescription.Content),
                            ModelInput(),
                        ],
                        Bindings = new Dictionary<string, string>
                        {
                            ["成员纲"] = "成员@大纲",
                            ["目标纲"] = "目标@大纲",
                            [MafFlowDefinition.ModelPort.Value] = $"@{MafFlowDefinition.ModelPort.Value}",
                        },
                        Outputs = [new PortDescription("选定", "Text")],
                    },
                ],
            }),
        ]);

    [Fact(DisplayName = "静态输入取装配期常量输出")]
    public void Static_input_takes_literal_constant_output()
    {
        ErrorOr<IReadOnlyList<MafFlowDefinition>> assembled = Assemble(Literal());
        Assert.False(assembled.IsError, Describe(assembled.ErrorsOrEmptyList));

        MafFlowDefinition flow = Assert.Single(assembled.Value);
        MafStep reader = flow.Steps.Single(step => step.Label == "读取");
        MafStepInput input = reader.Inputs.Assemble(new MafStepInputContext(
            new ExecutionOwnerId("1"),
            reader.Id,
            [new MafStepOutput(flow.Steps[0].Id, new PortName("结果"), "动态产出")],
            new Dictionary<PortName, string> { [MafFlowDefinition.ModelPort] = "test-model" },
            "test-model")).Single(item => item.Port == Input);

        Assert.Equal("固定值", input.Text);
        Assert.Null(input.UpstreamNode);
    }

    [Fact(DisplayName = "装配多个入口步骤")]
    public void Assembles_multiple_entry_steps()
    {
        ErrorOr<IReadOnlyList<MafFlowDefinition>> assembled = Assemble(MultipleEntries());
        Assert.False(assembled.IsError, Describe(assembled.ErrorsOrEmptyList));

        MafFlowDefinition flow = Assert.Single(assembled.Value);
        Assert.Equal(2, flow.Steps.Count);
        Assert.DoesNotContain(flow.Edges, item => flow.Steps.Any(step => step.Id == item.To));
        Assert.Equal(2, flow.Entries().Count);
        Assert.Contains(flow.Entries(), step => step.Label == "成员");
        Assert.Contains(flow.Entries(), step => step.Label == "目标");
    }

    [Fact(DisplayName = "装配控制角色输入")]
    public void Assembles_control_inputs()
    {
        ErrorOr<IReadOnlyList<MafFlowDefinition>> assembled = Assemble(ControlInput());
        Assert.False(assembled.IsError, Describe(assembled.ErrorsOrEmptyList));

        MafFlowDefinition flow = Assert.Single(assembled.Value);
        MafStep step = Assert.Single(flow.Steps);
        MafStepInput input = step.Inputs.Assemble(new MafStepInputContext(
            new ExecutionOwnerId("1"),
            step.Id,
            [],
            new Dictionary<PortName, string>
            {
                [Goal] = "目标值",
                [MafFlowDefinition.ModelPort] = "test-model",
            },
            "test-model")).Single(item => item.Port.Value == "控制");

        Assert.Equal(ExecutionPortRole.Control, input.Role);
        Assert.Equal(ExecutionPortKind.Text, input.Kind);
        Assert.Equal(0, input.Group);
    }

    [Fact(DisplayName = "装配信号端口")]
    public void Assembles_signal_ports()
    {
        ErrorOr<IReadOnlyList<MafFlowDefinition>> assembled = Assemble(Signal());
        Assert.False(assembled.IsError, Describe(assembled.ErrorsOrEmptyList));

        MafFlowDefinition flow = Assert.Single(assembled.Value);
        MafStep producer = flow.Steps.Single(step => step.Label == "产生");
        MafStep consumer = flow.Steps.Single(step => step.Label == "放行");
        MafStepInput input = consumer.Inputs.Assemble(new MafStepInputContext(
            new ExecutionOwnerId("1"),
            consumer.Id,
            [new MafStepOutput(producer.Id, new PortName("计划"), "计划值")],
            new Dictionary<PortName, string> { [MafFlowDefinition.ModelPort] = "test-model" },
            "test-model")).Single(item => item.Port.Value == "批准");

        Assert.Equal(ExecutionPortKind.Signal, input.Kind);
        Assert.Equal(ExecutionPortRole.Control, input.Role);
        Assert.Equal("计划值", input.Text);
    }

    [Fact(DisplayName = "固定值开始端口只作为输入取值")]
    public void Injects_fixed_start_ports_as_inputs()
    {
        ErrorOr<IReadOnlyList<MafFlowDefinition>> assembled = Assemble(Fixed());
        Assert.False(assembled.IsError, Describe(assembled.ErrorsOrEmptyList));
        MafFlowDefinition flow = Assert.Single(assembled.Value);

        MafStartPort fixedPort = Assert.Single(flow.StartPorts, port => port.Name == WorkPath);
        Assert.Equal("/tmp/work", fixedPort.Value);
        Assert.False(fixedPort.RequiresInput);
        MafStepInput input = flow.Steps[0].Inputs.Assemble(new MafStepInputContext(
            new ExecutionOwnerId("1"),
            flow.Steps[0].Id,
            [],
            new Dictionary<PortName, string> { [MafFlowDefinition.ModelPort] = "test-model" },
            "test-model")).Single(item => item.Port == WorkPath);
        Assert.Equal("/tmp/work", input.Text);
    }

    [Fact(DisplayName = "容器输出解析到成员端口")]
    public void Resolves_container_outputs_to_members()
    {
        ErrorOr<IReadOnlyList<MafFlowDefinition>> assembled = Assemble(ContainerOutput());
        Assert.False(assembled.IsError, Describe(assembled.ErrorsOrEmptyList));
        MafFlowDefinition flow = Assert.Single(assembled.Value);
        Assert.Equal(2, flow.Steps.Count);
        Assert.Equal(2, flow.Containers.Count);
        Assert.Contains(flow.Edges, edge => edge.From == flow.Steps[0].Id);

        PortName body = new("正文");
        MafStepInput input = flow.Steps[1].Inputs.Assemble(new MafStepInputContext(
            new ExecutionOwnerId("1"),
            flow.Steps[1].Id,
            [new MafStepOutput(flow.Steps[0].Id, body, "全文")],
            new Dictionary<PortName, string>
            {
                [Outline] = "大纲文本",
                [MafFlowDefinition.ModelPort] = "test-model",
            },
            "test-model")).Single(item => item.Port == new PortName("全文"));
        Assert.Equal("全文", input.Text);
    }

    [Fact(DisplayName = "装配上下文端口与输出计划")]
    public void Assembles_context_ports_and_output_plan()
    {
        ErrorOr<IReadOnlyList<MafFlowDefinition>> assembled = Assemble(ContextFlow());
        Assert.False(assembled.IsError, Describe(assembled.ErrorsOrEmptyList));

        MafFlowDefinition flow = Assert.Single(assembled.Value);
        MafStep producer = flow.Steps.Single(step => step.Label == "提供");
        MafStep consumer = flow.Steps.Single(step => step.Label == "读取");
        MafOutputPort output = Assert.Single(producer.OutputPlan);
        MafStepInput input = consumer.Inputs.Assemble(new MafStepInputContext(
            new ExecutionOwnerId("1"),
            consumer.Id,
            [new MafStepOutput(producer.Id, new PortName("上下文"), "上下文值")],
            new Dictionary<PortName, string> { [MafFlowDefinition.ModelPort] = "test-model" },
            "test-model")).Single(item => item.Port.Value == "上下文");

        Assert.Equal(ExecutionPortKind.Context, output.Kind);
        Assert.False(output.Required);
        Assert.Equal(ExecutionPortKind.Context, input.Kind);
        Assert.Equal(ExecutionPortRole.Content, input.Role);
        Assert.Equal("上下文值", input.Text);
        Assert.Equal("上下文值", Assert.Single(input.Context).Text);
    }

    [Fact(DisplayName = "装配触发端口与反向条件")]
    public void Assembles_trigger_ports_and_negative_condition()
    {
        ErrorOr<IReadOnlyList<MafFlowDefinition>> assembled = Assemble(Trigger());
        Assert.False(assembled.IsError, Describe(assembled.ErrorsOrEmptyList));

        MafFlowDefinition flow = Assert.Single(assembled.Value);
        MafStep producer = flow.Steps.Single(step => step.Label == "产生");
        MafStep consumer = flow.Steps.Single(step => step.Label == "放行");
        MafOutputPort output = producer.OutputPlan.Single(port => port.Name.Value == "计划");
        MafStepInput input = consumer.Inputs.Assemble(new MafStepInputContext(
            new ExecutionOwnerId("1"),
            consumer.Id,
            [new MafStepOutput(producer.Id, new PortName("计划"), "计划值")],
            new Dictionary<PortName, string> { [MafFlowDefinition.ModelPort] = "test-model" },
            "test-model")).Single(item => item.Port.Value == "批准");

        Assert.Equal(ExecutionPortKind.Text, output.Kind);
        Assert.True(output.Trigger);
        Assert.Equal(ExecutionPortKind.Text, input.Kind);
        Assert.Equal(ExecutionPortRole.Content, input.Role);
        Assert.Equal(MafTriggerCondition.Negative, input.Condition);
        Assert.Equal("计划值", input.Text);
    }

    [Fact(DisplayName = "装配无固定值的开始常量端口")]
    public void Assembles_start_constant_port_without_value()
    {
        ErrorOr<IReadOnlyList<MafFlowDefinition>> assembled = Assemble(StartConstant());
        Assert.False(assembled.IsError, Describe(assembled.ErrorsOrEmptyList));

        MafFlowDefinition flow = Assert.Single(assembled.Value);
        MafStartPort constant = flow.StartPorts.Single(port => port.Name == WorkPath);
        MafStep step = Assert.Single(flow.Steps);
        MafStepInput input = step.Inputs.Assemble(new MafStepInputContext(
            new ExecutionOwnerId("1"),
            step.Id,
            [],
            new Dictionary<PortName, string>
            {
                [WorkPath] = "/tmp/work",
                [MafFlowDefinition.ModelPort] = "test-model",
            },
            "test-model")).Single(item => item.Port == WorkPath);

        Assert.Equal(ExecutionPortKind.Text, constant.Kind);
        Assert.Equal(MafPortMode.Constant, constant.Mode);
        Assert.Equal(-1, input.Group);
        Assert.Equal("/tmp/work", input.Text);
    }

    [Fact(DisplayName = "普通用途的 MODEL_NAME 开始端口进入定义")]
    public void Ordinary_model_name_start_port_is_kept()
    {
        ErrorOr<IReadOnlyList<MafFlowDefinition>> assembled = Assemble(ModelNameInput());
        Assert.False(assembled.IsError, Describe(assembled.ErrorsOrEmptyList));

        MafFlowDefinition flow = Assert.Single(assembled.Value);
        MafStartPort port = Assert.Single(flow.StartPorts,
            candidate => candidate.Name == MafFlowDefinition.ModelPort);
        Assert.True(port.RequiresInput);
        MafStep step = Assert.Single(flow.Steps);
        MafStepInput input = step.Inputs.Assemble(new MafStepInputContext(
            new ExecutionOwnerId("1"),
            step.Id,
            [],
            new Dictionary<PortName, string> { [MafFlowDefinition.ModelPort] = "输入值" },
            string.Empty)).Single(item => item.Port == Goal);

        Assert.Equal("输入值", input.Text);
    }

    [Fact(DisplayName = "非常量开始端口带固定值时步骤输入取声明值")]
    public void Value_start_port_supplies_the_declared_value()
    {
        ErrorOr<IReadOnlyList<MafFlowDefinition>> assembled = Assemble(ValueStart());
        Assert.False(assembled.IsError, Describe(assembled.ErrorsOrEmptyList));

        MafFlowDefinition flow = Assert.Single(assembled.Value);
        MafStartPort port = Assert.Single(flow.StartPorts, candidate => candidate.Name == new PortName("背景"));
        Assert.Equal("固定背景", port.Value);
        Assert.False(port.RequiresInput);
        MafStep step = Assert.Single(flow.Steps);
        MafStepInput input = step.Inputs.Assemble(new MafStepInputContext(
            new ExecutionOwnerId("1"),
            step.Id,
            [],
            new Dictionary<PortName, string>(),
            string.Empty)).Single(item => item.Port == Goal);

        Assert.Equal("固定背景", input.Text);
    }

    private static FlowDescriptionSet ModelNameInput() => new(
        [],
        [
            new FlowEntry("模型名输入", null,
                [new PortDescription(MafFlowDefinition.ModelPort.Value, "Text")],
                new NodeDefinitionDescription
                {
                    Name = "确认",
                    Kind = "Approval",
                    Inputs = [new InputPortDescription(Goal.Value, "Text")],
                    From =
                    [
                        new FromGroupDescription(
                        [
                            new FromLinkDescription(Goal.Value, $"@{MafFlowDefinition.ModelPort.Value}"),
                        ]),
                    ],
                }),
        ]);

    private static FlowDescriptionSet ValueStart() => new(
        [],
        [
            new FlowEntry("固定开始", null,
                [new PortDescription("背景", "Text", Value: "固定背景")],
                new NodeDefinitionDescription
                {
                    Name = "确认",
                    Kind = "Approval",
                    Inputs = [new InputPortDescription(Goal.Value, "Text")],
                    From =
                    [
                        new FromGroupDescription(
                        [
                            new FromLinkDescription(Goal.Value, "@背景"),
                        ]),
                    ],
                }),
        ]);

    private static FlowDescriptionSet StartConstant() => new(
        [],
        [
            new FlowEntry("开始常量", null,
                [new PortDescription(WorkPath.Value, "Text", PortModeDescription.Constant), ModelPort()],
                new NodeDefinitionDescription
                {
                    Name = "整体",
                    Kind = "Container",
                    Inputs = [WorkPathInput(), ModelInput()],
                    Bindings = WorkPathBinding(),
                    Nodes =
                    [
                        new NodeDefinitionDescription
                        {
                            Name = "写入",
                            Kind = "Llm",
                            Inputs = [WorkPathInput(), ModelInput()],
                            Bindings = WorkPathBinding(),
                            Outputs = [new PortDescription(Result.Value, "Text")],
                        },
                    ],
                }),
        ]);

    private static FlowDescriptionSet Trigger() => new(
        [],
        [
            new FlowEntry("触发", null, [ModelPort()], new NodeDefinitionDescription
            {
                Name = "整体",
                Kind = "Container",
                Inputs = [ModelInput()],
                Bindings = ModelBinding(),
                Nodes =
                [
                    new NodeDefinitionDescription
                    {
                        Name = "产生",
                        Kind = "Llm",
                        Inputs = [ModelInput()],
                        Bindings = ModelBinding(),
                        Outputs = [new PortDescription("计划", "Text", PortModeDescription.Trigger)],
                    },
                    new NodeDefinitionDescription
                    {
                        Name = "放行",
                        Kind = "Llm",
                        Inputs =
                        [
                            new InputPortDescription("批准", "Text", PortModeDescription.Trigger),
                            ModelInput(),
                        ],
                        Bindings = ModelBinding(),
                        From =
                        [
                            new FromGroupDescription(
                            [
                                new FromLinkDescription("批准", "产生@计划", TriggerConditionDescription.Negative),
                            ]),
                        ],
                        Outputs = [new PortDescription(Result.Value, "Text")],
                    },
                ],
            }),
        ]);

    private static FlowDescriptionSet ContextFlow() => new(
        [],
        [
            new FlowEntry("上下文", null, [ModelPort()], new NodeDefinitionDescription
            {
                Name = "整体",
                Kind = "Container",
                Inputs = [ModelInput()],
                Bindings = ModelBinding(),
                Nodes =
                [
                    new NodeDefinitionDescription
                    {
                        Name = "提供",
                        Kind = "Llm",
                        Inputs = [ModelInput()],
                        Bindings = ModelBinding(),
                        Outputs = [new PortDescription("上下文", "Context")],
                    },
                    new NodeDefinitionDescription
                    {
                        Name = "读取",
                        Kind = "Llm",
                        Inputs = [new InputPortDescription("上下文", "Context"), ModelInput()],
                        Bindings = ModelBinding(),
                        From = [new FromGroupDescription([new FromLinkDescription("上下文", "提供@上下文")])],
                        Outputs = [new PortDescription(Result.Value, "Text")],
                    },
                ],
            }),
        ]);

    private static NodeDefinitionDescription Constant(string name) => new()
    {
        Name = name,
        Kind = "Llm",
        Emission = NodeEmissionDescription.Once,
        Inputs = [ModelInput()],
        Bindings = new Dictionary<string, string>
        {
            [MafFlowDefinition.ModelPort.Value] = $"@{MafFlowDefinition.ModelPort.Value}",
        },
        Outputs = [new PortDescription("大纲", "Text", PortModeDescription.Constant)],
    };

    private static Dictionary<string, string> ModelBinding() => new()
    {
        [MafFlowDefinition.ModelPort.Value] = $"@{MafFlowDefinition.ModelPort.Value}",
    };

    private static FlowDescriptionSet Signal() => new(
        [],
        [
            new FlowEntry("信号", null, [ModelPort()], new NodeDefinitionDescription
            {
                Name = "整体",
                Kind = "Container",
                Inputs = [ModelInput()],
                Bindings = ModelBinding(),
                Nodes =
                [
                    new NodeDefinitionDescription
                    {
                        Name = "产生",
                        Kind = "Llm",
                        Inputs = [ModelInput()],
                        Bindings = ModelBinding(),
                        Outputs = [new PortDescription("计划", "Text")],
                    },
                    new NodeDefinitionDescription
                    {
                        Name = "放行",
                        Kind = "Llm",
                        Inputs = [new InputPortDescription("批准", "Signal"), ModelInput()],
                        Bindings = ModelBinding(),
                        From = [new FromGroupDescription([new FromLinkDescription("批准", "产生@计划")])],
                        Outputs = [new PortDescription(Result.Value, "Text")],
                    },
                ],
            }),
        ]);

    private static FlowDescriptionSet Literal() => new(
        [],
        [
            new FlowEntry("常量来源", null, [ModelPort()], new NodeDefinitionDescription
            {
                Name = "整体",
                Kind = "Container",
                Inputs = [ModelInput()],
                Bindings = ModelBinding(),
                Nodes =
                [
                    new NodeDefinitionDescription
                    {
                        Name = "提供",
                        Kind = "Llm",
                        Inputs = [ModelInput()],
                        Bindings = ModelBinding(),
                        Outputs =
                        [
                            new PortDescription("常量", "Text", PortModeDescription.Constant, Value: "固定值"),
                            new PortDescription("结果", "Text"),
                        ],
                    },
                    new NodeDefinitionDescription
                    {
                        Name = "读取",
                        Kind = "Llm",
                        Inputs =
                        [
                            new InputPortDescription(
                                Input.Value,
                                "Text",
                                PortModeDescription.Constant,
                                Role: InputRoleDescription.Content),
                            new InputPortDescription("动态", "Text"),
                            ModelInput(),
                        ],
                        Bindings = new Dictionary<string, string>
                        {
                            [Input.Value] = "提供@常量",
                            [MafFlowDefinition.ModelPort.Value] = $"@{MafFlowDefinition.ModelPort.Value}",
                        },
                        From = [new FromGroupDescription([new FromLinkDescription("动态", "提供@结果")])],
                        Outputs = [new PortDescription("结论", "Text")],
                    },
                ],
            }),
        ]);

    private static FlowDescriptionSet MultipleEntries() => new(
        [],
        [
            new FlowEntry("多入口", null, [ModelPort()], new NodeDefinitionDescription
            {
                Name = "整体",
                Kind = "Container",
                Inputs = [ModelInput()],
                Bindings = ModelBinding(),
                Nodes =
                [
                    new NodeDefinitionDescription
                    {
                        Name = "成员",
                        Kind = "Llm",
                        Inputs = [ModelInput()],
                        Bindings = ModelBinding(),
                        Outputs = [new PortDescription("结果", "Text")],
                    },
                    new NodeDefinitionDescription
                    {
                        Name = "目标",
                        Kind = "Llm",
                        Inputs = [ModelInput()],
                        Bindings = ModelBinding(),
                        Outputs = [new PortDescription("结果", "Text")],
                    },
                ],
            }),
        ]);

    private static FlowDescriptionSet ControlInput() => new(
        [],
        [
            new FlowEntry("控制输入", null, [new PortDescription(Goal.Value, "Text"), ModelPort()], new NodeDefinitionDescription
            {
                Name = "整体",
                Kind = "Container",
                Inputs = [new InputPortDescription(Goal.Value, "Text"), ModelInput()],
                Bindings = new Dictionary<string, string>
                {
                    [MafFlowDefinition.ModelPort.Value] = $"@{MafFlowDefinition.ModelPort.Value}",
                },
                From = [new FromGroupDescription([new FromLinkDescription(Goal.Value, $"@{Goal.Value}")])],
                Nodes =
                [
                    new NodeDefinitionDescription
                    {
                        Name = "成员",
                        Kind = "Llm",
                        Inputs =
                        [
                            new InputPortDescription("控制", "Text", Role: InputRoleDescription.Control),
                            ModelInput(),
                        ],
                        Bindings = ModelBinding(),
                        From = [new FromGroupDescription([new FromLinkDescription("控制", $"@{Goal.Value}")])],
                        Outputs = [new PortDescription("结果", "Text")],
                    },
                ],
            }),
        ]);

    private static FlowDescriptionSet Fixed() => new(
        [],
        [
            new FlowEntry("固定值", null,
                [new PortDescription(WorkPath.Value, "Text", PortModeDescription.Constant, Value: "/tmp/work"), ModelPort()],
                new NodeDefinitionDescription
                {
                    Name = "整体",
                    Kind = "Container",
                    Inputs = [WorkPathInput(), ModelInput()],
                    Bindings = WorkPathBinding(),
                    Nodes =
                    [
                        new NodeDefinitionDescription
                        {
                            Name = "写入",
                            Kind = "Llm",
                            Inputs = [WorkPathInput(), ModelInput()],
                            Bindings = WorkPathBinding(),
                            Outputs = [new PortDescription(Result.Value, "Text")],
                        },
                    ],
                }),
        ]);

    private static InputPortDescription WorkPathInput() =>
        new(WorkPath.Value, "Text", PortModeDescription.Constant, Role: InputRoleDescription.Content);

    private static Dictionary<string, string> WorkPathBinding() => new()
    {
        [WorkPath.Value] = $"@{WorkPath.Value}",
        [MafFlowDefinition.ModelPort.Value] = $"@{MafFlowDefinition.ModelPort.Value}",
    };

    private static FlowDescriptionSet ContainerOutput() => new(
        [
            new NodeDefinitionDescription
            {
                Name = "撰写正文",
                Kind = "Llm",
                Emission = NodeEmissionDescription.Once,
                Inputs = [OutlineInput(), ModelInput()],
                Outputs = [new PortDescription("正文", "Text", PortModeDescription.Constant)],
            },
            new NodeDefinitionDescription
            {
                Name = "包装",
                Kind = "Container",
                Inputs = [OutlineInput(), ModelInput()],
                Outputs = [new PortDescription("正文", "Text", PortModeDescription.Constant, Ref: "撰写@正文")],
                Nodes =
                [
                    new NodeReferenceDescription
                    {
                        Label = "撰写",
                        Use = "撰写正文",
                        Bindings = OutlineBinding(),
                    },
                ],
            },
        ],
        [
            new FlowEntry("容器输出", null,
                [new PortDescription(Outline.Value, "Text", PortModeDescription.Constant), ModelPort()],
                new NodeDefinitionDescription
                {
                    Name = "整体",
                    Kind = "Container",
                    Inputs = [OutlineInput(), ModelInput()],
                    Bindings = OutlineBinding(),
                    Nodes =
                    [
                        new NodeReferenceDescription
                        {
                            Label = "成稿",
                            Use = "包装",
                            Bindings = OutlineBinding(),
                        },
                        new NodeDefinitionDescription
                        {
                            Name = "校对",
                            Kind = "Llm",
                            Inputs =
                            [
                                new InputPortDescription("全文", "Text", PortModeDescription.Constant, Role: InputRoleDescription.Content),
                                ModelInput(),
                            ],
                            Bindings = new Dictionary<string, string>
                            {
                                ["全文"] = "成稿@正文",
                                [MafFlowDefinition.ModelPort.Value] = $"@{MafFlowDefinition.ModelPort.Value}",
                            },
                            Outputs = [new PortDescription(Result.Value, "Text")],
                        },
                    ],
                }),
        ]);

    private static InputPortDescription OutlineInput() =>
        new(Outline.Value, "Text", PortModeDescription.Constant, Role: InputRoleDescription.Content);

    private static Dictionary<string, string> OutlineBinding() => new()
    {
        [Outline.Value] = $"@{Outline.Value}",
        [MafFlowDefinition.ModelPort.Value] = $"@{MafFlowDefinition.ModelPort.Value}",
    };
}
