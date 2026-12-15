using Kuroe.Flow.Compilation;
using Kuroe.Host.Ability.Node.Container;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Flow;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.FlowDescription.Semantics;
using Kuroe.Kernel.TaskModel.Contract;
using Xunit;

namespace Kuroe.FlowDescription.Compilation.Tests.Validation;

/// <summary>流程静态校验规则：直接构造模型，一条规则一个测试，断言完整错误说明集合。</summary>
public sealed class FlowRulesTests
{
    [Fact(DisplayName = "没有名称的节点被拒绝")]
    public void NodeWithoutNameIsRejected() =>
        Assert.Equal(
            [NodeError("(未命名)", "节点名不能为空。")],
            Errors(Flow(Container("整体", Plan(string.Empty)))));

    [Fact(DisplayName = "含 at 符号的节点名被拒绝")]
    public void NodeNameWithAtIsRejected() =>
        Assert.Equal(
            [NodeError("成员@目标", "节点名不能含 @，@ 是端口引用的分隔符。")],
            Errors(Flow(Container("整体", Text("成员@目标")))));

    [Fact(DisplayName = "含 at 符号的节点标签被拒绝")]
    public void NodeWithAtLabelIsRejected() =>
        Assert.Equal(
            [NodeError("成员@目标", "节点标签不能含 @，@ 是端口引用的分隔符。")],
            Errors(Flow(Container("整体", Reference("成员@目标", "干活")))));

    [Fact(DisplayName = "重复节点标签被拒绝")]
    public void DuplicateNodeLabelIsRejected() =>
        Assert.Equal(
            [NodeError("制定计划", "同一容器内的节点标签重复。")],
            Errors(Flow(
                Container("整体", Plan("制定计划"), Text("制定计划")))));

    [Fact(DisplayName = "执行节点执行上限为零被拒绝")]
    public void ExecutableMaxExecutionsZeroIsRejected() =>
        Assert.Equal(
            [NodeError("干活", "MaxExecutions 必须是正整数。")],
            Errors(Flow(Container("整体", Exec("干活", new ExecutableSpec { MaxExecutions = 0 })))));

    [Fact(DisplayName = "执行节点执行上限为负被拒绝")]
    public void ExecutableMaxExecutionsNegativeIsRejected() =>
        Assert.Equal(
            [NodeError("干活", "MaxExecutions 必须是正整数。")],
            Errors(Flow(Container("整体", Exec("干活", new ExecutableSpec { MaxExecutions = -1 })))));

    [Fact(DisplayName = "容器执行上限为零被拒绝")]
    public void ContainerMaxExecutionsZeroIsRejected() =>
        Assert.Equal(
            [NodeError("整体", "MaxExecutions 必须是正整数。")],
            Errors(Flow(Container("整体", Text("干活")) with { MaxExecutions = 0 })));

    [Fact(DisplayName = "容器执行上限为负被拒绝")]
    public void ContainerMaxExecutionsNegativeIsRejected() =>
        Assert.Equal(
            [NodeError("整体", "MaxExecutions 必须是正整数。")],
            Errors(Flow(Container("整体", Text("干活")) with { MaxExecutions = -2 })));

    [Fact(DisplayName = "容器来源接线动态输入")]
    public void ContainerFromWiresDynamicInputs() =>
        Assert.Empty(
            Errors(Flow(
                Container("容器", Plan("规划")) with
                {
                    Inputs = [In("目标")],
                    From = [StartRef()],
                })));

    [Fact(DisplayName = "容器来源目标必须声明")]
    public void ContainerFromTargetMustBeDeclared() =>
        Assert.Equal(
            [NodeError("容器", "From 连接的目标输入端口 结论 没有在节点上声明。")],
            Errors(Flow(
                Container("容器", Plan("规划")) with { From = [Ref("规划", "结论")] })));

    [Fact(DisplayName = "没有输出端口的开始节点被接受")]
    public void StartWithoutOutputPortIsAccepted() =>
        Assert.Empty(Errors(new FlowDefinition(new FlowName("默认"), null,
            [], Exec("干活", new ExecutableSpec()) with { From = [] })));

