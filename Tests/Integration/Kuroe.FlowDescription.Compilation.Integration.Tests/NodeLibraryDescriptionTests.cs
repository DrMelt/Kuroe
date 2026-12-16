using Kuroe.Flow.Graph.Contract.StaticGraph;
using ErrorOr;
using Kuroe.FlowDescription.Description.Contract;
using Kuroe.Host.Ability.Node.Container;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.PortContract;
using Kuroe.FlowDescription.Definition.Contract.Flow;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.Host.Ability.Node.Llm;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;
using Kuroe.FlowDescription.Compilation.Library;

namespace Kuroe.FlowDescription.Compilation.Integration.Tests;

/// <summary>节点库的展开、引用绑定与装载校验：直接编译文档，不经宿主装配。</summary>
public sealed class NodeLibraryDescriptionTests
{
    /// <summary>节点库定义作用域，与 <see cref="ErrorLocation"/> 的作用域取值对应。</summary>
    private const string LibraryScope = "library";

    /// <summary>流程作用域，与 <see cref="ErrorLocation"/> 的作用域取值对应。</summary>
    private const string FlowScope = "flow";

    /// <summary>编译一份流程文档，任一条失败时返回全部错误。</summary>
    private static ErrorOr<IReadOnlyList<FlowGraph>> Compile(string json, bool ensureFromInputs = true)
    {
        ErrorOr<FlowDescriptionSet> document = FlowDescriptionSetSource.Read(json);
        if (document.IsError)
        {
            return document.ErrorsOrEmptyList;
        }

        return GraphCompilerTestHelper.Compile(TestTypeFiles.Registry(), document.Value, ensureFromInputs);
    }

    /// <summary>按名字取展开后的流程定义。</summary>
    private static FlowDefinition Find(string json, FlowName name) =>
        Compile(json).ThrowIfError().Single(flow => flow.Definition.Name == name).Definition;

    /// <summary>按名字取编译后的流程。</summary>
    private static FlowGraph FindCompiled(string json, FlowName name) =>
        Compile(json).ThrowIfError().Single(flow => flow.Definition.Name == name);

    /// <summary>断言编译失败，且错误里有一条与给定预期配对的节点条目错误：判定取错误码与结构化定位，说明全文作展示断言。</summary>
    private static void AssertFails(string json, ExpectedError expected) =>
        AssertErrorsContain(Compile(json, ensureFromInputs: false).ErrorsOrEmptyList, expected);

    [Fact(DisplayName = "流程引用库叶子与容器并带端口绑定")]
    public void FlowReferencesLibraryLeafAndContainerWithPortBinding()
    {
        FlowDefinition flow = Find(LibraryFlow, new FlowName("默认"));

        // 展开后：根容器包住制定计划与交付容器，容器成员名带实例前缀，@计划 绑定为制定计划
        NodeSpec root = flow.RootNode;
        Assert.NotNull(root.Nodes);
        Assert.Equal(2, root.Nodes.Count);
        NodeSpec plan = root.Nodes[0];
        Assert.NotNull(plan.Spec);
        Assert.Equal(LlmNodeTypes.Name, plan.Kind);
        Assert.Equal("@目标", Assert.Single(Assert.Single(plan.From).Links).Ref.Display);

        NodeSpec deliver = root.Nodes[1];
        Assert.NotNull(deliver.Nodes);
        NodeSpec implement = deliver.Nodes[0];
        Assert.Equal(new NodeLabel("实施"), implement.Label);
        Assert.NotNull(implement.Spec);
        Assert.Equal("制定计划@计划", Assert.Single(Assert.Single(implement.From).Links).Ref.Display);
    }

    [Fact(DisplayName = "容器模型槽按流程绑定不同模型")]
    public void ContainerModelSlotBoundToDistinctModelsPerFlow()
    {
        FlowGraph first = FindCompiled(PerFlowModelBinding, new FlowName("成员"));
        ExecutableNode firstImplement = first.Graph.ExecutableNodes.Single(node => node.Label.Value == "实施");
        Assert.Equal("执行者", StaticText(first, firstImplement, new PortName("MODEL_NAME")));

        FlowGraph second = FindCompiled(PerFlowModelBinding, new FlowName("目标"));
        ExecutableNode secondImplement = second.Graph.ExecutableNodes.Single(node => node.Label.Value == "实施");
        Assert.Equal("实施者", StaticText(second, secondImplement, new PortName("MODEL_NAME")));
    }

    /// <summary>按编译视图取执行节点静态端口的值，没有开始端口值。</summary>
    private static string? StaticText(FlowGraph flow, ExecutableNode node, PortName port) =>
        new StaticPortValues(flow.Graph, PortTexts.Empty).For(node, Flow.Graph.Contract.RuntimeGraph.Node.InstanceId.Root).Text(port);

    private static INodeType LlmType() =>
        LlmNodeTypes.Create(new LlmParameters
        {
            Model = new PortName("MODEL_NAME"),
            PromptInputs = [],
        });

    [Fact(DisplayName = "未知引用报告缺失定义")]
    public void UnknownReferenceReportsTheMissingDefinition() =>
        AssertFails(
            UnknownReferenceWithoutStatic,
            ExpectedError.Node("默认", "实施", "引用的节点 不存在 不在节点库。"));

    [Fact(DisplayName = "库容器内成员的上游接线条目必须落在子树或声明端口内，环外成员不可见")]
    public void MemberFromOutsideContainerScopeIsRejected() =>
        AssertFails(
            MemberFromOutOfScope,
            ExpectedError.Library("实施", "From 引用的节点 外来 不在容器 交付 的作用域里。"));

