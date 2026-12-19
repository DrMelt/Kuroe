using ErrorOr;
using Kuroe.Kernel.Control.Contract;
using Kuroe.Maf.Definition;
using Kuroe.Maf.Record.Contract;
using Kuroe.Maf.Persistence;
using Kuroe.Kernel.TaskModel.Record.Contract;
using Kuroe.Kernel.TaskModel.Contract;
using System.Text.Json;
using Xunit;
using Kuroe.Kernel.Execution.Record.Contract;
using Kuroe.Kernel.Execution.Contract.ErrorModel;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.Kernel.Presentation.Contract;
using Kuroe.TestSupport;

namespace Kuroe.Maf.Control.Tests;

/// <summary>MAF 流程的提交与恢复：开始输入校验、默认值补齐与存档往返。</summary>
public sealed class MafFlowSubmissionTests
{
    /// <summary>替身装配工厂给出的失败码，只由本用例组的替身给出。</summary>
    private const string StubInvocationFailure = "Stub.InvocationFailure";

    private const string Member = "成员";
    private const string Target = "目标";

    private static IExecutionRunnerFactory TestRunner { get; } =
        new FakeRunnerFactory(() => new FakeRunner());

    [Theory(DisplayName = "步骤标识拒绝空白文本与含斜杠的文本")]
    [InlineData("", Label = "空文本")]
    [InlineData("  ", Label = "空白文本")]
    [InlineData("成员/目标", Label = "含斜杠")]
    public void StepIdRejectsInvalidText(string value)
    {
        MafNodeId.Create(value).AssertErrorCode(FlowErrorCodes.FlowComposition);
    }

    [Fact(DisplayName = "步骤标识去掉两侧空白")]
    public void StepIdTrimsText()
    {
        Assert.Equal(Member, MafNodeId.Create($" {Member} ").Value.Value);
    }

    [Fact(DisplayName = "步骤标识不能使用开始执行器的保留标识")]
    public void StepIdRejectsTheStartExecutorId()
    {
        MafNodeId.Create(MafFlowDefinition.StartExecutorId).AssertErrorCode(FlowErrorCodes.FlowComposition);
    }

    [Fact(DisplayName = "路径不同的节点标识不会拼接成同一标识")]
    public void NodeIdsFromPathsDoNotCollide()
    {
        MafNodeId left = MafNodeId.FromPath(MafPath.Of("组·成员", "端"));
        MafNodeId right = MafNodeId.FromPath(MafPath.Of("组", "成员·端"));

        Assert.NotEqual(left, right);
    }

    [Fact(DisplayName = "准备要求每个没有默认值的开始端口")]
    public void PrepareRequiresEveryStartPortWithoutDefault()
    {
        ErrorOr<FlowSubmission> prepared = Submit([]);

        prepared.AssertErrorsContain(
            ExpectedError.TaskInput(
                MafFlowDefinition.ModelPort.Value,
                $"开始端口 {MafFlowDefinition.ModelPort} 没有输入。"));
    }

    [Fact(DisplayName = "准备拒绝未知开始端口")]
    public void PrepareRejectsUnknownStartPorts()
    {
        ErrorOr<FlowSubmission> prepared = Submit([
            new StartInput(new PortName("目标"), "做点事"),
            new StartInput(MafFlowDefinition.ModelPort, "test-model"),
            new StartInput(new PortName("其他"), "多余"),
        ]);

        prepared.AssertErrorsContain(
            ExpectedError.TaskInput("其他", "流程没有开始端口 其他。"));
    }

    [Fact(DisplayName = "准备填充声明的默认值")]
    public void PrepareFillsDeclaredDefaults()
    {
        ErrorOr<FlowSubmission> prepared = Submit([
            new StartInput(MafFlowDefinition.ModelPort, "test-model"),
        ]);

        Assert.False(prepared.IsError);
        Assert.Equal("默认目标", prepared.Value.State.Inputs.Text(new PortName("目标")));
    }

    [Fact(DisplayName = "准备要求模型")]
    public void PrepareRequiresAModel()
    {
        ErrorOr<FlowSubmission> prepared = Submit([
            new StartInput(new PortName("目标"), "做点事"),
        ]);

        prepared.AssertErrorsContain(
            ExpectedError.TaskInput(
                MafFlowDefinition.ModelPort.Value,
                $"开始端口 {MafFlowDefinition.ModelPort} 没有输入。"));
    }