    [Fact(DisplayName = "含非数据端口的开始节点被拒绝")]
    public void StartWithNonDataPortIsRejected() =>
        Assert.Equal(
            [BodyError("开始端口 目标 的动态类型只能是 Text 或 Signal，常量端口可以使用任意类型。")],
            Errors(new FlowDefinition(new FlowName("默认"), null,
                [ContextPort("目标")], Container("整体", Exec("干活", new ExecutableSpec()) with { From = [] }))));

    [Fact(DisplayName = "来源目标必须在节点上声明")]
    public void FromTargetMustBeDeclared()
    {
        NodeSpec node = NodeSpec.Define(new NodeName("干活")) with
        {
            Type = TestNodeTypes.PlainExecutable,
            Spec = new ExecutableSpec(),
            From = [StartRef()],
        };

        Assert.Equal(
            [NodeError("干活", "From 连接的目标输入端口 目标 没有在节点上声明。")],
            Errors(Flow(Container("整体", node))));
    }

    [Fact(DisplayName = "含常量端口的开始节点被接受")]
    public void StartWithConstantPortIsAccepted() =>
        Assert.Empty(Errors(StartFlow([StartOutput, P("背景") with { Value = "固定背景" }])));

    [Fact(DisplayName = "没有输入端口的开始节点被接受")]
    public void StartWithoutAnInputPortIsAccepted() =>
        Assert.Empty(Errors(StartFlow([P("目标") with { Value = "固定" }])));

    [Fact(DisplayName = "含两个目标端口的开始节点被接受")]
    public void StartWithTwoGoalPortsIsAccepted() =>
        Assert.Empty(Errors(StartFlow([StartOutput, P("另一目标")])));

    [Fact(DisplayName = "空白值的开始端口被拒绝")]
    public void StartWithBlankValueIsRejected() =>
        Assert.Equal(
            [BodyError("开始端口 背景 的 Value 不能为空。")],
            Errors(StartFlow([StartOutput, P("背景") with { Value = " " }])));

    [Fact(DisplayName = "重复的开始端口被拒绝")]
    public void StartWithDuplicatePortIsRejected() =>
        Assert.Equal(
            [BodyError("开始端口 背景 重复。")],
            Errors(StartFlow([StartOutput, P("背景") with { Value = "成员" }, P("背景") with { Value = "目标" }])));

    [Fact(DisplayName = "开始端口名可以取宿主输入名，流程编译不把命名当作绑定")]
    public void StartPortCanUseAHostInputName() =>
        Assert.Empty(Errors(StartFlow([StartOutput, P("WORKSPACE_PATH")])));

    [Fact(DisplayName = "带默认值的开始端口是流程结构的一部分，流程编译不判断它是否由宿主给值")]
    public void StartPortWithDefaultIsAccepted() =>
        Assert.Empty(Errors(StartFlow([StartOutput, P("分支") with { Default = "main" }])));

    [Fact(DisplayName = "名为开始的节点被接受")]
    public void NodeNamedStartIsAccepted() =>
        Assert.Empty(Errors(Flow(Container("整体", Text("Start")))));

    [Fact(DisplayName = "标签为开始的节点被接受")]
    public void NodeWithStartLabelIsAccepted() =>
        Assert.Empty(Errors(Flow(Container("整体", Reference("Start", "干活")))));

    [Fact(DisplayName = "静态默认值使节点从开始可达")]
    public void NodeWithStaticDefaultIsReachableFromStart() =>
        Assert.Empty(Errors(Flow(
            Container("整体",
                Exec("干活", new ExecutableSpec()) with
                {
                    From = [],
                    Inputs = [new InputPort(PN("目标"), PortTypes.Text, defaultValue: "默认")],
                },
                Exec("收尾", new ExecutableSpec()) with
                {
                    From = [],
                    Inputs = [new InputPort(PN("目标"), PortTypes.Text, defaultValue: "默认")],
                }))));