    [Fact(DisplayName = "库执行定义的次数上限非正，未经引用也在库校验阶段拒绝")]
    public void LibraryExecutableWithNonPositiveMaxExecutionsIsRejected() =>
        AssertErrors(
            LibraryErrors(new NodeSpec
            {
                Name = new NodeName("干活库"),
                Label = new NodeLabel("干活库"),
                Type = LlmType(),
                Inputs = [new InputPort(new PortName("MODEL_NAME"), PortTypes.Text)],
                Spec = new ExecutableSpec { MaxExecutions = 0 },
            }),
            Library("干活库", "MaxExecutions 必须是正整数。"));

    [Fact(DisplayName = "库容器定义的非正发布次数上限，未经引用也在库校验阶段拒绝")]
    public void LibraryContainerWithNonPositiveMaxExecutionsIsRejected() =>
        AssertErrors(
            LibraryErrors(new NodeSpec
            {
                Name = new NodeName("干活组"),
                Label = new NodeLabel("干活组"),
                Type = ContainerNodeTypes.Type,
                MaxExecutions = 0,
                Nodes = [new NodeSpec { Name = new NodeName("干活"), Label = new NodeLabel("干活"), Type = LlmType(), Inputs = [new InputPort(new PortName("MODEL_NAME"), PortTypes.Text, "执行者")], Spec = new ExecutableSpec() }],
            }),
            Library("干活组", "MaxExecutions 必须是正整数。"),
            Library("干活", "输入端口 MODEL_NAME 没有来源。"));

    [Fact(DisplayName = "库容器定义必须声明子节点，缺子节点在库校验阶段拒绝")]
    public void LibraryContainerWithoutChildrenIsRejected() =>
        AssertErrors(
            LibraryErrors(new NodeSpec { Name = new NodeName("空组"), Label = new NodeLabel("空组"), Type = ContainerNodeTypes.Type }),
            Library("空组", "容器节点必须声明子节点。"));

    [Fact(DisplayName = "库执行定义不能声明子节点，子节点只属于容器")]
    public void LibraryExecutableWithChildrenIsRejected() =>
        AssertErrors(
            LibraryErrors(new NodeSpec
            {
                Name = new NodeName("干活库"),
                Label = new NodeLabel("干活库"),
                Type = LlmType(),
                Inputs = [new InputPort(new PortName("MODEL_NAME"), PortTypes.Text)],
                Spec = new ExecutableSpec(),
                Nodes = [new NodeSpec
                {
                    Name = new NodeName("干活"),
                    Label = new NodeLabel("干活"),
                    Type = LlmType(),
                    Inputs = [new InputPort(new PortName("MODEL_NAME"), PortTypes.Text)],
                    Spec = new ExecutableSpec(),
                }],
            }),
            Library("干活库", "执行节点与输入节点不能声明子节点，子节点只属于容器。"));

    [Fact(DisplayName = "库容器定义的输出必须有来源")]
    public void LibraryContainerWithExecutionFieldsIsRejected() =>
        AssertErrors(
            LibraryErrors(new NodeSpec
            {
                Name = new NodeName("干活组"),
                Label = new NodeLabel("干活组"),
                Type = ContainerNodeTypes.Type,
                Outputs = [new Port(new PortName("结论"), PortTypes.Text)],
                Nodes = [new NodeSpec { Name = new NodeName("干活"), Label = new NodeLabel("干活"), Type = LlmType(), Inputs = [new InputPort(new PortName("MODEL_NAME"), PortTypes.Text, "执行者")], Spec = new ExecutableSpec() }],
            }),
            Library("干活组", "容器输出端口 结论 没有来源，写 Publish.Sources。"),
            Library("干活", "输入端口 MODEL_NAME 没有来源。"));

    [Fact(DisplayName = "流程名与库作用域名相同时错误仍按流程作用域给出")]
    public void FlowNamedLikeLibraryScopeKeepsFlowErrors()
    {
        ErrorOr<IReadOnlyList<FlowGraph>> compiled = Compile(FlowNamedLikeLibraryScope);

        Assert.NotEmpty(compiled.ErrorsOrEmptyList);
        Assert.All(compiled.ErrorsOrEmptyList, error =>
        {
            Assert.Equal(FlowErrorCodes.FlowEntry, error.Code);
            ErrorLocation location = ErrorLocation.Of(error);
            Assert.Equal(("flow", "节点库"), (location.Scope, location.Flow));
            Assert.StartsWith("流程 节点库", error.Description);
        });
    }

    [Fact(DisplayName = "端口绑定值解析外层成员名")]
    public void PortBindingValueResolvesOuterMemberName()
    {
        FlowDefinition flow = Find(MemberNameBindingFlow, new FlowName("默认"));

        Assert.NotNull(flow.RootNode.Nodes);
        NodeSpec deliver = flow.RootNode.Nodes[1];
        Assert.NotNull(deliver.Nodes);
        NodeSpec group = deliver.Nodes[1];
        Assert.NotNull(group.Nodes);
        NodeSpec implement = group.Nodes[0];
        Assert.Equal(new NodeLabel("实施"), implement.Label);
        Assert.Equal("目标条目@结论", Assert.Single(Assert.Single(implement.From).Links).Ref.Display);
    }

