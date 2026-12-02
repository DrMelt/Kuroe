using ErrorOr;
using Kuroe.FlowDescription.Compilation;
using Kuroe.FlowDescription.Compilation.Library;
using Kuroe.FlowDescription.Description.Shared;
using Kuroe.FlowDescription.Semantics;
using Kuroe.Host.Ability.Node.Approval;
using Kuroe.Host.Ability.Node.Input;
using Kuroe.Host.Ability.Node.Llm;
using Kuroe.Host.FlowIntegration.GraphFlow.NodeExecution;
using Kuroe.Maf.Definition;
using Kuroe.Kernel.Tasks.Shared;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Maf.Compilation.Tests;

/// <summary>MAF 装配对语义计划的承接：控制输入省略、环与容器目标诊断。</summary>
public sealed class MafFlowSemanticsTests
{
    private static readonly PortName Goal = new("目标");
    private static readonly PortName Result = new("结果");

    [Fact(DisplayName = "未接线控制输入不阻止装配")]
    public void Omitted_control_input_does_not_block_assembly()
    {
        ErrorOr<IReadOnlyList<MafFlowDefinition>> assembled = Assemble(ControlOmitted());

        Assert.False(assembled.IsError, Describe(assembled.ErrorsOrEmptyList));
        MafFlowDefinition flow = Assert.Single(assembled.Value);
        Assert.Single(flow.Steps);
    }

    [Fact(DisplayName = "带开始组的环可以装配")]
    public void Cycle_with_a_start_group_assembles()
    {
        ErrorOr<IReadOnlyList<MafFlowDefinition>> assembled = Assemble(Cycle());

        Assert.False(assembled.IsError, Describe(assembled.ErrorsOrEmptyList));
        Assert.Equal(2, Assert.Single(assembled.Value).Steps.Count);
    }

    [Fact(DisplayName = "容器触发门控装配为容器定义")]
    public void Container_gate_assembles_as_a_container()
    {
        ErrorOr<IReadOnlyList<MafFlowDefinition>> assembled = Assemble(ContainerGate());

        Assert.False(assembled.IsError, Describe(assembled.ErrorsOrEmptyList));
        MafFlowDefinition flow = Assert.Single(assembled.Value);
        MafContainer container = Assert.Single(flow.Containers);
        Assert.Single(container.Gates);
        Assert.Equal(5, container.MaxExecutions);
    }

    [Fact(DisplayName = "多成员容器输出装配为容器发布节点")]
    public void Multi_member_container_output_assembles_as_a_publishing_node()
    {
        ErrorOr<IReadOnlyList<MafFlowDefinition>> assembled = Assemble(MultiMemberContainerOutput());

        Assert.False(assembled.IsError, Describe(assembled.ErrorsOrEmptyList));
        MafFlowDefinition flow = Assert.Single(assembled.Value);
        MafContainer container = Assert.Single(flow.Containers);
        Assert.Equal(2, container.Members.Count);
        Assert.Single(container.Outputs);
    }

    private static ErrorOr<IReadOnlyList<MafFlowDefinition>> Assemble(FlowDescriptionSet document)
    {
        FlowDescriptionCompiler compiler = new(
            TestTypeFiles.Registry(),
            new NodeLibraryExpander(),
            new FlowSemanticsAnalyzer());
        MafNodeExecutions executions = new();
        executions.Register(LlmNodeTypes.Name, type => LlmNodeExecution.Bind(type, TestTypeFiles.Runners));
        executions.Register(InputNodeTypes.Name, type => InputNodeExecution.Bind(type, TestTypeFiles.Runners));
        executions.Register(ApprovalNodeTypes.Name, type => ApprovalNodeExecution.Bind(type, TestTypeFiles.Runners));

        return new MafFlowAssembler(compiler, executions).Assemble(LlmTestDefaults.Apply(document));
    }

    private static string Describe(IReadOnlyList<Error> errors) =>
        string.Join("；", errors.Select(error => error.Description));

    private static FlowDescriptionSet ControlOmitted() => new(
        [],
        [
            new FlowEntry("控制省略", null, [new PortDescription(Goal.Value, "Text"), ModelPort()], new NodeDefinitionDescription
            {
                Name = "整体",
                Kind = "Container",
                Inputs = [new InputPortDescription(Goal.Value, "Text"), ModelInput()],
                Bindings = ModelBinding(),
                From = [new FromGroupDescription([new FromLinkDescription(Goal.Value, $"@{Goal.Value}")])],
                Forwarding = new Dictionary<string, ForwardModeDescription>
                {
                    [Goal.Value] = ForwardModeDescription.Constant,
                },
                Nodes =
                [
                    new NodeDefinitionDescription
                    {
                        Name = "成员",
                        Kind = "Llm",
                        Inputs =
                        [
                            new InputPortDescription("控制", "Text", Optional: true),
                            new InputPortDescription(Goal.Value, "Text"),
                            ModelInput(),
                        ],
                        Bindings = GoalBinding(),
                        Outputs = [new PortDescription(Result.Value, "Text")],
                    },
                ],
            }),
        ]);

