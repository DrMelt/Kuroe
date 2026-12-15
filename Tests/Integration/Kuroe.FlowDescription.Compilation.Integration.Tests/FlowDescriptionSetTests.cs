using Kuroe.FlowDescription.Description.Contract.Reporting;
using Kuroe.Flow.Graph.Contract.StaticGraph;
using ErrorOr;
using Kuroe.FlowDescription.Compilation.NodeType;
using Kuroe.FlowDescription.Compilation.Contract.NodeType;
using Kuroe.FlowDescription.Description.Contract;
using Kuroe.FlowDescription.Definition.Contract.Validation;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.FlowDescription.Compilation.Integration.Tests;

/// <summary>流程文档的转换、编译规则与读写往返。</summary>
public sealed class FlowDescriptionSetTests
{
    private static class GraphTestCompiler
    {
        public static ErrorOr<IReadOnlyList<FlowGraph>> Compile(
            FlowDescriptionSet document,
            bool ensureFromInputs = true) =>
            GraphCompilerTestHelper.Compile(TestTypeFiles.Registry(), document, ensureFromInputs);
    }

    [Fact(DisplayName = "没有根节点的流程被拒绝")]
    public void FlowWithoutRootNodeIsRejected() =>
        AssertErrors(Errors(NoNodes), Body("流程 默认：流程缺少根节点。"));

    [Fact(DisplayName = "审批节点非法输入端口被拒绝")]
    public void ApprovalNodeWithInvalidInputPortIsRejected() =>
        AssertErrors(Errors(ApprovalInputPortWithoutName), Node("流程 默认 的节点 审阅：端口名不能为空或含 @。"));

    [Fact(DisplayName = "开始端口默认值被接受")]
    public void StartDefaultIsAccepted() => Assert.Empty(Errors(StartDefaultFlow));

    [Fact(DisplayName = "开始端口值与默认值互斥")]
    public void StartValueAndDefaultAreMutuallyExclusive() =>
        AssertErrorsContain(Errors(StartValueAndDefaultFlow), Body("流程 默认：开始端口 分支 不能同时写 Value 与 Default。"));

    [Fact(DisplayName = "非文本开始端口的默认值被拒绝")]
    public void DefaultOnNonTextStartPortIsRejected() =>
        AssertErrorsContain(
            Errors(NonTextDefaultStartFlow),
            Body("流程 默认：开始端口 启动 的 Default 只用于需要值的端口。"));

    [Fact(DisplayName = "非文本常量开始端口要求值")]
    public void NonTextConstantStartPortRequiresValue() =>
        AssertErrorsContain(
            Errors(NonTextConstantStartFlow),
            Body("流程 默认：内容为空的常量开始端口 触发 必须写 Value。"));

    [Fact(DisplayName = "流程文件不认宿主输入绑定，写着 HostStartInputs 的文件在读取时即被拒绝")]
    public void HostStartInputsAreRejectedByTheFlowFile() =>
        AssertErrorsContainCode(Errors(StartDefaultWithHostInputFlow), FlowErrorCodes.FlowFormat);

    [Fact(DisplayName = "流程文档节点输出默认值被拒绝")]
    public void NodeOutputDefaultIsRejected() =>
        AssertErrorsContainText(Errors(NodeOutputDefaultFlow), FlowErrorCodes.FlowEntry, "输出端口不认识键 Default");

    [Fact(DisplayName = "开始端口默认值经写读往返保留")]
    public void StartDefaultSurvivesAWriteReadRoundTrip()
    {
        string written = FlowDescriptionSetSource.WriteFlows(
            FlowDescriptionSetSource.Read(StartDefaultFlow).ThrowIfError()).ThrowIfError();

        Assert.Contains("\"Default\": \"main\"", written);
        Assert.Empty(GraphTestCompiler.Compile(FlowDescriptionSetSource.Read(written).ThrowIfError()).ErrorsOrEmptyList);
    }

    [Fact(DisplayName = "审批节点派生的输出端口只转发内容，不声明触发模式")]
    public void ApprovalOutputPortIsPlain()
    {
        ErrorOr<IReadOnlyList<FlowGraph>> compiled = GraphTestCompiler.Compile(FlowDescriptionSetSource.Read("""
            { "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Signal", "Mode": "Plain" }], "Root": { "Name": "审阅", "Kind": "Approval", "Inputs": [{ "Name": "结论", "Type": "Signal", "Optional": true }], "From": [ { "结论": "@目标" } ] } } ] }
            """).Value);

        Assert.False(compiled.IsError, string.Join("；", compiled.ErrorsOrEmptyList.Select(error => error.Description)));
        Assert.Equal(
            PortMode.Plain,
            compiled.Value.Single().Graph.ExecutableNodes.Single().Outputs.Single().Mode);
    }

    [Fact(DisplayName = "审批输出不携带触发值，翻转条件绑定审批输出在编译期被拒绝")]
    public void NegativeConditionOnApprovalOutputIsRejected() =>
        AssertErrors(
            Errors("""
                { "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Signal", "Mode": "Plain" }], "Root": { "Name": "整体", "Kind": "Container", "Inputs": [{ "Name": "目标", "Type": "Signal" }], "From": [ { "目标": "@目标" } ], "Nodes": [
                  { "Name": "审阅", "Kind": "Approval", "Inputs": [{ "Name": "结论", "Type": "Signal", "Optional": true }], "From": [ { "结论": "@目标" } ] },
                  { "Name": "接收", "Kind": "Approval", "Inputs": [{ "Name": "结论", "Type": "Signal", "Optional": true }], "From": [ { "结论": { "Ref": "审阅@结论", "Condition": "Negative" } } ] }
                ] } } ] }
                """),
            Node("流程 默认 的节点 整体/接收：触发条件要求来源 整体/审阅@结论 是触发端口。"));