    [Fact(DisplayName = "端口绑定值穿透外层作用域")]
    public void PortBindingValuePassesThroughOuterScope()
    {
        FlowDefinition flow = Find(OuterPortBindingFlow, new FlowName("透传"));

        Assert.NotNull(flow.RootNode.Nodes);
        NodeSpec deliver = flow.RootNode.Nodes[1];
        Assert.NotNull(deliver.Nodes);
        NodeSpec outer = deliver.Nodes[0];
        Assert.NotNull(outer.Nodes);
        NodeSpec implement = outer.Nodes[0];
        Assert.Equal("制定计划@计划", Assert.Single(Assert.Single(implement.From).Links).Ref.Display);
    }

    [Fact(DisplayName = "绑定值带端口选取时端口随绑定展开保留，不退回整份引用")]
    public void PortBindingValueKeepsPortSelection()
    {
        FlowDefinition flow = Find(PortSelectionBindingFlow, new FlowName("默认"));

        Assert.NotNull(flow.RootNode.Nodes);
        NodeSpec deliver = flow.RootNode.Nodes[1];
        Assert.NotNull(deliver.Nodes);
        NodeSpec implement = deliver.Nodes[0];
        Assert.Equal(new PortName("结论"), Assert.Single(Assert.Single(implement.From).Links).Ref.Port);
        Assert.Equal(new NodeLabel("来源"), Assert.Single(Assert.Single(implement.From).Links).Ref.Source);
        Assert.Equal("来源@结论", Assert.Single(Assert.Single(implement.From).Links).Ref.Display);
    }

    [Fact(DisplayName = "引用执行节点继承库定义并注入来源")]
    public void ReferenceExecutableInheritsLibraryDefinitionAndInjectsFrom()
    {
        FlowDefinition flow = Find(ReferenceInheritFlow, new FlowName("默认"));
        Assert.NotNull(flow.RootNode.Nodes);
        NodeSpec reviewed = flow.RootNode.Nodes[1];
        Assert.NotNull(reviewed.Spec);
        Assert.Equal("计划@上下文", Assert.Single(Assert.Single(reviewed.From).Links).Ref.Display);
    }

    [Theory(DisplayName = "非法节点库文档在装载校验阶段被拒绝")]
    [InlineData(LibraryDuplicateName, LibraryScope, "执行", "节点名重复。", Label = "节点名重复")]
    [InlineData(LibraryReferenceAtRoot, LibraryScope, "", "定义条目不能是引用。", Label = "定义条目不能是引用")]
    [InlineData(LibraryLeafFrom, LibraryScope, "执行", "执行节点库定义的接线由引用处提供，不能写 From。", Label = "执行节点库定义的接线由引用处提供")]
    [InlineData(UnknownLibraryReference, LibraryScope, "实施", "引用的节点 不存在 不在节点库。", Label = "不在节点库")]
    [InlineData(UnboundPort, FlowScope, "计划", "端口 @计划 没有绑定来源。", Label = "没有绑定来源")]
    [InlineData(ReferenceWithBody, LibraryScope, "实施", "引用成员不能同时声明子节点。", Label = "引用成员不能同时声明子节点")]
    [InlineData(ReferenceWithParameters, FlowScope, "实施", "引用节点的类型参数由被引用的库定义决定，不写 Parameters。", Label = "引用节点的类型参数由被引用的库定义决定")]
    [InlineData(ContainerWithQuestion, FlowScope, "整体", "字段 Question 不属于 Container 节点。", Label = "字段 Question 不属于 Container 节点")]
    [InlineData(UnknownPortBinding, FlowScope, "交付", "绑定目标 来源 不是已声明的输入端口。", Label = "不是已声明的输入端口")]
    [InlineData(PortNotDeclared, LibraryScope, "实施", "端口 @来源 没有在容器 交付 上声明。", Label = "没有在容器")]
    [InlineData(ReferenceContainerFrom, FlowScope, "交付", "From 组没有覆盖输入端口 MODEL_NAME。", Label = "From 组没有覆盖输入端口 MODEL_NAME")]

    [InlineData(LibraryLeafIn, LibraryScope, "执行", "执行节点库定义的端口由引用处绑定，不能写输入绑定。", Label = "执行节点库定义的端口由引用处绑定")]
    [InlineData(ContainerWithFrom, LibraryScope, "组", "库容器定义不接线，不能声明 From。", Label = "库容器定义不接线")]
    [InlineData(ReferenceWithInputs, FlowScope, "实施", "引用节点不能声明输入端口，端口声明属于被引用的定义。", Label = "引用节点不能声明输入端口")]
    [InlineData(LeafWithInputs, FlowScope, "实施", "输入端口没有绑定与默认值时必须给出一组 From 启动条件。", Label = "输入端口没有绑定与默认值时必须给出一组 From")]

    [InlineData(GroupReferenceWithFrom, FlowScope, "引用组", "From 连接的目标输入端口 结论 没有在节点上声明。", Label = "From 连接的目标输入端口")]
    [InlineData(MemberFromOutOfScope, LibraryScope, "实施", "From 引用的节点 外来 不在容器 交付 的作用域里。", Label = "From 引用的节点")]
    [InlineData(MemberUsesStart, LibraryScope, "实施", "端口 @目标 没有在容器 交付 上声明。", Label = "没有在容器 交付 上声明")]
    [InlineData(MemberGroupOutsideScope, LibraryScope, "成员", "From 引用的节点 局外 不在容器 交付 的作用域里。", Label = "From 引用的节点")]
    [InlineData(MemberGroupUndeclaredPort, LibraryScope, "成员", "端口 @计划 没有在容器 交付 上声明。", Label = "没有在容器")]