    [Fact(DisplayName = "两个上下文端口被拒绝")]
    public void TwoContextPortsAreRejected() =>
        Assert.Equal(
            [NodeError("分析", "Context 输出端口至多声明一个。")],
            Errors(Flow(
                Container("整体", Text("分析") with { Outputs = [ContextPort("成员"), ContextPort("目标")] }))));

    [Fact(DisplayName = "重复输出端口被拒绝")]
    public void DuplicateOutputPortIsRejected() =>
        Assert.Equal(
            [NodeError("分析", "输出端口 结论 重复。")],
            Errors(Flow(Container("整体", Text("分析") with { Outputs = [P("结论"), P("结论")] }))));

    [Fact(DisplayName = "流程规则节点输出默认值被拒绝")]
    public void NodeOutputDefaultIsRejected() =>
        Assert.Equal(
            [NodeError("干活", "输出端口 结论 不能写 Default，Default 只用于开始端口。")],
            Errors(Flow(
                Container("整体", Exec("干活", new ExecutableSpec()) with
                {
                    Outputs = [P("结论") with { Default = "x" }],
                }))));

    [Fact(DisplayName = "引用缺失节点被拒绝")]
    public void ReferenceToMissingNodeIsRejected() =>
        Assert.Equal(
            [MemberError("容器/内部", "引用的节点 不存在 不在流程里。")],
            Errors(Flow(
                Container("整体",
                    Plan("制定计划"),
                    Container("容器", Text("内部") with { Inputs = [In("结论")], From = [Ref("不存在", "结论")] })))));

    [Fact(DisplayName = "信号来自缺失节点被拒绝")]
    public void SignalFromMissingNodeIsRejected() =>
        Assert.Equal(
            [NodeError("触发", "引用的节点 不存在 不在流程里。")],
            Errors(Flow(Text("触发") with
            {
                Inputs = [In("结论", PortTypes.Signal)],
                From = [Signal("不存在", "结论")],
            })));

    [Fact(DisplayName = "引用缺失端口被拒绝")]
    public void ReferenceToMissingPortIsRejected() =>
        Assert.Equal(
            [MemberError("实施", "节点 整体/分析 没有输出端口 不存在。")],
            Errors(Flow(
                Container("整体",
                    Text("分析") with { Outputs = [P("结论")] },
                    Text("实施") with { Inputs = [In("不存在")], From = [Ref("分析", "不存在")] }))));

    [Fact(DisplayName = "文本输出接上下文输入被拒绝")]
    public void ContextInputFromTextOutputIsRejected() =>
        Assert.Equal(
            [MemberError("实施", "Context 输入来源 整体/箱子@结论 必须产出 Context 端口，实际来源端口 结论 是 Text。")],
            Errors(Flow(
                Container("整体",
                    Container("箱子", Text("干活") with { Outputs = [P("结论")] }) with
                    {
                        Outputs = [P("结论")],
                        Publish = PublishTo("结论", "干活", "结论"),
                    },
                    Text("实施") with { Inputs = [In("结论", PortTypes.Context)], From = [Context("箱子", "结论")] }))));

    [Fact(DisplayName = "绑定端口接上下文输入被拒绝")]
    public void ContextInputFromBoundPortIsRejected() =>
        Assert.Equal(
            [
                MemberError("实施", "引用 @输入 没有绑定来源。"),
            ],
            Errors(Flow(Container("整体", Text("实施") with { Inputs = [In("输入", PortTypes.Context)], From = [BoundContext("输入")] }))));

    [Fact(DisplayName = "重复来源链接被拒绝")]
    public void DuplicateFromLinkIsRejected() =>
        Assert.Equal(
            [NodeError("接收", "From 组内的目标输入端口 结论 出现多次。")],
            Errors(Flow(
                Container("整体",
                    Text("来源") with { Outputs = [P("结论")] },
                    Text("接收") with { Inputs = [In("结论")], From = [Twice("结论", "来源", "结论")] }))));