    [Fact(DisplayName = "准备用当前模型补入模型开始端口")]
    public void PrepareFillsTheModelFromTheCurrentModel()
    {
        ErrorOr<FlowSubmission> prepared = Submit(
            Definition([Step("唯一")], []),
            [new StartInput(new PortName("目标"), "做点事")],
            () => "current-model");

        Assert.False(prepared.IsError);
        Assert.Equal("current-model", prepared.Value.State.Inputs.Text(MafFlowDefinition.ModelPort));
        Assert.Equal("current-model", prepared.Value.StartTexts.Texts[MafFlowDefinition.ModelPort]);
    }

    [Fact(DisplayName = "模板把模型端口标为宿主给值")]
    public void TemplateMarksTheModelPortAsHostSupplied()
    {
        MafFlowDefinition definition = Definition([Step("唯一")], []);
        FlowTemplateView template = new MafFlowTemplates(new MafFlowCatalog([definition]), hostModel: true)
            .Find(definition.Name).Value;
        FlowStartPortView port = Assert.Single(
            template.StartPorts,
            candidate => candidate.Name == MafFlowDefinition.ModelPort.Value);

        Assert.Equal(FlowStartKind.Host, port.InputKind);
        Assert.Equal("当前模型", port.HostInput);
    }

    [Fact(DisplayName = "模板把固定开始端口标为固定值")]
    public void TemplateMarksAFixedStartPort()
    {
        MafFlowDefinition definition = new(
            new FlowName("测试"),
            [new MafStartPort(new PortName("固定")) { Value = "固定值", RequiresInput = false }],
            [Step("唯一")],
            []);
        FlowTemplateView template = new MafFlowTemplates(new MafFlowCatalog([definition]))
            .Find(definition.Name).Value;

        FlowStartPortView port = Assert.Single(template.StartPorts);

        Assert.Equal(FlowStartKind.Fixed, port.InputKind);
        Assert.Equal("固定值", port.Value);
    }

    [Fact(DisplayName = "记录编解码往返定义与状态")]
    public void RecordCodecRoundTripsDefinitionAndState()
    {
        ErrorOr<FlowSubmission> prepared = Submit([
            new StartInput(new PortName("目标"), "做点事"),
            new StartInput(MafFlowDefinition.ModelPort, "test-model"),
        ]);
        Assert.False(prepared.IsError);

        FlowSubmission submission = prepared.Value;
        MafFlowStateRecord state = new(
            submission.State.Inputs,
            submission.StartTexts,
            "test-model",
            "session",
            "checkpoint",
            "{}",
            ["第二步"],
            [new MafContainerPublicationRecord("容器", 2)]);

        MafFlowRecordCodec codec = new();
        FlowRecordData data = codec.Write(submission.Definition!, state).Value;
        IFlowDefinitionRecord definition = codec.ReadDefinition(data).Value;
        IFlowStateRecord restored = codec.ReadState(data).Value;

        Assert.Equal(MafFlowIdentity.Implementation, Assert.IsType<MafFlowDefinitionRecord>(definition).Implementation);
        MafFlowStateRecord roundTripped = Assert.IsType<MafFlowStateRecord>(restored);
        Assert.Equal("test-model", roundTripped.Model);
        Assert.Equal("session", roundTripped.CheckpointSession);
        Assert.Equal("checkpoint", roundTripped.CheckpointId);
        Assert.Equal(["第二步"], roundTripped.PendingSteps);
        IReadOnlyList<MafContainerPublicationRecord> publications = roundTripped.ContainerPublications ?? [];
        Assert.Equal(2, Assert.Single(publications).Count);
        Assert.Equal("做点事", roundTripped.Inputs.Text(new PortName("目标")));
    }

    [Fact(DisplayName = "定义指纹不一致时拒绝恢复")]
    public void RestoreRejectsAChangedDefinitionFingerprint()
    {
        MafFlowDefinition flow = TestFlow.Definition();
        MafFlowDefinitionRecord definition = new("maf", flow.Name.Value, "旧定义");
        MafFlowStateRecord state = new(
            new StartInputs([]),
            new FlowTexts(new Dictionary<PortName, string>()),
            "test-model",
            null,
            null,
            null,
            []);
        DateTimeOffset now = DateTimeOffset.UnixEpoch;
        TaskRecord record = new(
            new TaskIdentity(new TaskId(1), "标题", now, now),
            now,
            TaskLifecycle.Active,
            Completed: false,
            [],
            new FlowRecord(
                new FlowIdentity(flow.Name, MafFlowKind.Value, MafFlowIdentity.Implementation),
                definition,
                state),
            []);

        ErrorOr<FlowRestore> restored = new MafFlowSubmission(
            new MafFlowCatalog([flow]),
            new UnusedGateway()).Restore(record);

        restored.AssertErrorsContainCode(FlowErrorCodes.RecordFormat);
    }