    [InlineData(LibraryPortOnInput, LibraryScope, "收集", "输入节点最多声明一个输出端口，回答写入该端口。", Label = "最多声明一个输出端口")]
    [InlineData(LibraryQuestionOnText, LibraryScope, "干活库", "字段 Question 不属于 Llm 节点。", Label = "字段 Question 不属于 Llm 节点")]
    [InlineData(LibraryContainerWithOutputs, LibraryScope, "交付", "容器输出端口 结论 没有来源，写 Publish.Sources。", Label = "容器输出端口 结论 没有来源")]
    [InlineData(MemberReferenceWithOutputs, LibraryScope, "实施", "引用节点不能声明输出端口。", Label = "引用节点不能声明输出端口")]
    [InlineData(LibraryContainerOutMissingMember, LibraryScope, "交付", "容器输出端口 结论 的来源 外部@结论 不在容器 交付 的子树里。", Label = "不在容器 交付 的子树里")]
    [InlineData(LibraryContainerOutBadPort, LibraryScope, "交付", "容器输出端口 结论 的来源 实施@不存在 没有输出端口 不存在。", Label = "没有输出端口 不存在")]
    [InlineData(LibraryContainerOutSubContainer, LibraryScope, "交付", "容器输出端口 结果 的来源 撰写组@结论 没有输出端口 结论。", Label = "没有输出端口 结论")]
    [InlineData(LibraryContainerOutInputContext, LibraryScope, "交付", "输出端口 结果 的类型必须与来源 收集@背景 一致。", Label = "类型必须与来源")]
    [InlineData(ReferenceWithOut, LibraryScope, "实施", "引用节点不能声明输出端口。", Label = "引用节点不能声明输出端口")]
    [InlineData(AssemblyContainerOut, FlowScope, "整体", "输出端口 结论 的来源节点 整体/实施 没有输出端口 不存在。", Label = "没有输出端口")]
    [InlineData(LibraryNameWithAt, LibraryScope, "成员@目标", "节点名不能含 @，@ 是端口引用的分隔符。", Label = "节点名不能含 @")]
    [InlineData(MemberNameWithAt, LibraryScope, "交付", "成员标签 成员@目标 不能含 @，@ 是端口引用的分隔符。", Label = "成员标签 成员@目标 不能含 @")]
    [InlineData(LibraryInputPortWithAt, LibraryScope, "交付", "端口名不能为空或含 @。", Label = "端口名不能为空或含 @")]

    [InlineData(LibraryContainerWithInputDefault, LibraryScope, "交付", "容器输入端口 计划 不能声明默认值，值由引用处的绑定或 From 提供。", Label = "容器输入端口 计划 不能声明默认值")]
    [InlineData(LibraryContainerWithDuplicateInputs, LibraryScope, "交付", "输入端口 计划 重复。", Label = "输入端口 计划 重复")]
    public void InvalidLibraryFailsLoading(string flowsJson, string scope, string node, string description) =>
        AssertFails(
            flowsJson,
            scope == LibraryScope
                ? ExpectedError.Library(node, description)
                : ExpectedError.Node("默认", node, description));

    [Fact(DisplayName = "容器输出端口的来源引用缺少 @ 按节点条目错误拒绝")]
    public void ContainerOutputSourceWithoutAtIsRejected() =>
        AssertFails(
            LeafWithOut,
            new ExpectedError(
                FlowErrorCodes.FlowEntry,
                ErrorLocation.LibraryNode("实施"),
                "端口引用 实施 缺少 @，必须写 来源@端口 或 @端口。"));

    /// <summary>流程名取库作用域的固定文本，用于验证错误按流程作用域给出。</summary>
    private const string FlowNamedLikeLibraryScope = """
        {
          "Flows": [
            {
              "Name": "节点库",
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Inputs": [{ "Name": "计划" }],
                "Nodes": [ { "Name": "干活", "Kind": "Llm" } ]
              }
            }
          ]
        }
        """;

    private const string LibraryFlow = """
        {
          "Nodes": [
            { "Name": "执行", "Kind": "Llm" },
            {
              "Name": "交付",
              "Kind": "Container",
              "Inputs": [{ "Name": "计划" }, { "Name": "MODEL_NAME", "Type": "Text" }],
              "Nodes": [
                { "Label": "实施", "Use": "执行", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "计划": "@计划" } ] }
              ]
            }
          ],
          "Flows": [
            {
              "Name": "默认",
              "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }],
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ], "Nodes": [
              { "Name": "制定计划", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "计划", "Type": "Text" }], "From": [ { "目标": "@目标" } ] },
              { "Label": "交付", "Use": "交付", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "计划": "制定计划@计划" } ] }
                ]
              }
            }
          ]
        }
        """;
    /// <summary>库容器定义的输入端口声明默认值，绑定接口没有默认值语义。</summary>
    private const string LibraryContainerWithInputDefault = """
        {
          "Nodes": [
            { "Name": "执行", "Kind": "Llm" },
            {
              "Name": "交付",
              "Kind": "Container",
              "Inputs": [{ "Name": "计划", "Default": "固定计划" }, { "Name": "MODEL_NAME", "Type": "Text" }],
              "Nodes": [
                { "Label": "实施", "Use": "执行", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "计划": "@计划" } ] }
              ]
            }
          ],
          "Flows": [
            {
              "Name": "默认",
              "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }],
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "From": [ { "目标": "@目标" } ], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Nodes": [
                  { "Name": "制定计划", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "计划", "Type": "Text" }], "From": [ { "目标": "@目标" } ] },
                  { "Label": "交付", "Use": "交付", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "计划": "制定计划@计划" } ] }
                ]
              }
            }
          ]
        }
        """;