    [Fact(DisplayName = "类型给出的输出端口由节点类型提供，流程不声明")]
    public void GivenOutputPortsComeFromTheNodeType()
    {
        ErrorOr<IReadOnlyList<FlowGraph>> compiled = CompileWith(new GivenOutputDescription(), GivenOutputFlow);

        Assert.False(compiled.IsError,
            string.Join("；", compiled.ErrorsOrEmptyList.Select(error => error.Description)));
        IReadOnlyList<Port> outputs = compiled.Value.Single().Graph.ExecutableNodes.Single().Outputs;
        Assert.Equal([new PortName("Output"), new PortName("Completed")], outputs.Select(port => port.Name));
        Assert.Equal([PortTypes.Text, PortTypes.Signal], outputs.Select(port => port.Type));
    }

    [Fact(DisplayName = "类型给出的输出端口不允许流程重新声明")]
    public void GivenOutputPortsCannotBeDeclaredInTheDocument() =>
        AssertError(
            CompileWith(new GivenOutputDescription(), GivenOutputWithDeclaredPortsFlow),
            FlowErrorCodes.FlowEntry,
            "Given节点不声明输出端口，对外端口由类型给出。");

    [Fact(DisplayName = "节点库定义的输出端口由类型给出，引用处继承这些端口")]
    public void GivenOutputPortsReachALibraryReference()
    {
        ErrorOr<IReadOnlyList<FlowGraph>> compiled = CompileWith(new GivenOutputDescription(), GivenOutputLibraryFlow);

        Assert.False(compiled.IsError,
            string.Join("；", compiled.ErrorsOrEmptyList.Select(error => error.Description)));
        IReadOnlyList<Port> outputs = compiled.Value.Single().Graph.ExecutableNodes
            .Single(node => node.Label.Value == "执行").Outputs;
        Assert.Equal([new PortName("Output"), new PortName("Completed")], outputs.Select(port => port.Name));
    }

    [Fact(DisplayName = "非法执行上限的容器被拒绝")]
    public void ContainerWithInvalidMaxExecutionsIsRejected() =>
        AssertErrors(Errors(ContainerWithZeroMaxExecutions), Node("流程 默认 的节点 整体：MaxExecutions 必须是正整数。"));

    [Fact(DisplayName = "参数对象之外的类型字段被拒绝")]
    public void TypeFieldOutsideTheParametersObjectIsRejected() =>
        AssertErrors(Errors(BadNodeMode), Node("流程 默认 的节点 制定计划：字段 Mode 不是节点结构字段，类型专属字段写在 Parameters 对象里。"));

    [Fact(DisplayName = "容器类型拒绝参数")]
    public void ContainerParametersAreRejectedByTheContainerType() =>
        AssertErrors(Errors(ContainerParameters), Node("流程 默认 的节点 容器：字段 Question 不属于 Container 节点。"));

    [Fact(DisplayName = "LLM 节点的问题字段被拒绝")]
    public void LlmQuestionIsRejected() =>
        AssertErrors(Errors(QuestionOnLlm), Node("流程 默认 的节点 规划：字段 Question 不属于 Llm 节点。"));

    [Fact(DisplayName = "种类之外的字段被拒绝")]
    public void FieldOutsideTheKindIsRejected() =>
        AssertErrors(Errors(FieldOutsideKind), Node("流程 默认 的节点 规划：字段 备注 不属于 Llm 节点。"));

    [Fact(DisplayName = "参数名区分大小写")]
    public void ParameterNameIsCaseSensitive() =>
        AssertErrors(Errors(CaseSensitiveParameterName), Node("流程 默认 的节点 规划：字段 PROMPT 不属于 Llm 节点。"));

    [Fact(DisplayName = "参数必须是对象")]
    public void ParametersMustBeAnObject() =>
        AssertErrors(Errors(ParametersNotObject), Node("流程 默认 的节点 规划：Parameters 必须是对象，键是节点类型声明的字段名。"));

    [Fact(DisplayName = "工具参数必须是文本数组")]
    public void ToolsParameterMustBeATextArray() =>
        AssertErrors(Errors(ToolsNotArray), Node("流程 默认 的节点 规划：字段 Tools 必须是文本数组。"));

    [Fact(DisplayName = "输入节点的问题参数必须是文本")]
    public void InputQuestionParameterMustBeText() =>
        AssertErrors(Errors(InputQuestionNotText), Node("流程 默认 的节点 收集：字段 Question 必须是文本。"));

    [Fact(DisplayName = "LLM 系统提示块不能为空白")]
    public void LlmSystemPromptBlockMustNotBeBlank() =>
        AssertErrors(Errors(BlankSystemPromptBlock), Node("流程 默认 的节点 规划：系统指令块不能为空。"));

    [Fact(DisplayName = "没有种类的节点被拒绝")]
    public void NodeWithoutKindIsRejected() =>
        AssertErrors(Errors(NodeWithoutKind), Node("流程 默认 的节点 实施：节点必须声明 Kind，可用类型名：Container、Llm、Input、Approval。"));

    [Fact(DisplayName = "未注册种类的节点被拒绝")]
    public void NodeWithUnregisteredKindIsRejected() =>
        AssertErrors(Errors(NodeWithUnknownKind), Node("流程 默认 的节点 实施：节点类型名 Bogus 未注册，可用类型名：Container、Llm、Input、Approval。"));

    [Fact(DisplayName = "带种类的引用节点被拒绝")]
    public void ReferenceNodeWithKindIsRejected() =>
        AssertErrors(Errors(ReferenceNodeWithKind), Node("流程 默认 的节点 实施：引用节点的类型由被引用的库定义决定，不写 Kind。"));

    [Fact(DisplayName = "没有子节点的容器被拒绝")]
    public void ContainerWithoutChildrenIsRejected() =>
        AssertErrors(Errors(ContainerWithoutChildren), Node("流程 默认 的节点 整体：容器节点必须声明子节点。"));

    [Fact(DisplayName = "带子节点的执行节点被拒绝")]
    public void ExecutableWithChildrenIsRejected() =>
        AssertErrors(Errors(ExecutableWithChildren), Node("流程 默认 的节点 整体：Llm 节点不能声明子节点，子节点只属于容器。"));

    [Fact(DisplayName = "含非数据端口的输入节点被拒绝")]
    public void InputNodeWithNonDataPortIsRejected() =>
        AssertErrors(Errors(InputWithContextPort), Node("流程 默认 的节点 收集：输出端口 背景 的类型只能是 Text。"));