    [Fact(DisplayName = "恢复的执行器身份与报告取自执行记录")]
    public void RestoreTakesTheExecutorAndTheReportFromTheRecord()
    {
        RecordingGateway gateway = new();
        MafFlowDefinition flow = TestFlow.Definition();
        ExecutionReport report = new(TestFlow.Executor, "maf.test.report.v1", """{"phase":"failed"}""");

        ErrorOr<FlowRestore> restored = Restore(gateway, Record(flow, TestFlow.Executor, report));

        Assert.False(restored.IsError);
        ExecutionSnapshot execution = Assert.Single(restored.Value.Executions).Snapshot();
        Assert.Equal(TestFlow.Executor, execution.Request.Executor);
        Assert.Equal(report, execution.Report);
        Assert.True(execution.Report.IsRecorded);
        Assert.Equal(report, gateway.Plan?.Report);
    }

    [Fact(DisplayName = "恢复保留检查点并把中断步骤列为待执行")]
    public void RestoreKeepsTheCheckpointAndListsTheInterruptedStepAsPending()
    {
        MafFlowDefinition flow = TestFlow.Definition();
        DateTimeOffset now = DateTimeOffset.UnixEpoch;
        ExecutionReport report = new(TestFlow.Executor, "maf.test.report.v1", """{"phase":"running"}""");
        TaskRecord record = new(
            new TaskIdentity(new TaskId(1), "标题", now, now),
            now,
            TaskLifecycle.Active,
            Completed: false,
            [],
            new FlowRecord(
                new FlowIdentity(flow.Name, MafFlowKind.Value, MafFlowIdentity.Implementation),
                new MafFlowDefinitionRecord("maf", flow.Name.Value, flow.Fingerprint),
                new MafFlowStateRecord(
                    TestFlow.Inputs(),
                    new FlowTexts(new Dictionary<PortName, string>()),
                    "test-model",
                    "session",
                    "checkpoint",
                    "{}",
                    [],
                    [])),
            [
                new ExecutionRecord(
                    new ExecutionId(1),
                    flow.Steps[1].ExecutionStepId,
                    TestFlow.Executor,
                    ExecutionState.Running,
                    now,
                    now,
                    null,
                    [],
                    new ExecutionUsageRecord(0, 0, new TokenUsageRecord(null, null, null, null, null), null),
                    [],
                    null,
                    null,
                    report,
                    null),
            ]);

        ErrorOr<FlowRestore> restored = new MafFlowSubmission(
            new MafFlowCatalog([flow]),
            new RecordingGateway()).Restore(record);

        Assert.False(restored.IsError);
        MafFlowState state = Assert.IsType<MafFlowState>(restored.Value.State);
        Assert.Equal("checkpoint", state.Checkpoint?.Id);
        Assert.Contains("第二步", restored.Value.Seed.Steps.Select(step => step.Value));
    }

    [Fact(DisplayName = "恢复拒绝报告身份与执行记录不一致的记录")]
    public void RestoreRejectsAReportWithAnotherExecutor()
    {
        ExecutionReport report = new(new ExecutorIdentity("其他执行器"), "maf.test.report.v1", "{}");

        ErrorOr<FlowRestore> restored = Restore(
            new RecordingGateway(),
            Record(TestFlow.Definition(), TestFlow.Executor, report));

        restored.AssertErrorsContainCode(FlowErrorCodes.RecordFormat);
    }

    [Fact(DisplayName = "恢复拒绝执行器身份与步骤不一致的记录")]
    public void RestoreRejectsARecordWithAnotherExecutor()
    {
        ExecutionReport report = new(new ExecutorIdentity("其他执行器"), "maf.test.report.v1", "{}");

        ErrorOr<FlowRestore> restored = Restore(
            new RecordingGateway(),
            Record(TestFlow.Definition(), new ExecutorIdentity("其他执行器"), report));

        restored.AssertErrorsContainCode(FlowErrorCodes.RecordFormat);
    }