    /// <summary>库容器定义的输入端口名重复，端口名在同一节点内唯一。</summary>
    private const string LibraryContainerWithDuplicateInputs = """
        {
          "Nodes": [
            { "Name": "执行", "Kind": "Llm" },
            {
              "Name": "交付",
              "Kind": "Container",
              "Inputs": [{ "Name": "计划" }, { "Name": "计划" }, { "Name": "MODEL_NAME", "Type": "Text" }],
              "Nodes": [
                { "Label": "实施", "Use": "执行", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "计划": "@计划" } ] }
              ]
            }
          ],
          "Flows": [
            {
              "Name": "默认",
              "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }],
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "From": [ { "目标": "@目标" } ], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Nodes": [
                  { "Name": "制定计划", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "计划", "Type": "Text" }], "From": [ { "目标": "@目标" } ] },
                  { "Label": "交付", "Use": "交付", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "计划": "制定计划@计划" } ] }
                ]
              }
            }
          ]
        }
        """;

    /// <summary>库容器内成员的上游接线条目引用环外节点，装配校验拒绝。</summary>
    private const string MemberFromOutOfScope = """
        {
          "Nodes": [
            { "Name": "干活库", "Kind": "Llm", "Inputs": [{ "Name": "结论", "Type": "Signal", "Optional": true }] },
            {
              "Name": "交付",
              "Kind": "Container",
              "Inputs": [{ "Name": "计划" }, { "Name": "MODEL_NAME", "Type": "Text" }],
              "Nodes": [
                { "Label": "实施", "Use": "干活库", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "结论": "外来@结论" } ] }
              ]
            }
          ],
          "Flows": [
            {
              "Name": "默认",
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Nodes": [
                  { "Label": "交付组", "Use": "交付", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "计划": "@目标" } ] }
                ]
              }
            }
          ]
        }
        """;
    /// <summary>库容器成员直接引用开始端口，容器外的来源不可见。</summary>
    private const string MemberUsesStart = """
        {
          "Nodes": [
            { "Name": "执行", "Kind": "Llm" },
            { "Name": "交付", "Kind": "Container", "Inputs": [{ "Name": "MODEL_NAME", "Type": "Text" }], "Nodes": [ { "Label": "实施", "Use": "执行", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ] } ] }
          ],
          "Flows": [
            { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }], "Root": { "Label": "交付", "Use": "交付", "Bindings": { "MODEL_NAME": "@MODEL_NAME" } } }
          ]
        }
        """;

    private const string PerFlowModelBinding = """
        {
          "Nodes": [
            { "Name": "执行", "Kind": "Llm" },
            { "Name": "交付", "Kind": "Container",
              "Inputs": [{ "Name": "计划" }, { "Name": "MODEL_NAME", "Type": "Text" }],
              "Nodes": [
                { "Label": "实施", "Use": "执行", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "计划": "@计划" } ] }
              ] }
          ],
          "Flows": [
            {
              "Name": "成员",
              "Ports": [
                { "Name": "目标", "Type": "Text" },
                { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "执行者" }
              ],
              "Root": { "Name": "整体", "Kind": "Container",
              "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }],
              "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
              "From": [ { "目标": "@目标" } ],
              "Nodes": [
                { "Name": "制定计划", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "计划", "Type": "Text" }], "From": [ { "目标": "@目标" } ] },
                { "Label": "交付", "Use": "交付", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "计划": "制定计划@计划" } ] }
              ] }
            },
            {
              "Name": "目标",
              "Ports": [
                { "Name": "目标", "Type": "Text" },
                { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "实施者" }
              ],
              "Root": { "Name": "整体", "Kind": "Container",
              "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }],
              "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
              "From": [ { "目标": "@目标" } ],
              "Nodes": [
                { "Name": "制定计划", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "计划", "Type": "Text" }], "From": [ { "目标": "@目标" } ] },
                { "Label": "交付", "Use": "交付", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "计划": "制定计划@计划" } ] }
              ] }
            }
          ]
        }
        """;

    private const string LibraryDuplicateName = """
        { "Nodes": [
          { "Name": "执行", "Kind": "Llm" },
          { "Name": "执行", "Kind": "Llm" }
        ], "Flows": [] }
        """;

    private const string LibraryReferenceAtRoot = """
        { "Nodes": [ { "Name": "执行", "Kind": "Llm" }, { "Label": "副本", "Use": "执行" } ], "Flows": [] }
        """;

    private const string LibraryLeafFrom = """
        { "Nodes": [ { "Name": "执行", "Kind": "Llm", "From": [ { "计划": "制定计划@计划" } ] } ], "Flows": [] }
        """;

    private const string UnknownLibraryReference = """
        { "Nodes": [
          { "Name": "执行", "Kind": "Llm" },
          { "Name": "交付", "Kind": "Container", "Nodes": [ { "Label": "实施", "Use": "不存在", "Bindings": { "MODEL_NAME": "@MODEL_NAME" } } ] }
        ], "Flows": [
          { "Name": "默认", "Root": { "Label": "交付", "Use": "交付" } }
        ] }
        """;

    private const string UnknownReferenceWithoutStatic = """
        { "Nodes": [ { "Name": "执行", "Kind": "Llm" } ], "Flows": [
          { "Name": "默认", "Root": { "Name": "交付", "Kind": "Container", "Nodes": [ { "Label": "实施", "Use": "不存在" } ] } }
        ] }
        """;

    private const string UnboundPort = """
        { "Nodes": [
          { "Name": "执行", "Kind": "Llm" },
          { "Name": "交付", "Kind": "Container", "Inputs": [{ "Name": "计划" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Nodes": [ { "Label": "实施", "Use": "执行", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "计划": "@计划" } ] } ] }
        ], "Flows": [
          { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }], "Root": { "Label": "交付", "Use": "交付", "Bindings": { "MODEL_NAME": "@MODEL_NAME" } } }
        ] }
        """;