    [Fact(DisplayName = "执行节点动态绑定被拒绝")]
    public void ExecutionDynamicBindingIsRejected() =>
        AssertErrors(Errors(ExecutionWithDynamicBinding), Node("流程 默认 的节点 实施：From 不能连接已由 Bindings 提供值的输入端口 计划。"));

    [Fact(DisplayName = "输入节点动态绑定被拒绝")]
    public void InputDynamicBindingIsRejected() =>
        AssertErrors(Errors(InputWithDynamicBinding), Node("流程 默认 的节点 收集：From 不能连接已由 Bindings 提供值的输入端口 计划。"));

    [Fact(DisplayName = "带输出的引用节点被拒绝")]
    public void ReferenceNodeWithOutputsIsRejected() =>
        AssertErrors(Errors(ReferenceWithOutputs), Node("流程 默认 的节点 分析：引用节点不能声明输出端口。"));

    [Fact(DisplayName = "域外输入类型被拒绝")]
    public void InputTypeOutOfDomainIsRejected() =>
        AssertErrors(Errors(InputTypeOutOfDomain), Node("流程 默认 的节点 实施：端口类型 Bogus 未注册。"));

    [Fact(DisplayName = "域外输出类型被拒绝")]
    public void OutputTypeOutOfDomainIsRejected() =>
        AssertErrors(Errors(OutputTypeOutOfDomain), Node("流程 默认 的节点 准备：端口类型 Bogus 未注册。"));

    [Fact(DisplayName = "引用容器缺少端口被拒绝")]
    public void ReferencedContainerPortMissingIsRejected() =>
        AssertErrors(
            Errors(ContainerOutPortMissing),
            Node("节点库定义 交付：容器输出端口 结论 的来源 实施@不存在 没有输出端口 不存在。"));

    [Fact(DisplayName = "跨容器成员引用被拒绝")]
    public void CrossContainerMemberReferenceIsRejected() =>
        AssertErrors(
            Errors(ContainerOutCrossContainer),
            Nodes(
                "流程 默认 的节点 整体：引用的节点 交付.实施 不在流程里。",
                "流程 默认 的节点 整体/复盘：引用的节点 交付.实施 不在流程里。"));

    [Fact(DisplayName = "引用容器来源必须指向输入")]
    public void ReferenceContainerFromMustTargetAnInput() =>
        AssertErrors(RawErrors(ReferenceContainerFrom), Node("流程 默认 的节点 组实例：From 连接的目标输入端口 做 没有在节点上声明。"));

    [Fact(DisplayName = "结构字段经写读往返保留")]
    public void StructuralFieldsSurviveAWriteReadRoundTrip()
    {
        string once = RoundTrip(StructuralFlow);

        Assert.Contains("\"Prompt\": \"写出计划\"", once);
        Assert.Contains("\"SystemPrompt\": [", once);
        Assert.DoesNotContain("\": null", once);

        string again = FlowDescriptionSetSource.WriteFlows(
            FlowDescriptionSetSource.Read(once).ThrowIfError()).ThrowIfError();

        Assert.Equal(once, again);
    }

    [Fact(DisplayName = "容器发布配置写读往返保留")]
    public void ContainerPublishSurvivesAWriteReadRoundTrip()
    {
        const string flow = """
            {
              "Flows": [ { "Name": "默认", "Ports": [], "Root": { "Name": "整体", "Kind": "Container",
                "Outputs": [{ "Name": "结论", "Type": "Text" }],
                "Publish": { "Trigger": "成员@信号", "Sources": { "结论": "成员@结果" } },
                "Nodes": [
                  { "Name": "成员", "Kind": "Llm", "Outputs": [
                    { "Name": "结果", "Type": "Text" },
                    { "Name": "信号", "Type": "Signal", "Mode": "Trigger" }
                  ] }
                ] } } ]
            }
            """;

        FlowDescriptionSet document = FlowDescriptionSetSource.Read(flow).ThrowIfError();
        NodeDefinitionDescription root = Assert.IsType<NodeDefinitionDescription>(Assert.Single(document.Flows).Root);
        Assert.Equal("成员@信号", root.Publish?.Trigger);
        Assert.Equal("成员@结果", root.Publish?.Sources?["结论"]);

        string written = FlowDescriptionSetSource.WriteFlows(document).ThrowIfError();
        Assert.Contains("\"Publish\"", written);
        Assert.Contains("\"Trigger\": \"成员@信号\"", written);
        Assert.Contains("\"结论\": \"成员@结果\"", written);

        FlowDescriptionSet again = FlowDescriptionSetSource.Read(written).ThrowIfError();
        NodeDefinitionDescription parsed = Assert.IsType<NodeDefinitionDescription>(Assert.Single(again.Flows).Root);
        Assert.Equal("成员@信号", parsed.Publish?.Trigger);
        Assert.Equal("成员@结果", parsed.Publish?.Sources?["结论"]);
    }

    [Fact(DisplayName = "类型参数段的字段随写出回到文本：能力白名单与等待型节点的提问")]
    public void ParametersSurviveAWriteReadRoundTrip()
    {
        string text = RoundTrip(FlowSamples.ReviewFlow);

        Assert.Contains("\"Tools\": [", text);
        Assert.Contains("\"Question\": \"确认计划\"", text);
    }

    /// <summary>读入流程 JSON，编译校验后写出文本。读写都在字符串上进行。</summary>
    private static string RoundTrip(string json)
    {
        FlowDescriptionSet document = FlowDescriptionSetSource.Read(json).ThrowIfError();
        GraphTestCompiler.Compile(document).ThrowIfError();

        return FlowDescriptionSetSource.WriteFlows(document).ThrowIfError();
    }

    [Fact(DisplayName = "动态节点输出上的值被拒绝")]
    public void ValueOnDynamicNodeOutputIsRejected() =>
        AssertErrors(Errors(NodeOutputWithValue), Node("流程 默认 的节点 干活：动态输出端口 结论 不能写 Value。"));