    [Fact(DisplayName = "组间来源端口不重复：同一来源端口出现在多个组里即接线重复")]
    public void SourcePortRepeatedAcrossGroupsIsRejected() =>
        Assert.Equal(
            [MemberError("汇合", "From 的来源端口 整体/成员@结论 出现在多个组里。")],
            Errors(Flow(
                Container("整体",
                    Text("成员") with { Outputs = [P("结论")] },
                    Text("目标") with { Outputs = [P("结论")] },
                    Text("汇合") with
                    {
                        Inputs = [In("成员"), new InputPort(PN("目标"), PortTypes.Text, optional: true)],
                        From = [Group(("成员", "结论")), Group(("成员", "结论"), ("目标", "结论"))],
                    }))));

    [Fact(DisplayName = "来源端口只按组划分归属：同一组内给不同输入名复用同一来源端口仍是合法接线")]
    public void SourcePortReusedWithinOneGroupIsAccepted() =>
        Assert.Empty(Errors(Flow(
            Container("整体",
                Text("来源") with { Outputs = [P("结论")] },
                Text("接收") with
                {
                    Inputs = [In("成员"), In("目标")],
                    From =
                    [
                        new([
                            new FromLink(new PortName("成员"), PortRef.Named(new NodeLabel("来源"), new PortName("结论"))),
                            new FromLink(new PortName("目标"), PortRef.Named(new NodeLabel("来源"), new PortName("结论"))),
                        ]),
                    ],
                }))));

    [Fact(DisplayName = "信号驱动被接受")]
    public void SignalDriverIsAccepted() =>
        Assert.Empty(Errors(Flow(
            Container("整体",
                Text("放行") with { Outputs = [P("结论"), new Port(new PortName("信号"), PortTypes.Signal)] },
                Exec("实施", new ExecutableSpec()) with
                {
                    Inputs = [In("结论"), In("批准", PortTypes.Signal)],
                    From =
                    [
                        new([
                            new FromLink(new PortName("结论"), PortRef.Named(new NodeLabel("放行"), new PortName("结论"))),
                            new FromLink(new PortName("批准"), PortRef.Named(new NodeLabel("放行"), new PortName("信号"))),
                        ]),
                    ],
                }))));

    [Fact(DisplayName = "非触发来源上的来源条件被拒绝")]
    public void FromConditionOnANonTriggerSourceIsRejected() =>
        Assert.Equal(
            [MemberError("接收", "触发条件要求来源 整体/来源@结论 是触发端口。")],
            Errors(Flow(
                Container("整体",
                    Text("来源") with { Outputs = [P("结论")] },
                    Text("接收") with
                    {
                        Inputs = [new InputPort(PN("结论"), PortTypes.Text, optional: true)],
                        From =
                        [
                            new([
                                new FromLink(
                                    PN("结论"),
                                    PortRef.Named(new NodeLabel("来源"), PN("结论")),
                                    TriggerCondition.Negative),
                            ]),
                        ],
                    }))));

    [Fact(DisplayName = "触发来源上的来源条件被接受")]
    public void FromConditionOnATriggerSourceIsAccepted() =>
        Assert.Empty(
            Errors(Flow(
                Container("整体",
                    Text("来源") with
                    {
                        Outputs = [new Port(PN("结论"), PortTypes.Text, mode: PortMode.Trigger)],
                    },
                    Text("接收") with
                    {
                        Inputs = [new InputPort(PN("结论"), PortTypes.Text, optional: true)],
                        From =
                        [
                            new([
                                new FromLink(
                                    PN("结论"),
                                    PortRef.Named(new NodeLabel("来源"), PN("结论")),
                                    TriggerCondition.Negative),
                            ]),
                        ],
                    }))));

    [Fact(DisplayName = "容器输出触发不要求成员端口触发")]
    public void ContainerOutputTriggerDoesNotRequireTheMemberPortToTrigger() =>
        Assert.Empty(
            Errors(Flow(
                Container("整体",
                    Text("成员") with { Outputs = [P("结论")] }) with
                {
                    Outputs =
                    [
                        new Port(PN("结论"), PortTypes.Text, mode: PortMode.Trigger),
                    ],
                    Publish = PublishTo("结论", "成员", "结论"),
                })));