    private const string PortNotDeclared = """
        { "Nodes": [
          { "Name": "执行", "Kind": "Llm" },
          { "Name": "交付", "Kind": "Container", "Inputs": [{ "Name": "计划" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Nodes": [ { "Label": "实施", "Use": "执行", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "来源": "@来源" } ] } ] }
        ], "Flows": [
          { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }], "Root": { "Label": "交付", "Use": "交付", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "计划": "@目标" } ] } }
        ] }
        """;

    private const string ReferenceWithBody = """
        { "Nodes": [
          { "Name": "执行", "Kind": "Llm" },
          { "Name": "交付", "Kind": "Container", "Inputs": [{ "Name": "计划" }], "Nodes": [ { "Label": "实施", "Use": "执行", "From": [ { "计划": "@计划" } ], "Nodes": [ { "Name": "内", "Kind": "Container" } ] } ] }
        ], "Flows": [
          { "Name": "默认", "Root": { "Label": "交付", "Use": "交付", "Bindings": { "计划": "制定计划@计划" } } }
        ] }
        """;

    private const string UnknownPortBinding = """
        { "Nodes": [
          { "Name": "执行", "Kind": "Llm" },
          { "Name": "交付", "Kind": "Container", "Inputs": [{ "Name": "计划" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Nodes": [ { "Label": "实施", "Use": "执行", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "计划": "@计划" } ] } ] }
        ], "Flows": [
          { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }], "Root": { "Label": "交付", "Use": "交付", "Bindings": { "来源": "@目标", "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "计划": "@目标" } ] } }
        ] }
        """;

    private const string LibraryLeafIn = """
        { "Nodes": [ { "Name": "执行", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" } } ], "Flows": [] }
        """;

    private const string ContainerWithFrom = """
        { "Nodes": [ { "Name": "组", "Kind": "Container", "Inputs": [{ "Name": "MODEL_NAME", "Type": "Text" }], "From": [ { "目标": "@目标" } ], "Nodes": [ { "Name": "实施", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" } } ] } ], "Flows": [] }
        """;

    private const string ReferenceWithInputs = """
        { "Nodes": [ { "Name": "执行", "Kind": "Llm" } ], "Flows": [
          { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }], "Root": { "Name": "整体", "Kind": "Container", "Nodes": [ { "Label": "实施", "Use": "执行", "Inputs": [{ "Name": "计划" }] } ] } }
        ] }
        """;

    private const string LeafWithInputs = """
        { "Nodes": [], "Flows": [
          { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }], "Root": { "Name": "整体", "Kind": "Container", "Inputs": [{ "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Nodes": [ { "Name": "实施", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Inputs": [{ "Name": "计划" }] } ] } }
        ] }
        """;

    private const string ReferenceWithParameters = """
        { "Nodes": [ { "Name": "执行", "Kind": "Llm" } ], "Flows": [
          { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }], "Root": { "Name": "整体", "Kind": "Container", "Nodes": [ { "Label": "实施", "Use": "执行", "Parameters": { "Question": "确认" } } ] } }
        ] }
        """;

    private const string ContainerWithQuestion = """
        { "Nodes": [], "Flows": [
          { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }], "Root": { "Name": "整体", "Kind": "Container", "Parameters": { "Question": "确认" }, "Nodes": [ { "Name": "实施", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" } } ] } }
        ] }
        """;

    private const string ReferenceContainerFrom = """
        { "Nodes": [
          { "Name": "执行", "Kind": "Llm" },
          { "Name": "交付", "Kind": "Container", "Inputs": [{ "Name": "计划" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Nodes": [ { "Label": "实施", "Use": "执行", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "计划": "@计划" } ] } ] }
        ], "Flows": [
          { "Name": "默认", "Root": { "Label": "交付", "Use": "交付", "From": [ { "计划": "制定计划@计划" } ] } }
        ] }
        """;

    private const string OuterPortBindingFlow = """
        {
          "Nodes": [
            { "Name": "执行", "Kind": "Llm" },
            { "Name": "内层", "Kind": "Container", "Inputs": [{ "Name": "内部" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Nodes": [
              { "Label": "实施", "Use": "执行", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "内部": "@内部" } ] }
            ] },
            { "Name": "外层", "Kind": "Container", "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Nodes": [
              { "Label": "里", "Use": "内层", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "内部": "@目标" } ] }
            ] }
          ],
          "Flows": [
            {
              "Name": "透传",
              "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }],
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ], "Nodes": [
              { "Name": "制定计划", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Parameters": { "Prompt": "把目标写成可实施的计划。" }, "Outputs": [{ "Name": "计划", "Type": "Text" }], "From": [ { "目标": "@目标" } ] },
              { "Label": "交付", "Use": "外层", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "制定计划@计划" } ] }
                ]
              }
            }
          ]
        }
        """;

    /// <summary>绑定值带端口选取：容器 Bindings 绑定 来源@端口，成员 @端口 展开后保留端口选取。</summary>
    private const string PortSelectionBindingFlow = """
        {
          "Nodes": [
            { "Name": "分析", "Kind": "Llm", "Outputs": [{ "Name": "结论", "Type": "Text" }] },
            { "Name": "交付", "Kind": "Container", "Inputs": [{ "Name": "输入" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Nodes": [
              { "Label": "实施", "Use": "分析", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "输入": "@输入" } ] }
            ] }
          ],
          "Flows": [
            {
              "Name": "默认",
              "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }],
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ], "Nodes": [
                  { "Label": "来源", "Use": "分析", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ] },
                  { "Label": "交付", "Use": "交付", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "输入": "来源@结论" } ] }
                ]
              }
            }
          ]
        }
        """;