    [Fact(DisplayName = "节点输入上的值被拒绝")]
    public void ValueOnNodeInputIsRejected() =>
        AssertErrors(Errors(NodeInputWithValue), Node("流程 默认 的节点 干活：输入端口不认识键 Value，条目写 Name、Type、Description、Default 与 Optional。"));

    [Fact(DisplayName = "定义条目写了标签，节点名与标签的写位置互斥")]
    public void DefinitionEntryWritingLabelIsRejected() =>
        AssertErrors(Errors(DefinitionWithLabel), Node("流程 默认 的节点 实施：定义条目写节点名 Name，Label 只属于被使用的节点。"));

    [Fact(DisplayName = "被使用的节点写了节点名，实例用标签区分")]
    public void ReferenceEntryWritingNameIsRejected() =>
        AssertErrors(Errors(ReferenceWithName), Node("流程 默认 的节点 副本：被使用的节点写 Label 区分，不写 Name。"));

    [Fact(DisplayName = "库定义的节点名可以取 Start，开始端口不再占用节点名")]
    public void LibraryDefinitionNamedLikeStartIsAccepted() =>
        Assert.Empty(Errors(DefinitionNamedStart));

    [Fact(DisplayName = "同一容器内两次引用同一个定义给相同标签，标签的唯一性被破坏")]
    public void SameLabelTwiceInOneContainerIsRejected() =>
        AssertErrors(Errors(SameLabelTwice), Node("流程 默认 的节点 副本：同一容器内的节点标签重复。"));

    [Fact(DisplayName = "被使用的节点必须写标签，缺标签时节点在图里没有标识段")]
    public void ReferenceEntryWithoutLabelIsRejected() =>
        AssertErrors(Errors(LabelLessReferenceFlow), Node("流程 默认 的节点 执行：被使用的节点必须写 Label，它是节点在图里的标识段。"));

    private const string DefinitionWithLabel = """
        { "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }], "Root": { "Label": "实施", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" } } } ] }
        """;

    private const string ReferenceWithName = """
        { "Nodes": [ { "Name": "执行", "Kind": "Llm" } ],
          "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }], "Root": { "Name": "副本", "Use": "执行", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ] } } ] }
        """;

    private const string DefinitionNamedStart = """
        { "Nodes": [ { "Name": "Start", "Kind": "Llm" } ] }
        """;

    private const string SameLabelTwice = """
        { "Nodes": [ { "Name": "执行", "Kind": "Llm" } ],
          "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }], "Root": { "Name": "整体", "Kind": "Container", "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ], "Nodes": [
            { "Label": "副本", "Use": "执行", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ] },
            { "Label": "副本", "Use": "执行", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ] }
          ] } } ] }
        """;

    private const string LabelLessReferenceFlow = """
        { "Nodes": [ { "Name": "执行", "Kind": "Llm" } ],
          "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }], "Root": { "Name": "整体", "Kind": "Container", "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ], "Nodes": [
            { "Use": "执行", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ] }
          ] } } ] }
        """;

    /// <summary>输入端口写了 Value，默认值只认 Default。</summary>
    private const string NodeInputWithValue = """
        { "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }], "Root": { "Name": "整体", "Kind": "Container", "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ], "Nodes": [
          { "Name": "干活", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Inputs": [{ "Name": "目标", "Value": "固定" }], "From": [ { "目标": "@目标" } ] }
        ] } } ] }
        """;

    /// <summary>执行节点的输出端口写了 Value，只属于开始端口。</summary>
    private const string NodeOutputWithValue = """
        { "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }], "Root": { "Name": "整体", "Kind": "Container", "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ], "Nodes": [
          { "Name": "干活", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "结论", "Type": "Text", "Value": "固定" }], "From": [ { "目标": "@目标" } ] }
        ] } } ] }
        """;

    private const string NoNodes = """
        { "Flows": [ { "Name": "默认" } ] }
        """;

    private const string ApprovalInputPortWithoutName = """
        { "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }], "Root": { "Name": "审阅", "Kind": "Approval", "Inputs": [ { "Type": "Signal" } ], "From": [ { "目标": "@目标" } ] } } ] }
        """;

    private const string ContainerWithZeroMaxExecutions = """
        { "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }], "Root": { "Name": "整体", "Kind": "Container", "MaxExecutions": 0, "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ], "Nodes": [
          { "Name": "干活", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "MaxExecutions": 5, "From": [ { "目标": "@目标" } ] }
        ] } } ] }
        """;

    /// <summary>类型专属字段写在节点对象上，文件层按结构字段表拒绝。</summary>
    private const string BadNodeMode = """
        { "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }], "Root": { "Name": "整体", "Kind": "Container", "Nodes": [
        { "Name": "制定计划", "Kind": "Llm", "Mode": "PerItemm" }
        ] } } ] }
        """;

    /// <summary>容器不声明类型参数，字段表为空。</summary>
    private const string ContainerParameters = """
        { "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }], "Root": { "Name": "容器", "Kind": "Container", "Parameters": { "Question": "确认" }, "Nodes": [ { "Name": "规划", "Kind": "Llm" } ] } } ] }
        """;

    private const string FieldOutsideKind = """
        { "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }], "Root": { "Name": "规划", "Kind": "Llm", "Parameters": { "备注": "随手加的" } } } ] }
        """;

    private const string QuestionOnLlm = """
        { "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }], "Root": { "Name": "规划", "Kind": "Llm", "Parameters": { "Question": "你想问什么" } } } ] }
        """;

    /// <summary>参数名按原文精确匹配，大小写变体按未知字段报出。</summary>
    private const string CaseSensitiveParameterName = """
        { "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }], "Root": { "Name": "规划", "Kind": "Llm", "Parameters": { "PROMPT": "写点什么" } } } ] }
        """;

    /// <summary>参数段不是对象，文件层拒绝。</summary>
    private const string ParametersNotObject = """
        { "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }], "Root": { "Name": "规划", "Kind": "Llm", "Parameters": "写出计划" } } ] }
        """;