    [Fact(DisplayName = "容器输出绑定缺少端口的子容器被拒绝")]
    public void ContainerOutBoundToSubContainerWithoutThePortIsRejected() =>
        Assert.Equal(
            [NodeError("整体/交付", "输出端口 结果 的来源节点 整体/交付/撰写组 没有输出端口 结论。")],
            Errors(Flow(
                Container("整体",
                    Container("交付", Container("撰写组", Text("撰写") with { Outputs = [P("结论")] })) with
                    {
                        Outputs = [P("结果")],
                        Publish = PublishTo("结果", "撰写组", "结论"),
                    }))));

    [Fact(DisplayName = "没有来源的引用环被拒绝")]
    public void ReferenceCycleWithoutSourceIsRejected() =>
        Assert.Equal(
            [
                MemberError("目标", "引用环没有环外来源且环内没有输入节点，任务无法启动。"),
                MemberError("成员", "从开始不可达，不会被触发，请用 From 接到来源节点或把静态输入绑定到常量来源与 @目标。"),
                MemberError("目标", "从开始不可达，不会被触发，请用 From 接到来源节点或把静态输入绑定到常量来源与 @目标。"),
            ],
            Errors(Flow(
                Container("整体",
                    Text("成员") with
                    {
                        Inputs = [In("结论")],
                        Outputs = [P("结论")],
                        From = [Ref("目标", "结论")],
                    },
                    Text("目标") with
                    {
                        Inputs = [In("结论")],
                        Outputs = [P("结论")],
                        From = [Ref("成员", "结论")],
                    }))));

    [Fact(DisplayName = "执行节点引用自身容器被拒绝")]
    public void ExecutableReferencingItsOwnContainerIsRejected() =>
        Assert.Equal(
            [
                MemberError("交付/撰写", "执行节点不能从自身所在容器取输入，容器会永远等不到齐备。"),
                MemberError("交付/撰写", "引用环没有环外来源且环内没有输入节点，任务无法启动。"),
                MemberError("交付/撰写", "从开始不可达，不会被触发，请用 From 接到来源节点或把静态输入绑定到常量来源与 @目标。"),
            ],
            Errors(Flow(
                Container("整体",
                    Container("交付", Text("撰写") with
                    {
                        Inputs = [In("结论")],
                        Outputs = [P("结论")],
                        From = [Ref("交付", "结论")],
                    }) with
                    {
                        Outputs = [P("结论")],
                        Publish = PublishTo("结论", "撰写", "结论"),
                    }))));

    [Fact(DisplayName = "执行节点带同级引用自身容器被拒绝")]
    public void ExecutableReferencingItsOwnContainerWithSiblingIsRejected() =>
        Assert.Equal(
            [
                MemberError("交付/撰写", "执行节点不能从自身所在容器取输入，容器会永远等不到齐备。"),
                MemberError("交付/撰写", "从开始不可达，不会被触发，请用 From 接到来源节点或把静态输入绑定到常量来源与 @目标。"),
            ],
            Errors(Flow(
                Container("整体",
                    Container("交付",
                        Text("撰写") with
                        {
                            Inputs = [In("结论")],
                            Outputs = [P("结论")],
                            From = [Ref("交付", "结论")],
                        },
                        Text("排版")) with
                    {
                        Outputs = [P("结论")],
                        Publish = PublishTo("结论", "撰写", "结论"),
                    }))));

    [Fact(DisplayName = "跨作用域的容器环被拒绝")]
    public void ContainerCycleAcrossScopesIsRejected() =>
        Assert.Equal(
            [
                NodeError("整体/容器目标/目标", "引用环没有环外来源且环内没有输入节点，任务无法启动。"),
                NodeError("整体/容器成员/成员", "从开始不可达，不会被触发，请用 From 接到来源节点或把静态输入绑定到常量来源与 @目标。"),
                NodeError("整体/容器目标/目标", "从开始不可达，不会被触发，请用 From 接到来源节点或把静态输入绑定到常量来源与 @目标。"),
            ],
            Errors(Flow(
                Container("整体",
                    Container("容器成员", Text("成员") with
                    {
                        Inputs = [In("结论")],
                        Outputs = [P("结论")],
                        From = [Ref("容器目标", "结论")],
                    }) with
                    {
                        Outputs = [P("结论")],
                        Publish = PublishTo("结论", "成员", "结论"),
                    },
                    Container("容器目标", Text("目标") with
                    {
                        Inputs = [In("结论")],
                        Outputs = [P("结论")],
                        From = [Ref("容器成员", "结论")],
                    }) with
                    {
                        Outputs = [P("结论")],
                        Publish = PublishTo("结论", "目标", "结论"),
                    }))));