    private const string MemberNameBindingFlow = """
        {
          "Nodes": [
            { "Name": "执行", "Kind": "Llm" },
            { "Name": "内层", "Kind": "Container", "Inputs": [{ "Name": "内部" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Nodes": [
              { "Label": "实施", "Use": "执行", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "内部": "@内部" } ] }
            ] },
            { "Name": "外层", "Kind": "Container", "Inputs": [{ "Name": "目标" }, { "Name": "入口" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Nodes": [
              { "Name": "目标条目", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "结论", "Type": "Text" }], "From": [ { "入口": "@入口" } ] },
              { "Label": "里", "Use": "内层", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "内部": "目标条目@结论" } ] }
            ] }
          ],
          "Flows": [
            {
              "Name": "默认",
              "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }],
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ], "Nodes": [
              { "Name": "规划", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "计划", "Type": "Text" }], "From": [ { "目标": "@目标" } ] },
              { "Label": "交付", "Use": "外层", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "规划@计划", "入口": "@目标" } ] }
                ]
              }
            }
          ]
        }
        """;

    /// <summary>库执行定义，引用处注入启动组与数据接线。</summary>
    private const string ReferenceInheritFlow = """
        {
          "Nodes": [
            {
              "Name": "审查",
              "Kind": "Llm",
              "Outputs": [{ "Name": "结论", "Type": "Text" }]
            }
          ],
          "Flows": [
            {
              "Name": "默认",
              "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }],
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ], "Nodes": [
                  { "Name": "计划", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "上下文", "Type": "Text" }], "From": [ { "目标": "@目标" } ] },
                  { "Label": "审查实例", "Use": "审查", "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                    "From": [ { "上下文": "计划@上下文" } ] }
                ]
              }
            }
          ]
        }
        """;

    /// <summary>引用节点组不能声明 From，接线只属于执行节点。</summary>
    private const string GroupReferenceWithFrom = """"
        {
          "Nodes": [
            { "Name": "审查", "Kind": "Llm" },
            {
              "Name": "组",
              "Kind": "Container",
              "Inputs": [{ "Name": "MODEL_NAME", "Type": "Text" }],
              "Nodes": [ { "Label": "成员", "Use": "审查", "Bindings": { "MODEL_NAME": "@MODEL_NAME" } } ]
            }
          ],
          "Flows": [
            {
              "Name": "默认",
              "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }],
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Inputs": [{ "Name": "MODEL_NAME", "Type": "Text" }],
                "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                "Nodes": [
                  { "Name": "计划", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" } },
                  { "Label": "引用组", "Use": "组", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "结论": "计划@结论" } ] }
                ]
              }
            }
          ]
        }
        """";
    /// <summary>库容器成员执行节点的启动组来源必须落在容器作用域内。</summary>
    private const string MemberGroupOutsideScope = """"
        {
          "Nodes": [
            {
              "Name": "交付",
              "Kind": "Container",
              "Inputs": [{ "Name": "MODEL_NAME", "Type": "Text" }],
              "Nodes": [
                { "Name": "成员", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "结论": "局外@结论" } ] }
              ]
            }
          ],
          "Flows": [
            {
              "Name": "默认",
              "Ports": [{ "Name": "目标", "Type": "Text" }],
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Nodes": [
                  { "Label": "交付实例", "Use": "交付" }
                ]
              }
            }
          ]
        }
        """";

    /// <summary>库容器成员执行节点的启动组端口必须已由容器定义声明。</summary>
    private const string MemberGroupUndeclaredPort = """"
        {
          "Nodes": [
            {
              "Name": "交付",
              "Kind": "Container",
              "Inputs": [{ "Name": "MODEL_NAME", "Type": "Text" }],
              "Nodes": [
                { "Name": "成员", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "计划": "@计划" } ] }
              ]
            }
          ],
          "Flows": [
            {
              "Name": "默认",
              "Ports": [{ "Name": "目标", "Type": "Text" }],
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Nodes": [
                  { "Label": "交付实例", "Use": "交付" }
                ]
              }
            }
          ]
        }
        """";

    /// <summary>输入成员在节点库声明多个输出端口，类型规则拒绝。</summary>
    private const string LibraryPortOnInput = """
        {
          "Nodes": [
            { "Name": "收集", "Kind": "Input", "Outputs": [{ "Name": "结论", "Type": "Text" }, { "Name": "理由", "Type": "Text" }] }
          ]
        }
        """;

    /// <summary>库执行定义声明 Question，装配校验拒绝。</summary>
    private const string LibraryQuestionOnText = """
        { "Nodes": [ { "Name": "干活库", "Kind": "Llm", "Parameters": { "Question": "你想问什么" } } ], "Flows": [] }
        """;

    /// <summary>库容器定义声明输出端口，装配校验拒绝。</summary>
    private const string LibraryContainerWithOutputs = """
        { "Nodes": [
          { "Name": "交付", "Kind": "Container", "Outputs": [{ "Name": "结论", "Type": "Text" }], "Nodes": [ { "Name": "实施", "Kind": "Llm" } ] }
        ], "Flows": [] }
        """;