    /// <summary>Tools 参数写成文本，形状不符报出。</summary>
    private const string ToolsNotArray = """
        { "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }], "Root": { "Name": "规划", "Kind": "Llm", "Parameters": { "Tools": "GetLocalTime" } } } ] }
        """;

    /// <summary>Question 参数写成数字，形状不符报出。</summary>
    private const string InputQuestionNotText = """
        { "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }], "Root": { "Name": "整体", "Kind": "Container", "Nodes": [
          { "Name": "收集", "Kind": "Input", "Parameters": { "Question": 3 } }
        ] } } ] }
        """;

    /// <summary>SystemPrompt 参数含空白块，报出空块。</summary>
    private const string BlankSystemPromptBlock = """
        { "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }], "Root": { "Name": "规划", "Kind": "Llm", "Parameters": { "SystemPrompt": ["  "] } } } ] }
        """;

    private const string NodeWithoutKind = """
        { "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }], "Root": { "Name": "整体", "Kind": "Container", "Nodes": [
          { "Name": "实施" }
        ] } } ] }
        """;

    private const string NodeWithUnknownKind = """
        { "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }], "Root": { "Name": "整体", "Kind": "Container", "Nodes": [
          { "Name": "实施", "Kind": "Bogus" }
        ] } } ] }
        """;

    private const string ReferenceNodeWithKind = """
        { "Nodes": [ { "Name": "执行", "Kind": "Llm" } ],
          "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }], "Root": { "Name": "整体", "Kind": "Container", "Nodes": [
            { "Label": "实施", "Kind": "Llm", "Use": "执行" }
          ] } } ] }
        """;

    private const string ContainerWithoutChildren = """
        { "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }], "Root": { "Name": "整体", "Kind": "Container" } } ] }
        """;

    private const string ExecutableWithChildren = """
        { "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }], "Root": { "Name": "整体", "Kind": "Llm", "Nodes": [
          { "Name": "实施", "Kind": "Llm" }
        ] } } ] }
        """;

    private const string InputWithContextPort = """
        { "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }], "Root": { "Name": "整体", "Kind": "Container", "Nodes": [
          { "Name": "收集", "Kind": "Input", "Outputs": [{ "Name": "背景", "Type": "Context" }] }
        ] } } ] }
        """;

    private const string ExecutionWithDynamicBinding = """
        { "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }], "Root": { "Name": "整体", "Kind": "Container", "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ], "Nodes": [
          { "Name": "准备", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "结论", "Type": "Text" }], "From": [ { "目标": "@目标" } ] },
          { "Name": "实施", "Kind": "Llm", "Inputs": [{ "Name": "计划" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME", "计划": "准备@结论" }, "From": [ { "计划": "准备@结论" } ] }
        ] } } ] }
        """;

    private const string InputWithDynamicBinding = """
        { "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }], "Root": { "Name": "整体", "Kind": "Container", "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ], "Nodes": [
          { "Name": "收集", "Kind": "Input", "Inputs": [{ "Name": "计划" }], "Bindings": { "计划": "准备@结论" }, "From": [ { "计划": "准备@结论" } ] },
          { "Name": "准备", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "结论", "Type": "Text" }], "From": [ { "目标": "@目标" } ] }
        ] } } ] }
        """;

    private const string ReferenceWithOutputs = """
        { "Nodes": [ { "Name": "分析库", "Kind": "Llm" } ],
          "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }], "Root": { "Name": "整体", "Kind": "Container", "Nodes": [
            { "Label": "分析", "Use": "分析库", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "结论", "Type": "Text" }] }
          ] } } ] }
        """;

    private const string InputTypeOutOfDomain = """
        { "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }], "Root": { "Name": "整体", "Kind": "Container", "Nodes": [
          { "Name": "准备", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "结论", "Type": "Text" }] },
          { "Name": "实施", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Inputs": [{ "Name": "结论", "Type": "Bogus" }], "From": [ { "结论": "准备@结论" } ] }
        ] } } ] }
        """;

    private const string OutputTypeOutOfDomain = """
        { "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }], "Root": { "Name": "整体", "Kind": "Container", "Nodes": [
          { "Name": "准备", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "结论", "Type": "Bogus" }] },
          { "Name": "实施", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "结论": "准备@结论" } ] }
        ] } } ] }
        """;

    private const string ContainerOutPortMissing = """
        { "Nodes": [
            { "Name": "允许工具", "Kind": "Llm", "Inputs": [{ "Name": "目标" }], "Outputs": [{ "Name": "结论", "Type": "Text" }] },
            {
              "Name": "交付",
              "Kind": "Container",
              "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }],
              "Outputs": [{"Name": "结论", "Type": "Text", "Mode": "Constant"}], "Publish": { "Sources": { "结论": "实施@不存在" } },
              "Nodes": [ { "Label": "实施", "Use": "允许工具", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ] } ]
            }
          ],
          "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }], "Root": { "Name": "整体", "Kind": "Container", "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ], "Nodes": [
            { "Label": "交付", "Use": "交付", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ] },
            { "Name": "复盘", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "不存在": "交付@不存在" } ] }
          ] } } ]
        }
        """;

    private const string ContainerOutCrossContainer = """
        { "Nodes": [
            { "Name": "允许工具", "Kind": "Llm", "Outputs": [{ "Name": "结论", "Type": "Text" }] },
            {
              "Name": "交付",
              "Kind": "Container",
              "Inputs": [{ "Name": "MODEL_NAME", "Type": "Text" }],
              "Outputs": [{"Name": "结论"}], "Publish": { "Sources": { "结论": "实施@结论" } },
              "Nodes": [ { "Label": "实施", "Use": "允许工具", "Bindings": { "MODEL_NAME": "@MODEL_NAME" } } ]
            }
          ],
          "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }], "Root": { "Name": "整体", "Kind": "Container", "Inputs": [{ "Name": "结论" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "结论": "交付.实施@结论" } ], "Nodes": [
            { "Label": "交付", "Use": "交付", "Bindings": { "MODEL_NAME": "@MODEL_NAME" } },
            { "Name": "复盘", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "结论": "@结论" } ] }
          ] } } ]
        }
        """;