    [Fact(DisplayName = "每套绑定方案都必须覆盖不带默认值的输入端口：两套方案任一齐备即启动，规则接受这种写法")]
    public void AlternativeGroupsAreAccepted() =>
        Assert.Empty(Errors(Flow(
            Container("整体",
                Text("准备成员") with { Outputs = [P("结论")] },
                Text("准备目标") with { Outputs = [P("结论")] },
                Exec("实施", new ExecutableSpec()) with
                {
                    Inputs = [In("结论"), In("依据")],
                    Outputs = [P("结果")],
                    From =
                    [
                        new([
                            new FromLink(new PortName("结论"), PortRef.Named(new NodeLabel("准备成员"), new PortName("结论"))),
                            new FromLink(new PortName("依据"), PortRef.Named(new NodeLabel("准备成员"), new PortName("结论"))),
                        ]),
                        new([
                            new FromLink(new PortName("结论"), PortRef.Named(new NodeLabel("准备目标"), new PortName("结论"))),
                            new FromLink(new PortName("依据"), PortRef.Named(new NodeLabel("准备目标"), new PortName("结论"))),
                        ]),
                    ],
                }))));

    [Fact(DisplayName = "带默认值的输入端口可以不出现在 From 组里")]
    public void GroupMayOmitInputWithDefault() =>
        Assert.Empty(Errors(Flow(
            Container("整体",
                Text("准备") with { Outputs = [P("结论")] },
                Exec("实施", new ExecutableSpec()) with
                {
                    Inputs = [In("结论"), Defaulted("背景", "固定背景")],
                    From = [Ref("准备", "结论")],
                }))));

    [Fact(DisplayName = "没有默认值的输入端口仍必须由每个组覆盖")]
    public void GroupStillCoversInputWithoutDefault() =>
        Assert.Equal(
            [NodeError("实施", "From 组没有覆盖输入端口 依据。")],
            Errors(Flow(
                Container("整体",
                    Text("准备") with { Outputs = [P("结论")] },
                    Exec("实施", new ExecutableSpec()) with
                    {
                        Inputs = [In("结论"), In("依据")],
                        From = [Ref("准备", "结论")],
                    }))));

    [Fact(DisplayName = "可选输入可以不出现在 From 组里")]
    public void GroupMayOmitOptionalInput() =>
        Assert.Empty(Errors(Flow(
            Container("整体",
                Text("准备") with { Outputs = [P("结论")] },
                Exec("实施", new ExecutableSpec()) with
                {
                    Inputs = [In("结论"), new InputPort(PN("触发"), PortTypes.Signal, optional: true)],
                    From = [Ref("准备", "结论")],
                }))));

    [Fact(DisplayName = "默认值只用于 Text 输入端口，Context 输入端口不能声明")]
    public void DefaultOnContextInputIsRejected() =>
        Assert.Equal(
            [NodeError("实施", "输入端口 结论 的默认值只用于 Text 输入端口。")],
            Errors(Flow(
                Container("整体",
                    Text("准备") with { Outputs = [P("结论")] },
                    Exec("实施", new ExecutableSpec()) with
                    {
                        Inputs = [new InputPort(PN("结论"), PortTypes.Context, null, "固定背景")],
                        From = [Context("准备", "结论")],
                    }))));