    private static FlowDescriptionSet Cycle() => new(
        [],
        [
            new FlowEntry("环", null, [new PortDescription(Goal.Value, "Text"), ModelPort()], new NodeDefinitionDescription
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
                        Inputs = [new InputPortDescription("输入", "Text"), ModelInput()],
                        Bindings = ModelBinding(),
                        From =
                        [
                            new FromGroupDescription([new FromLinkDescription("输入", $"@{Goal.Value}")]),
                            new FromGroupDescription([new FromLinkDescription("输入", "目标@结果")]),
                        ],
                        Outputs = [new PortDescription(Result.Value, "Text")],
                    },
                    new NodeDefinitionDescription
                    {
                        Name = "目标",
                        Kind = "Llm",
                        Inputs = [new InputPortDescription("输入", "Text"), ModelInput()],
                        Bindings = ModelBinding(),
                        From = [new FromGroupDescription([new FromLinkDescription("输入", "成员@结果")])],
                        Outputs = [new PortDescription(Result.Value, "Text")],
                    },
                ],
            }),
        ]);

    private static FlowDescriptionSet ContainerGate() => new(
        [],
        [
            new FlowEntry("容器门控", null, [GoalPort(), new PortDescription("闸", "Signal"), ModelPort()], new NodeDefinitionDescription
            {
                Name = "整体",
                Kind = "Container",
                MaxExecutions = 5,
                Inputs =
                [
                    new InputPortDescription("把关", "Signal", Optional: true),
                    new InputPortDescription(Goal.Value, "Text"),
                    ModelInput(),
                ],
                Bindings = ModelBinding(),
                From =
                [
                    new FromGroupDescription(
                    [
                        new FromLinkDescription("把关", "@闸"),
                        new FromLinkDescription(Goal.Value, $"@{Goal.Value}"),
                    ]),
                ],
                Forwarding = new Dictionary<string, ForwardModeDescription>
                {
                    ["把关"] = ForwardModeDescription.Signal,
                    [Goal.Value] = ForwardModeDescription.Constant,
                },
                Nodes =
                [
                    new NodeDefinitionDescription
                    {
                        Name = "成员",
                        Kind = "Llm",
                        Inputs = [GoalInput(), ModelInput()],
                        Bindings = GoalBinding(),
                        Outputs = [new PortDescription(Result.Value, "Text")],
                    },
                ],
            }),
        ]);

    private static FlowDescriptionSet MultiMemberContainerOutput() => new(
        [],
        [
            new FlowEntry("多成员输出", null, [GoalPort(), ModelPort()], new NodeDefinitionDescription
            {
                Name = "整体",
                Kind = "Container",
                Inputs = [GoalInput(), ModelInput()],
                Bindings = GoalBinding(),
                Outputs = [new PortDescription(Result.Value, "Text")],
                Publish = new PublishDescription(
                    Sources: new Dictionary<string, string> { [Result.Value] = "成员@结果" }),
                Nodes =
                [
                    new NodeDefinitionDescription
                    {
                        Name = "成员",
                        Kind = "Llm",
                        Inputs = [GoalInput(), ModelInput()],
                        Bindings = GoalBinding(),
                        Outputs = [new PortDescription(Result.Value, "Text")],
                    },
                    new NodeDefinitionDescription
                    {
                        Name = "目标",
                        Kind = "Llm",
                        Inputs = [GoalInput(), ModelInput()],
                        Bindings = GoalBinding(),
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
        new(Goal.Value, "Text");

    private static InputPortDescription ModelInput() =>
        new(MafFlowDefinition.ModelPort.Value, "Text");

    private static Dictionary<string, string> GoalBinding() => new()
    {
        [Goal.Value] = $"@{Goal.Value}",
        [MafFlowDefinition.ModelPort.Value] = $"@{MafFlowDefinition.ModelPort.Value}",
    };

    private static Dictionary<string, string> ModelBinding() => new()
    {
        [MafFlowDefinition.ModelPort.Value] = $"@{MafFlowDefinition.ModelPort.Value}",
    };
}