    private const string ReferenceContainerFrom = """
        {
          "Nodes": [ { "Name": "组", "Kind": "Container", "Inputs": [{ "Name": "MODEL_NAME", "Type": "Text" }], "Nodes": [ { "Name": "做", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "结论", "Type": "Text", "Mode": "Constant", "Value": "固定" }] } ] } ],
          "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }], "Root": { "Name": "整体", "Kind": "Container", "Inputs": [{ "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Nodes": [
            { "Label": "组实例", "Use": "组", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "做": "做@结论" } ] }
          ] } } ]
        }
        """;

    /// <summary>覆盖端口声明、系统指令、次数上限与接线标记等结构字段，用于读写往返。</summary>
    private const string StructuralFlow = """
        {
          "Flows": [
            { "Name": "默认", "Description": "结构覆盖", "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }],
              "Root": { "Name": "整体", "Kind": "Container", "Outputs": [{"Name": "结论"}], "Publish": { "Sources": { "结论": "准备@结论" } }, "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ], "Nodes": [
              { "Name": "准备", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "结论", "Type": "Text" }], "Parameters": { "SystemPrompt": ["背景"] }, "MaxExecutions": 2, "From": [ { "目标": "@目标" } ] },
              { "Name": "规划", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Parameters": { "Prompt": "写出计划" }, "Outputs": [{ "Name": "计划", "Type": "Text" }], "From": [ { "目标": "@目标" } ] },
              { "Name": "实施", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "计划": "规划@计划" } ] },
              { "Name": "收尾", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                "Inputs": [{ "Name": "结论" }, { "Name": "信号", "Type": "Signal", "Optional": true }],
                "From": [ { "结论": "准备@结论", "信号": "准备@结论" } ] }
            ] } }
          ]
        }
        """;

    [Fact(DisplayName = "未知工具的工具端口映射被拒绝")]
    public void ToolPortMappingForAnUnknownToolIsRejected()
    {
        IReadOnlyList<(string Code, string Description)> errors = Errors("""
            {
              "Flows": [
                {
                  "Name": "默认",
                  "Ports": [ { "Name": "目标", "Type": "Text" }, { "Name": "任务路径", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" } ],
                  "Root": {
                    "Name": "实施",
                    "Kind": "Llm",
                    "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                    "Inputs": [ { "Name": "目标", "Type": "Text" }, { "Name": "任务路径", "Type": "Text" } ],
                    "Parameters": { "Tools": [ "file" ], "ToolPorts": { "missing": { "root": "任务路径" } } },
                    "From": [ { "目标": "@目标", "任务路径": "@任务路径" } ]
                  }
                }
              ]
            }
            """);

        AssertErrorsContain(
            errors,
            Node("流程 默认 的节点 实施：工具路径 missing 没有匹配任何已注册工具。"));
    }

    [Fact(DisplayName = "白名单工具缺少映射被拒绝")]
    public void WhitelistedToolWithoutAMappingIsRejected()
    {
        IReadOnlyList<(string Code, string Description)> errors = Errors("""
            {
              "Flows": [
                {
                  "Name": "默认",
                  "Ports": [ { "Name": "目标", "Type": "Text" }, { "Name": "任务路径", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" } ],
                  "Root": {
                    "Name": "实施",
                    "Kind": "Llm",
                    "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                    "Inputs": [ { "Name": "目标", "Type": "Text" }, { "Name": "任务路径", "Type": "Text" } ],
                    "Parameters": { "Tools": [ "file/read" ] },
                    "From": [ { "目标": "@目标", "任务路径": "@任务路径" } ]
                  }
                }
              ]
            }
            """);

        AssertErrorsContainText(errors, FlowErrorCodes.FlowEntry, "缺少路径变量 root 的映射");
    }

    [Fact(DisplayName = "成员节点引用外层作用域的端口")]
    public void ContainerMemberCanReferenceTheOuterScopePort() =>
        Assert.Empty(Errors("""
                {
                  "Flows": [
                    {
                      "Name": "默认",
                      "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }],
                      "Root": {
                        "Name": "整体",
                        "Kind": "Container",
                        "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }],
                        "From": [ { "目标": "@目标" } ],
                        "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                        "Nodes": [
                          { "Name": "实施", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [{ "目标": "@目标" }] }
                        ]
                      }
                    }
                  ]
                }
                """));

    [Fact(DisplayName = "容器成员不能引用容器外的节点，跨边界传值经容器的 Bindings 与 @端口")]
    public void ContainerMemberCannotReferenceANodeOutsideTheContainer() =>
        AssertErrors(
            Errors("""
                {
                  "Flows": [
                    {
                      "Name": "默认",
                      "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }],
                      "Root": {
                        "Name": "整体",
                        "Kind": "Container",
                        "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }],
                        "From": [ { "目标": "@目标" } ],
                        "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                        "Nodes": [
                          { "Name": "准备", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "结论", "Type": "Text" }], "From": [{ "目标": "@目标" }] },
                          {
                            "Name": "内层",
                            "Kind": "Container",
                            "Inputs": [{ "Name": "MODEL_NAME", "Type": "Text" }],
                            "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                            "Nodes": [
                              { "Name": "实施", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [{ "结论": "准备@结论" }] }
                            ]
                          }
                        ]
                      }
                    }
                  ]
                }
                """),
            Node("流程 默认 的节点 实施：From 引用的节点 准备 不在容器 内层 的作用域里。"));

    [Fact(DisplayName = "成员节点的输入引用外层作用域的端口")]
    public void ContainerMemberInReferencesTheOuterScopePort() =>
        Assert.Empty(Errors("""
                {
                  "Flows": [
                    {
                      "Name": "默认",
                      "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }],
                      "Root": {
                        "Name": "整体",
                        "Kind": "Container",
                        "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }],
                        "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                        "From": [ { "目标": "@目标" } ],
                        "Nodes": [
                          {
                            "Name": "内层",
                            "Kind": "Container",
                            "Inputs": [{ "Name": "计划" }, { "Name": "MODEL_NAME", "Type": "Text" }],
                            "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                            "From": [ { "计划": "@目标" } ],
                            "Nodes": [
                              { "Name": "实施", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [{ "计划": "@计划" }] }
                            ]
                          }
                        ]
                      }
                    }
                  ]
                }
                """));