    [Fact(DisplayName = "默认值只用于 Text 输入端口，Signal 输入端口不能声明")]
    public void DefaultOnSignalInputIsRejected() =>
        Assert.Equal(
            [NodeError("实施", "输入端口 结论 的默认值只用于 Text 输入端口。")],
            Errors(Flow(
                Container("整体",
                    Text("准备") with { Outputs = [P("结论")] },
                    Exec("实施", new ExecutableSpec()) with
                    {
                        Inputs = [new InputPort(PN("结论"), PortTypes.Signal, null, "固定背景")],
                        From = [Signal("准备", "结论")],
                    }))));

    [Fact(DisplayName = "默认值不能是空白文本")]
    public void BlankInputDefaultIsRejected() =>
        Assert.Equal(
            [NodeError("实施", "输入端口 背景 的默认值不能为空。")],
            Errors(Flow(
                Container("整体",
                    Text("准备") with { Outputs = [P("结论")] },
                    Exec("实施", new ExecutableSpec()) with
                    {
                        Inputs = [In("结论"), Defaulted("背景", "  ")],
                        From = [Ref("准备", "结论")],
                    }))));

    [Fact(DisplayName = "容器输入端口是绑定接口，不声明默认值")]
    public void ContainerInputDefaultIsRejected() =>
        Assert.Equal(
            [NodeError("整体", "容器输入端口 计划 不能声明默认值，值由引用处的绑定或 From 提供。")],
            Errors(Flow(
                Container("整体", Text("干活")) with
                {
                    Inputs = [new InputPort(PN("计划"), PortTypes.Text, null, "固定计划")],
                    From = [new FromGroup([new FromLink(PN("计划"), PortRef.Start(StartPort))])],
                })));

    [Fact(DisplayName = "输入端口名在同一节点内唯一，与输出端口同一份规则")]
    public void DuplicateInputPortIsRejected() =>
        Assert.Equal(
            [NodeError("接收", "输入端口 结论 重复。")],
            Errors(Flow(
                Container("整体",
                    Text("来源") with { Outputs = [P("结论")] },
                    Text("接收") with { Inputs = [In("结论"), In("结论")], From = [Ref("来源", "结论")] }))));

    /// <summary>容器定义条目。</summary>
    private static NodeSpec Container(string name, params NodeSpec[] members) =>
        NodeSpec.Define(new NodeName(name)) with { Type = ContainerNodeTypes.Type, Nodes = [.. members] };

    /// <summary>执行节点定义条目，默认由开始入口触发。</summary>
    private static NodeSpec Text(string name) =>
        Exec(name, new ExecutableSpec());

    /// <summary>执行节点定义条目，带完整执行配置，默认由开始入口触发。</summary>
    private static NodeSpec Exec(string name, ExecutableSpec spec)
    {
        return NodeSpec.Define(new NodeName(name)) with
        {
            Type = TestNodeTypes.PlainExecutable,
            Spec = spec,
            Inputs = [new InputPort(StartPort, optional: true)],
            From = [StartRef()],
        };
    }

    /// <summary>被使用的节点，标签是它在图里的标识段，类型与执行配置取展开后的形态。</summary>
    private static NodeSpec Reference(string label, string use)
    {
        return NodeSpec.Reference(new NodeLabel(label), new NodeName(use)) with
        {
            Type = TestNodeTypes.PlainExecutable,
            Spec = new ExecutableSpec(),
            Inputs = [new InputPort(StartPort, optional: true)],
            From = [StartRef()],
        };
    }

    /// <summary>承接目标的计划节点，声明一个计划输出端口。</summary>
    private static NodeSpec Plan(string name) =>
        Exec(name, new ExecutableSpec()) with { Outputs = [P("计划")] };

    /// <summary>Text 端口声明。</summary>
    private static Port P(string name) => new(new PortName(name), PortTypes.Text);

    /// <summary>容器发布配置：一个输出端口映射到成员输出端口。</summary>
    private static NodePublish PublishTo(string output, string member, string port) =>
        new(null, new Dictionary<PortName, PortRef>
        {
            [new PortName(output)] = PortRef.Named(new NodeLabel(member), new PortName(port)),
        });

    /// <summary>Context 端口声明。</summary>
    private static Port ContextPort(string name) => new(new PortName(name), PortTypes.Context);