    /// <summary>按给定执行器与报告建立一条只有一个已收口执行的存档。</summary>
    private static TaskRecord Record(MafFlowDefinition flow, ExecutorIdentity executor, ExecutionReport report)
    {
        DateTimeOffset now = DateTimeOffset.UnixEpoch;

        return new TaskRecord(
            new TaskIdentity(new TaskId(1), "标题", now, now),
            now,
            TaskLifecycle.Active,
            Completed: false,
            [],
            new FlowRecord(
                new FlowIdentity(flow.Name, MafFlowKind.Value, MafFlowIdentity.Implementation),
                new MafFlowDefinitionRecord("maf", flow.Name.Value, flow.Fingerprint),
                new MafFlowStateRecord(
                    TestFlow.Inputs(),
                    new FlowTexts(new Dictionary<PortName, string>()),
                    "test-model",
                    null,
                    null,
                    null,
                    [])),
            [
                new ExecutionRecord(
                    new ExecutionId(1),
                    flow.Steps[0].ExecutionStepId,
                    executor,
                    ExecutionState.Failed,
                    now,
                    now,
                    now,
                    [new ExecutionFailure("Test.Failure", "失败。")],
                    new ExecutionUsageRecord(0, 0, new TokenUsageRecord(null, null, null, null, null), null),
                    [],
                    null,
                    null,
                    report,
                    null),
            ]);
    }

    private static ErrorOr<FlowRestore> Restore(RecordingGateway gateway, TaskRecord record) =>
        new MafFlowSubmission(new MafFlowCatalog([TestFlow.Definition()]), gateway).Restore(record);

    [Fact(DisplayName = "记录编解码往返定义指纹")]
    public void RecordCodecRoundTripsTheDefinitionFingerprint()
    {
        MafFlowDefinitionRecord definition = new("maf", "流程", "定义指纹");
        MafFlowStateRecord state = new(
            new StartInputs([]),
            new FlowTexts(new Dictionary<PortName, string>()),
            null,
            null,
            null,
            null,
            []);

        MafFlowRecordCodec codec = new();
        FlowRecordData data = codec.Write(definition, state).Value;
        MafFlowDefinitionRecord restored = Assert.IsType<MafFlowDefinitionRecord>(
            codec.ReadDefinition(data).Value);

        Assert.Equal("定义指纹", restored.Fingerprint);
    }

    [Fact(DisplayName = "新运行初始化清除检查点与容器发布次数")]
    public void ResetForStartClearsCheckpointAndContainerPublications()
    {
        MafFlowDefinition definition = TestFlow.Definition();
        MafFlowState state = new(
            definition,
            new StartInputs([]),
            new FlowTexts(new Dictionary<PortName, string>()),
            "model")
        {
            Checkpoint = new MafWorkflowCheckpoint("session", "id", "{}"),
        };
        state.ContainerPublications[new MafNodeId("容器")] = 3;

        state.ResetForStart();

        Assert.Null(state.Checkpoint);
        Assert.False(state.FreezeCheckpoint);
        Assert.Empty(state.ContainerPublications);
        Assert.Equal(definition.Steps.Count, state.PendingSteps.Count);
    }

    [Fact(DisplayName = "准备拒绝重复步骤标识")]
    public void PrepareRejectsDuplicateStepIds()
    {
        ErrorOr<FlowSubmission> prepared = Submit(
            Definition(
                [
                    Step("重复", Member),
                    Step("重复", Target),
                ],
                []),
            [new StartInput(MafFlowDefinition.ModelPort, "test-model")]);

        prepared.AssertErrorCode(FlowErrorCodes.FlowComposition);
    }

    [Fact(DisplayName = "准备拒绝非法步骤标识")]
    public void PrepareRejectsInvalidStepIds()
    {
        ErrorOr<FlowSubmission> prepared = Submit(
            Definition(
                [Step("成员/目标")],
                []),
            [new StartInput(MafFlowDefinition.ModelPort, "test-model")]);

        prepared.AssertErrorCode(FlowErrorCodes.FlowComposition);
    }

    [Fact(DisplayName = "准备拒绝目标工厂错误")]
    public void PrepareRejectsTargetFactoryErrors()
    {
        MafStep step = new(
            new MafNodeId("步骤"),
            "步骤",
            [new PortName("输出")],
            new FailingInvocationFactory(),
            MafUpstreamInputs.Instance);
        ErrorOr<FlowSubmission> prepared = Submit(
            Definition([step], []),
            [new StartInput(MafFlowDefinition.ModelPort, "test-model")]);

        prepared.AssertErrorCode(StubInvocationFailure);
    }