    [Fact(DisplayName = "内联容器声明传入端口并由 Bindings 绑定，嵌套容器经 @端口 透传外层传入值")]
    public void NestedInlineContainerPassesOuterPortThrough() =>
        Assert.Empty(Errors("""
            {
              "Flows": [
                {
                  "Name": "默认",
                  "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }],
                  "Root": {
                    "Name": "整体",
                    "Kind": "Container",
                    "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }],
                    "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                    "From": [ { "目标": "@目标" } ],
                    "Nodes": [
                      { "Name": "准备", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "结论", "Type": "Text" }], "From": [{ "目标": "@目标" }] },
                      {
                        "Name": "内层",
                        "Kind": "Container",
                        "Inputs": [{ "Name": "计划" }, { "Name": "MODEL_NAME", "Type": "Text" }],
                        "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                        "From": [ { "计划": "准备@结论" } ],
                        "Nodes": [
                          { "Name": "实施", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [{ "计划": "@计划" }] }
                        ]
                      }
                    ]
                  }
                }
              ]
            }
            """));

    [Fact(DisplayName = "容器 In 的键必须是容器声明的传入端口")]
    public void ContainerInWithAnUndeclaredPortIsRejected() =>
        AssertErrors(
            Errors("""
                {
                  "Flows": [
                    {
                      "Name": "默认",
                      "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "风格", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }],
                      "Root": {
                        "Name": "整体",
                        "Kind": "Container",
                        "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }],
                        "Bindings": { "风格": "@风格", "MODEL_NAME": "@MODEL_NAME" },
                        "From": [ { "目标": "@目标" } ],
                        "Nodes": [
                          { "Name": "实施", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [{ "目标": "@目标" }] }
                        ]
                      }
                    }
                  ]
                }
                """),
            Node("流程 默认 的节点 整体：绑定目标 风格 不是已声明的输入端口。"));

    [Fact(DisplayName = "容器输入端口名在同一节点内唯一")]
    public void ContainerDuplicateInputPortIsRejected() =>
        AssertErrors(
            Errors("""
                {
                  "Flows": [
                    {
                      "Name": "默认",
                      "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }],
                      "Root": {
                        "Name": "整体",
                        "Kind": "Container",
                        "Inputs": [{ "Name": "目标" }, { "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }],
                        "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                        "From": [ { "目标": "@目标" } ],
                        "Nodes": [
                          { "Name": "实施", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [{ "目标": "@目标" }] }
                        ]
                      }
                    }
                  ]
                }
                """),
            Node("流程 默认 的节点 整体：输入端口 目标 重复。"));

    [Fact(DisplayName = "容器声明的传入端口全部要给出绑定，未使用的端口也不例外")]
    public void ContainerInputWithoutBindingIsRejected() =>
        AssertErrors(
            Errors("""
                {
                  "Flows": [
                    {
                      "Name": "默认",
                      "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }],
                      "Root": {
                        "Name": "整体",
                        "Kind": "Container",
                        "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }],
                        "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                        "Nodes": [
                          { "Name": "实施", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [{ "目标": "@目标" }] }
                        ]
                      }
                    }
                  ]
                }
                """),
            Node("流程 默认 的节点 目标：端口 @目标 没有绑定来源。"));

    [Fact(DisplayName = "根容器的传入端口只能引用流程开始端口")]
    public void RootContainerInCannotReferenceANonStartNode() =>
        AssertErrors(
            Errors("""
                {
                  "Flows": [
                    {
                      "Name": "默认",
                      "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }],
                      "Root": {
                        "Name": "整体",
                        "Kind": "Container",
                        "Inputs": [{ "Name": "计划" }, { "Name": "MODEL_NAME", "Type": "Text" }],
                        "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                        "From": [ { "计划": "自造@计划" } ],
                        "Nodes": [
                          { "Name": "实施", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" } }
                        ]
                      }
                    }
                  ]
                }
                """),
            Node("流程 默认 的节点 整体：引用的节点 自造 不在流程里。"));

    [Fact(DisplayName = "根容器没有更外层作用域，未声明的开始端口不能取用")]
    public void RootContainerInCannotReferenceAnOuterPort() =>
        AssertErrors(
            Errors("""
                {
                  "Flows": [
                    {
                      "Name": "默认",
                      "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }],
                      "Root": {
                        "Name": "整体",
                        "Kind": "Container",
                        "Inputs": [{ "Name": "计划" }, { "Name": "MODEL_NAME", "Type": "Text" }],
                        "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                        "From": [ { "计划": "@计划" } ],
                        "Nodes": [
                          { "Name": "实施", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" } }
                        ]
                      }
                    }
                  ]
                }
                """),
            Node("流程 默认 的节点 计划：端口 @计划 没有绑定来源。"));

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

    private const string StartValueAndDefaultFlow = """
        {
          "Flows": [
            {
              "Name": "默认",
              "Ports": [
                  { "Name": "目标", "Type": "Text" },
                  { "Name": "分支", "Type": "Text", "Mode": "Constant", "Value": "main", "Default": "fallback" },
                  { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }
                ],
              "Root": { "Name": "干活", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" } }
            }
          ]
        }
        """;

    /// <summary>Signal 开始端口写了 Default。</summary>
    private const string NonTextDefaultStartFlow = """
        {
          "Flows": [
            {
              "Name": "默认",
              "Ports": [
                  { "Name": "目标", "Type": "Text" },
                  { "Name": "启动", "Type": "Signal", "Mode": "Plain", "Default": "开始" },
                  { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }
                ],
              "Root": { "Name": "干活", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ] }
            }
          ]
        }
        """;

    /// <summary>非 Text 的常量开始端口没有 Value。</summary>
    private const string NonTextConstantStartFlow = """
        {
          "Flows": [
            {
              "Name": "默认",
              "Ports": [
                  { "Name": "目标", "Type": "Text" },
                  { "Name": "触发", "Type": "Signal", "Mode": "Constant" },
                  { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }
                ],
              "Root": { "Name": "干活", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ] }
            }
          ]
        }
        """;