    /// <summary>输入端口声明，未写类型时按 Text。</summary>
    private static InputPort In(string name, PortType? type = null) =>
        new(new PortName(name), type ?? PortTypes.Text);

    /// <summary>带默认值的 Text 输入端口声明。</summary>
    private static InputPort Defaulted(string name, string value) =>
        new(new PortName(name), PortTypes.Text, null, value);

    /// <summary>命名端口的引用名。</summary>
    private static PortName PN(string name) => new(name);

    /// <summary>单来源启动组，输入名取来源端口名。</summary>
    private static FromGroup Ref(string source, string port) => One(port, source, port);

    /// <summary>信号输入的启动组，目标输入端口须声明 Signal 类型。</summary>
    private static FromGroup Signal(string source, string port) => One(port, source, port);

    /// <summary>上下文输入的启动组，目标输入端口须声明 Context 类型。</summary>
    private static FromGroup Context(string source, string port) => One(port, source, port);

    /// <summary>引用绑定端口的上下文输入。</summary>
    private static FromGroup BoundContext(string port) =>
        new([new FromLink(new PortName(port), PortRef.Bound(new PortName(port)))]);


    /// <summary>一条连接构成的启动组。</summary>
    private static FromGroup One(string input, string source, string port) =>
        new([new FromLink(new PortName(input), PortRef.Named(new NodeLabel(source), new PortName(port)))]);

    /// <summary>同一输入名两条连接的启动组，用于组内重复判定。</summary>
    private static FromGroup Twice(string input, string source, string port) =>
        new([
            new FromLink(new PortName(input), PortRef.Named(new NodeLabel(source), new PortName(port))),
            new FromLink(new PortName(input), PortRef.Named(new NodeLabel(source), new PortName(port))),
        ]);

    /// <summary>一组启动条件，输入名取来源名。</summary>
    private static FromGroup Group(params (string Source, string Port)[] links) =>
        new([.. links.Select(link => new FromLink(
            new PortName(link.Source),
            PortRef.Named(new NodeLabel(link.Source), new PortName(link.Port))))]);

    /// <summary>开始端口名。</summary>
    private static PortName StartPort => new("目标");

    /// <summary>开始端口声明。</summary>
    private static Port StartOutput => new(StartPort, PortTypes.Text);

    /// <summary>由开始端口触发的启动组。</summary>
    private static FromGroup StartRef() =>
        new([new FromLink(StartPort, PortRef.Start(StartPort))]);

    /// <summary>一条名为默认的流程。</summary>
    private static FlowDefinition Flow(NodeSpec root) =>
        new(new FlowName("默认"), null, [StartOutput], root);

    /// <summary>一条名为默认的流程，开始端口按给定条目声明，根容器内一个执行节点取开始的目标端口。</summary>
    private static FlowDefinition StartFlow(IReadOnlyList<Port> ports) =>
        new(new FlowName("默认"), null, ports,
            Container("整体", Exec("干活", new ExecutableSpec())));

    /// <summary>流程内某个节点的预期错误：错误码是节点条目错误，说明是节点作用域文本。</summary>
    private static (string Code, string Description) NodeError(string node, string message) =>
        (FlowErrorCodes.FlowEntry, $"流程 默认 的节点 {node}：{message}");

    /// <summary>根容器 整体 的直接成员的预期错误，节点按树路径展示。</summary>
    private static (string Code, string Description) MemberError(string node, string message) =>
        NodeError($"整体/{node}", message);

    /// <summary>流程整体的预期错误：错误码是流程组合错误，说明是流程作用域文本。</summary>
    private static (string Code, string Description) BodyError(string message) =>
        (FlowErrorCodes.FlowComposition, $"流程 默认：{message}");

    /// <summary>校验流程，取全部错误的错误码与说明。类型规则按引擎内置类型注册表判定。</summary>
    private static IReadOnlyList<(string Code, string Description)> Errors(FlowDefinition flow) =>
        [.. new FlowGraphCompiler(new FlowSemanticsAnalyzer()).Compile(flow).ErrorsOrEmptyList
            .Select(error => (error.Code, error.Description))];
}
