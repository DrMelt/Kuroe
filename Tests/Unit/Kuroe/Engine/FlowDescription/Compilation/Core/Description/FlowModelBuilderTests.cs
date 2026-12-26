using ErrorOr;
using Kuroe.FlowDescription.Compilation.Contract;
using Kuroe.FlowDescription.Compilation.Contract.NodeType;
using Kuroe.FlowDescription.Compilation.NodeType;
using Kuroe.FlowDescription.Definition.Contract.Flow;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.FlowDescription.Definition.Contract.Validation;
using Kuroe.FlowDescription.Description.Contract;
using Kuroe.FlowDescription.Description.Contract.Reporting;
using Kuroe.FlowDescription.Semantics;
using Kuroe.Host.Ability.Node.Container;
using Xunit;
using Kuroe.FlowDescription.Compilation.Library;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.FlowDescription.Compilation.Tests.Description;

/// <summary>流程描述到图模型的构造：端口类型名按注册表解析，自定义类型经编译入口传入的注册表解析。</summary>
public sealed class FlowModelBuilderTests
{
    [Fact(DisplayName = "未注册的端口类型在编译时被拒绝")]
    public void UnregisteredPortTypeIsRejected()
    {
        NodeTypeDescriptionRegistry types = new();
        ContainerNodeTypeDescriptions.RegisterInto(types);
        types.Register(new TestLeafDescription());
        IFlowDescriptionCompiler compiler = new FlowDescriptionCompiler(types, new NodeLibraryExpander(), new FlowSemanticsAnalyzer());
        FlowDescriptionSet document = new(
            [],
            [
                new FlowEntry(
                    "默认",
                    null,
                    [new PortDescription("目标", "Bogus")],
                    ValidRoot()),
            ]);

        ErrorOr<IReadOnlyList<FlowDefinition>> compiled = compiler.Compile(document);

        compiled.AssertErrorsContainCode(FlowErrorCodes.FlowEntry);
    }

    [Fact(DisplayName = "经注册表登记的自定义端口类型参与解析并保留默认模式")]
    public void RegisteredPortTypeIsResolvedAndKeepsItsDefaultMode()
    {
        NodeTypeDescriptionRegistry types = new();
        ContainerNodeTypeDescriptions.RegisterInto(types);
        types.Register(new TestLeafDescription());
        PortTypeRegistry ports = new();
        ports.Register("Audit", PortSemantics.Text, PortMode.Constant, PortMode.Constant);
        IFlowDescriptionCompiler compiler = new FlowDescriptionCompiler(
            types,
            new NodeLibraryExpander(),
            new FlowSemanticsAnalyzer(),
            ports);

        ErrorOr<IReadOnlyList<FlowDefinition>> compiled = compiler.Compile(FlowWithPortType("Audit"));

        Assert.False(compiled.IsError, string.Join("；", compiled.ErrorsOrEmptyList.Select(error => error.Description)));
        Port start = Assert.Single(Assert.Single(compiled.Value).StartPorts);
        Assert.Equal("Audit", start.Type.Name);
        Assert.Equal(PortMode.Constant, start.Mode);
    }

    [Fact(DisplayName = "编译入口默认只为内置端口类型解析")]
    public void DefaultCompilerOnlyResolvesBuiltInPortTypes()
    {
        NodeTypeDescriptionRegistry types = new();
        ContainerNodeTypeDescriptions.RegisterInto(types);
        types.Register(new TestLeafDescription());
        IFlowDescriptionCompiler compiler = new FlowDescriptionCompiler(
            types,
            new NodeLibraryExpander(),
            new FlowSemanticsAnalyzer());

        ErrorOr<IReadOnlyList<FlowDefinition>> compiled = compiler.Compile(FlowWithPortType("Audit"));

        compiled.AssertErrorsContainCode(FlowErrorCodes.FlowEntry);
    }

    private static FlowDescriptionSet FlowWithPortType(string type) => new(
        [],
        [
            new FlowEntry(
                "默认",
                null,
                [new PortDescription("目标", type, PortModeDescription.Constant, Value: "内容")],
                ValidRoot()),
        ]);

    private static NodeDefinitionDescription ValidRoot() => new()
    {
        Name = "整体",
        Kind = ContainerNodeTypes.Name.Value,
        Nodes =
        [
            new NodeDefinitionDescription
            {
                Name = "叶子",
                Kind = "TestLeaf",
            },
        ],
    };

    private sealed class TestLeafDescription : INodeTypeDescription
    {
        private static readonly NodeTypeShape LeafShape = new()
        {
            DispatchesExecutions = true,
        };

        public NodeKind Kind { get; } = new("TestLeaf");

        public NodeTypeShape Shape => LeafShape;

        public IReadOnlyList<ParameterField> Fields => [];

        public INodeType Read(IParameterReader values, ValidationMessageHandler fail) => new TestLeafType();

        private sealed class TestLeafType : INodeType, INodeTypeValidation
        {
            public NodeKind Kind => new("TestLeaf");

            public NodeTypeShape Shape => LeafShape;

            public void Validate(NodeSpec node, NodeScope scope, ValidationErrorHandler fail)
            {
            }
        }
    }
}