    [Fact(DisplayName = "准备拒绝目标标识不匹配")]
    public void PrepareRejectsTargetIdMismatch()
    {
        MafStep step = new(
            new MafNodeId("步骤"),
            "步骤",
            [new PortName("输出")],
            new MismatchedInvocationFactory(),
            MafUpstreamInputs.Instance);
        ErrorOr<FlowSubmission> prepared = Submit(
            Definition([step], []),
            [new StartInput(MafFlowDefinition.ModelPort, "test-model")]);

        prepared.AssertErrorsContainCode(FlowErrorCodes.FlowComposition);
    }

    [Fact(DisplayName = "准备拒绝连接缺失步骤")]
    public void PrepareRejectsConnectionsToMissingSteps()
    {
        ErrorOr<FlowSubmission> prepared = Submit(
            Definition(
                [Step("唯一")],
                [Edge("唯一", "不存在")]),
            [new StartInput(MafFlowDefinition.ModelPort, "test-model")]);

        prepared.AssertErrorCode(FlowErrorCodes.FlowComposition);
    }

    [Fact(DisplayName = "准备接受多个上游")]
    public void PrepareAcceptsMultipleUpstreams()
    {
        ErrorOr<FlowSubmission> prepared = Submit(
            Definition(
                [
                    Step("左"),
                    Step("右"),
                    Step("汇合"),
                ],
                [Edge("左", "汇合"), Edge("右", "汇合")]),
            [new StartInput(MafFlowDefinition.ModelPort, "test-model")]);

        Assert.False(prepared.IsError);
    }

    [Fact(DisplayName = "准备拒绝没有模型端口的定义")]
    public void PrepareRejectsDefinitionsWithoutAModelPort()
    {
        ErrorOr<FlowSubmission> prepared = Submit(
            new MafFlowDefinition(
                new FlowName("测试"),
                [new MafStartPort(new PortName("目标"), "默认目标")],
                [Step("唯一")],
                []),
            [new StartInput(new PortName("目标"), "做点事")]);

        prepared.AssertErrorCode(FlowErrorCodes.FlowComposition);
    }

    [Fact(DisplayName = "无模型步骤的流程不要求模型")]
    public void PrepareAllowsAFlowWithoutModel()
    {
        MafStep step = new(
            new MafNodeId("唯一"),
            "唯一",
            [new PortName("输出")],
            Invocation(),
            MafUpstreamInputs.Instance);
        MafFlowDefinition definition = new(
            new FlowName("测试"),
            [new MafStartPort(new PortName("目标"), "默认目标")],
            [step],
            []);

        ErrorOr<FlowSubmission> prepared = Submit(definition, []);

        Assert.False(prepared.IsError);
    }

    [Fact(DisplayName = "不承载内容的开始端口不要求提交")]
    public void PrepareDoesNotRequireAnAutomaticStartPort()
    {
        MafStep step = new(
            new MafNodeId("唯一"),
            "唯一",
            [new PortName("输出")],
            Invocation(),
            MafUpstreamInputs.Instance);
        MafFlowDefinition definition = new(
            new FlowName("测试"),
            [new MafStartPort(new PortName("放行")) { RequiresInput = false }],
            [step],
            []);

        ErrorOr<FlowSubmission> prepared = Submit(definition, []);

        Assert.False(prepared.IsError);
    }

    [Fact(DisplayName = "固定开始端口拒绝提交输入")]
    public void PrepareRejectsInputForAFixedStartPort()
    {
        MafFlowDefinition definition = new(
            new FlowName("测试"),
            [
                new MafStartPort(new PortName("固定")) { Value = "固定值", RequiresInput = false },
                new MafStartPort(MafFlowDefinition.ModelPort),
            ],
            [Step("唯一")],
            []);

        ErrorOr<FlowSubmission> prepared = Submit(definition,
        [
            new StartInput(new PortName("固定"), "用户值"),
            new StartInput(MafFlowDefinition.ModelPort, "test-model"),
        ]);

        prepared.AssertErrorsContain(
            ExpectedError.TaskInput("固定", "开始端口 固定 是固定值，不接受提交输入。"));
    }