    /// <summary>流程文件还写着 HostStartInputs：这份配置已不属于流程文件。</summary>
    private const string StartDefaultWithHostInputFlow = """
        {
          "Flows": [
            {
              "Name": "默认",
              "Ports": [
                  { "Name": "分支", "Type": "Text", "Default": "main" },
                  { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }
                ],
              "HostStartInputs": { "分支": "WORKSPACE_PATH" },
              "Root": { "Name": "干活", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" } }
            }
          ]
        }
        """;

    private const string NodeOutputDefaultFlow = """
        {
          "Flows": [
            {
              "Name": "默认",
              "Ports": [
                  { "Name": "目标", "Type": "Text" },
                  { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }
                ],
              "Root": {
                "Name": "干活",
                "Kind": "Llm",
                "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                "Outputs": [{ "Name": "结论", "Type": "Text", "Default": "x" }]
              }
            }
          ]
        }
        """;

    /// <summary>类型给出输出端口的节点不写 Outputs。</summary>
    private const string GivenOutputFlow = """
        { "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }], "Root": { "Name": "执行", "Kind": "Given" } } ] }
        """;

    /// <summary>类型给出输出端口的节点写了 Outputs。</summary>
    private const string GivenOutputWithDeclaredPortsFlow = """
        { "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }], "Root": { "Name": "执行", "Kind": "Given", "Outputs": [{ "Name": "Output", "Type": "Text" }] } } ] }
        """;

    /// <summary>节点库定义不写 Outputs，端口由类型给出。</summary>
    private const string GivenOutputLibraryFlow = """
        {
          "Nodes": [
            { "Name": "库执行", "Kind": "Given", "Inputs": [{ "Name": "触发", "Type": "Signal", "Optional": true }] }
          ],
          "Flows": [
            {
              "Name": "默认",
              "Ports": [{ "Name": "目标", "Type": "Signal", "Mode": "Plain" }],
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Inputs": [{ "Name": "目标", "Type": "Signal" }],
                "From": [{ "目标": "@目标" }],
                "Nodes": [
                  { "Label": "执行", "Use": "库执行", "From": [{ "触发": "@目标" }] }
                ]
              }
            }
          ]
        }
        """;

    /// <summary>按给定类型描述编译一份文档，读取失败时给读取错误。</summary>
    private static ErrorOr<IReadOnlyList<FlowGraph>> CompileWith(INodeTypeDescription description, string json)
    {
        NodeTypeDescriptionRegistry files = TestTypeFiles.Registry();
        files.Register(description);
        ErrorOr<FlowDescriptionSet> document = FlowDescriptionSetSource.Read(json);
        if (document.IsError)
        {
            return document.ErrorsOrEmptyList;
        }

        return GraphCompilerTestHelper.Compile(files, document.Value);
    }

    /// <summary>类型给出输出端口的测试类型：Output 承载文本，Completed 表示完成。</summary>
    private sealed class GivenOutputDescription : INodeTypeDescription
    {
        private static readonly NodeTypeShape DeclaredShape = new()
        {
            InputTypes = [PortTypes.Text, PortTypes.Signal],
            Outputs = new OutputDeclaration.Given(
            [
                new Port(new PortName("Output"), PortTypes.Text),
                new Port(new PortName("Completed"), PortTypes.Signal),
            ]),
        };

        public NodeKind Kind { get; } = new("Given");

        public NodeTypeShape Shape => DeclaredShape;

        public IReadOnlyList<ParameterField> Fields => [];

        public INodeType Read(IParameterReader values, ValidationMessageHandler fail) => new GivenOutputType();

        private sealed class GivenOutputType : INodeType, INodeTypeValidation
        {
            public NodeKind Kind { get; } = new("Given");

            public NodeTypeShape Shape => DeclaredShape;

            public void Validate(NodeSpec node, NodeScope scope, ValidationErrorHandler fail)
            {
            }
        }
    }

    /// <summary>节点作用域或节点库作用域的预期错误：错误码是节点条目错误。</summary>
    private static (string Code, string Description) Node(string description) =>
        (FlowErrorCodes.FlowEntry, description);

    /// <summary>节点作用域的多条预期错误，按给定顺序。</summary>
    private static (string Code, string Description)[] Nodes(params string[] descriptions) =>
        [.. descriptions.Select(Node)];

    /// <summary>流程整体作用域的预期错误：错误码是流程组合错误。</summary>
    private static (string Code, string Description) Body(string description) =>
        (FlowErrorCodes.FlowComposition, description);

    /// <summary>把文件形状的 JSON 装配成流程，取错误码与说明。</summary>
    private static IReadOnlyList<(string Code, string Description)> Errors(string json) =>
        CompileErrors(json, ensureFromInputs: true);

    private static IReadOnlyList<(string Code, string Description)> RawErrors(string json) =>
        CompileErrors(json, ensureFromInputs: false);

    private static IReadOnlyList<(string Code, string Description)> CompileErrors(
        string json,
        bool ensureFromInputs)
    {
        ErrorOr<FlowDescriptionSet> content = FlowDescriptionSetSource.Read(json);
        if (content.IsError)
        {
            return [.. content.ErrorsOrEmptyList.Select(Describe)];
        }

        return
        [
            .. GraphTestCompiler.Compile(content.Value, ensureFromInputs)
                .ErrorsOrEmptyList
                .Select(Describe),
        ];
    }

    private static (string Code, string Description) Describe(Error error) =>
        (error.Code, error.Description);

    /// <summary>断言结果出错并给出给定错误码，说明文本包含给定片段。</summary>
    private static void AssertError(ErrorOr<IReadOnlyList<FlowGraph>> compiled, string code, string text)
    {
        Assert.True(compiled.IsError, $"应当出错并给出错误码 {code}。");
        Assert.Contains(compiled.ErrorsOrEmptyList, error => error.Code == code);
        Assert.Contains(
            compiled.ErrorsOrEmptyList,
            error => error.Description.Contains(text, StringComparison.Ordinal));
    }
}