    /// <summary>容器子树里的引用成员声明输出端口，装配校验拒绝。</summary>
    private const string MemberReferenceWithOutputs = """
        { "Nodes": [
          { "Name": "执行", "Kind": "Llm" },
          { "Name": "交付", "Kind": "Container", "Inputs": [{ "Name": "MODEL_NAME", "Type": "Text" }], "Nodes": [
            { "Label": "实施", "Use": "执行", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "结论", "Type": "Text" }] }
          ] }
        ], "Flows": [] }
        """;

    /// <summary>库定义节点标签含 @，与端口引用分隔符冲突，装配校验拒绝。</summary>
    private const string LibraryNameWithAt = """
        { "Nodes": [ { "Name": "成员@目标", "Kind": "Llm" } ], "Flows": [] }
        """;

    /// <summary>库容器成员标签含 @，与端口引用分隔符冲突，装配校验拒绝。</summary>
    private const string MemberNameWithAt = """
        { "Nodes": [
          { "Name": "交付", "Kind": "Container", "Inputs": [{ "Name": "MODEL_NAME", "Type": "Text" }], "Nodes": [ { "Name": "成员@目标", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" } } ] }
        ], "Flows": [] }
        """;

    /// <summary>库容器输入端口名含 @，装配校验拒绝。</summary>
    private const string LibraryInputPortWithAt = """
        { "Nodes": [
          { "Name": "交付", "Kind": "Container", "Inputs": [{ "Name": "计划@成员" }], "Nodes": [ { "Name": "实施", "Kind": "Llm" } ] }
        ], "Flows": [] }
        """;

    /// <summary>库容器输出端口绑定目标不在容器子树内，装配校验拒绝。</summary>
    private const string LibraryContainerOutMissingMember = """
        { "Nodes": [
          { "Name": "交付", "Kind": "Container", "Outputs": [{"Name": "结论"}], "Publish": { "Sources": { "结论": "外部@结论" } }, "Nodes": [ { "Name": "实施", "Kind": "Llm" } ] }
        ], "Flows": [] }
        """;

    /// <summary>库容器输出端口绑定目标端口未声明，装配校验拒绝。</summary>
    private const string LibraryContainerOutBadPort = """
        { "Nodes": [
          {
            "Name": "交付",
            "Kind": "Container",
            "Outputs": [{"Name": "结论"}], "Publish": { "Sources": { "结论": "实施@不存在" } },
            "Nodes": [ { "Name": "实施", "Kind": "Llm", "Outputs": [{ "Name": "结论", "Type": "Text" }] } ]
          }
        ], "Flows": [] }
        """;

    /// <summary>库容器输出端口绑定子树里的输入节点声明的上下文端口，输入节点不落执行，不能作为上下文端口来源。</summary>
    private const string LibraryContainerOutInputContext = """
        { "Nodes": [
          { "Name": "交付", "Kind": "Container", "Outputs": [{"Name": "结果"}], "Publish": { "Sources": { "结果": "收集@背景" } }, "Nodes": [ { "Name": "收集", "Kind": "Input", "Outputs": [{ "Name": "背景", "Type": "Context" }] } ] }
        ], "Flows": [] }
        """;

    /// <summary>库容器输出端口绑定子树里的子容器，子容器不是执行节点，装配校验拒绝。</summary>
    private const string LibraryContainerOutSubContainer = """
        { "Nodes": [
            {
              "Name": "交付",
              "Kind": "Container",
              "Outputs": [{"Name": "结果"}], "Publish": { "Sources": { "结果": "撰写组@结论" } },
              "Nodes": [
                { "Name": "撰写组", "Kind": "Container", "Nodes": [ { "Name": "实施", "Kind": "Llm", "Outputs": [{ "Name": "结论", "Type": "Text" }] } ] }
              ]
            }
          ], "Flows": [] }
        """;

    /// <summary>执行节点声明容器输出端口，装配校验拒绝。</summary>
    private const string LeafWithOut = """
        { "Nodes": [
          { "Name": "交付", "Kind": "Container", "Nodes": [ { "Name": "实施", "Kind": "Llm", "Outputs": [{"Name": "结论"}], "Publish": { "Sources": { "结论": "实施" } } } ] }
        ], "Flows": [] }
        """;

    /// <summary>引用节点声明容器输出端口，装配校验拒绝。</summary>
    private const string ReferenceWithOut = """
        { "Nodes": [
          { "Name": "执行", "Kind": "Llm" },
          { "Name": "交付", "Kind": "Container", "Inputs": [{ "Name": "MODEL_NAME", "Type": "Text" }], "Nodes": [ { "Label": "实施", "Use": "执行", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{"Name": "结论"}], "Publish": { "Sources": { "结论": "实施" } } } ] }
        ], "Flows": [] }
        """;

    /// <summary>装配层内联容器声明输出端口，绑定目标端口必须被成员声明。</summary>
    private const string AssemblyContainerOut = """
        { "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }], "Root": { "Name": "整体", "Kind": "Container", "Outputs": [{"Name": "结论"}], "Publish": { "Sources": { "结论": "实施@不存在" } }, "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ], "Nodes": [ { "Name": "实施", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Inputs": [{ "Name": "目标" }], "From": [ { "目标": "@目标" } ] } ] } } ] }
        """;

    /// <summary>校验节点库，取全部错误。节点库作用的错误都是节点条目错误。</summary>
    private static List<Error> LibraryErrors(params NodeSpec[] library) =>
        [.. new NodeLibraryExpander().Expand([], library).ErrorsOrEmptyList];

    /// <summary>节点库作用域的预期错误：判定取节点条目错误码与节点库侧的节点定位。</summary>
    private static ExpectedError Library(string node, string description) =>
        ExpectedError.Library(node, description);
}