    [Fact(DisplayName = "不承载内容的开始端口拒绝提交输入")]
    public void PrepareRejectsInputForANonContentStartPort()
    {
        MafFlowDefinition definition = new(
            new FlowName("测试"),
            [
                new MafStartPort(new PortName("放行")) { RequiresInput = false },
                new MafStartPort(MafFlowDefinition.ModelPort),
            ],
            [Step("唯一")],
            []);

        ErrorOr<FlowSubmission> prepared = Submit(definition,
        [
            new StartInput(new PortName("放行"), "用户值"),
            new StartInput(MafFlowDefinition.ModelPort, "test-model"),
        ]);

        prepared.AssertErrorsContain(
            ExpectedError.TaskInput("放行", "开始端口 放行 不承载内容，不接受提交输入。"));
    }

    [Fact(DisplayName = "准备拒绝从入口不可达的步骤")]
    public void PrepareRejectsStepsUnreachableFromTheEntry()
    {
        ErrorOr<FlowSubmission> prepared = Submit(
            Definition(
                [
                    Step("入口"),
                    Step(Member),
                    Step(Target),
                ],
                [Edge(Member, Target), Edge(Target, Member)]),
            [new StartInput(MafFlowDefinition.ModelPort, "test-model")]);

        prepared.AssertErrorsContainCode(FlowErrorCodes.FlowComposition);
    }

    [Fact(DisplayName = "记录编解码拒绝非法分段")]
    public void RecordCodecRejectsInvalidSegments()
    {
        MafFlowRecordCodec codec = new();
        using JsonDocument document = JsonDocument.Parse("{}");
        FlowRecordData empty = new(document.RootElement, document.RootElement);

        codec.ReadDefinition(empty).AssertErrorCode(FlowErrorCodes.RecordFormat);
        codec.ReadState(empty).AssertErrorCode(FlowErrorCodes.RecordFormat);
    }

    [Fact(DisplayName = "记录编解码只处理 Maf 流程种类")]
    public void RecordCodecHandlesOnlyMafFlowKind()
    {
        MafFlowRecordCodec codec = new();

        Assert.True(codec.Claims(new FlowIdentity(new FlowName("测试"), MafFlowKind.Value, MafFlowIdentity.Implementation)));
        Assert.False(codec.Claims(new FlowIdentity(new FlowName("测试"), "graph", "graph")));
    }

    private static ErrorOr<FlowSubmission> Submit(StartInput[] values) => Submit(Definition(), values);

    private static ErrorOr<FlowSubmission> Submit(
        MafFlowDefinition definition,
        StartInput[] values,
        Func<string?>? currentModel = null) =>
        new MafFlowSubmission(new MafFlowCatalog([definition]), new UnusedGateway(), currentModel)
            .Prepare(new TaskId(1), definition.Name, new StartInputs(values), "标题");

    private static MafFlowDefinition Definition(
        IReadOnlyList<MafStep> steps,
        IReadOnlyList<MafEdge> edges) => new(
        new FlowName("测试"),
        [
            new MafStartPort(new PortName("目标"), "默认目标"),
            new MafStartPort(MafFlowDefinition.ModelPort),
        ],
        steps,
        edges);

    private static MafFlowDefinition Definition() => Definition(
        [
            Step("第一步"),
            Step("第二步"),
        ],
        [Edge("第一步", "第二步")]);

    private static MafStep Step(string id, string? label = null) =>
        new(new MafNodeId(id), label ?? id, [new PortName("输出")], Invocation(), MafUpstreamInputs.Instance)
        {
            ModelPort = MafFlowDefinition.ModelPort,
        };

    private static MafEdge Edge(string from, string to) =>
        new(new MafNodeId(from), new MafNodeId(to));

    private static MafStepInvocationFactory Invocation() =>
        new(TestFlow.Executor, TestRunner, _ => EmptyExecutionParameters.Instance);

    private sealed class FailingInvocationFactory : IMafStepInvocationFactory
    {
        public ExecutorIdentity Executor => TestFlow.Executor;

        public ErrorOr<ExecutionInvocation> Create(MafNodeId nodeId, string model, ExecutionParameterContext context) =>
            Error.Validation(StubInvocationFailure, "没有执行装配。");
    }

    private sealed class MismatchedInvocationFactory : IMafStepInvocationFactory
    {
        public ExecutorIdentity Executor => TestFlow.Executor;

        public ErrorOr<ExecutionInvocation> Create(MafNodeId nodeId, string model, ExecutionParameterContext context) =>
            new ExecutionInvocation(
                new ExecutionStepId("其他"),
                Executor,
                TestRunner,
                EmptyExecutionParameters.Instance);
    }
}