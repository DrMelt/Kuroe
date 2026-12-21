using Kuroe.Kernel.Execution.Record.Contract;
using Kuroe.Kernel.Execution.Contract;
using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Record;
using Kuroe.Kernel.TaskModel.Record.Contract;
using Kuroe.Kernel.TaskModel.Persistence.Serialization.Contract;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.Flow.TestSupport;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Kernel.TaskModel.Persistence.Serialization.Json.Tests;

/// <summary>JSON 存档编解码的契约实现。</summary>
public sealed class TaskRecordCodecTests : TaskRecordCodecContractTests
{
    protected override ITaskRecordCodec CreateCodec() => TaskRecordCodecs.Codec();

    [Fact(DisplayName = "当前版本是执行数据统一的 30，前一版按版本不符拒绝")]
    public void TheCurrentVersionIs30AndThePreviousVersionIsRejected()
    {
        TaskRecordCodec codec = TaskRecordCodecs.Codec();
        string json = codec.Write(TaskRecordFixture.Create()).ThrowIfError();

        Assert.Equal(30, TaskRecordSerializationVersion.Current);
        Assert.Contains($"\"Version\": {TaskRecordSerializationVersion.Current}", json);
        Assert.Equal(FlowErrorCodes.RecordVersion, codec.Read("""{"Version":29,"Task":{}}""").FirstError.Code);
    }

    [Fact(DisplayName = "写入输出当前版本")]
    public void WriteEmitsCurrentVersion()
    {
        string json = TaskRecordCodecs.Codec().Write(TaskRecordFixture.Create()).ThrowIfError();

        Assert.Contains($"\"Version\": {TaskRecordSerializationVersion.Current}", json);
    }

    [Fact(DisplayName = "读取拒绝格式错误的 JSON")]
    public void ReadRejectsMalformedJson()
    {
        TaskRecordCodecs.Codec().Read("{").AssertErrorCode(FlowErrorCodes.RecordFormat);
    }

    [Fact(DisplayName = "读取拒绝未知版本")]
    public void ReadRejectsUnknownVersion()
    {
        const string future = """{"Version":999,"Task":{}}""";

        Assert.Equal(FlowErrorCodes.RecordVersion, TaskRecordCodecs.Codec().Read(future).FirstError.Code);
    }

    [Fact(DisplayName = "读取接受当前版本")]
    public void ReadAcceptsCurrentVersion()
    {
        TaskRecordCodec codec = TaskRecordCodecs.Codec();
        string json = codec.Write(TaskRecordFixture.Create()).ThrowIfError();

        Assert.Contains($"\"Version\": {TaskRecordSerializationVersion.Current}", json);
        Assert.False(codec.Read(json).IsError);
    }

    [Fact(DisplayName = "读取在映射字段前拒绝不支持的旧版本")]
    public void ReadRejectsUnsupportedOldVersionBeforeMappingFields()
    {
        const string legacy = """{"Version":1,"Task":{"Nodes":[{"Kind":"Executable","PublishedExecution":1}]}}""";

        Assert.Equal(FlowErrorCodes.RecordVersion, TaskRecordCodecs.Codec().Read(legacy).FirstError.Code);
    }

    [Theory(DisplayName = "读取拒绝旧版本存档")]
    [InlineData(13, Label = "版本十三")]
    [InlineData(14, Label = "版本十四")]
    [InlineData(15, Label = "版本十五")]
    [InlineData(22, Label = "版本二十二")]
    [InlineData(23, Label = "版本二十三")]
    [InlineData(27, Label = "版本二十七")]
    [InlineData(28, Label = "版本二十八")]
    [InlineData(29, Label = "版本二十九")]
    public void ReadRejectsPreviousVersions(int version)
    {
        string previous = $"{{\"Version\":{version},\"Task\":{{}}}}";

        Assert.Equal(FlowErrorCodes.RecordVersion, TaskRecordCodecs.Codec().Read(previous).FirstError.Code);
    }

    [Fact(DisplayName = "写入输出端口历史且不内联发布")]
    public void WriteEmitsPortHistoryWithoutInlinePublication()
    {
        string json = TaskRecordCodecs.Codec().Write(TaskRecordFixture.Create()).ThrowIfError();

        Assert.Contains("\"Ports\":", json);
        Assert.DoesNotContain("\"Publication\":", json);
    }

    [Fact(DisplayName = "写入不含重新执行字段")]
    public void WriteOmitsRerunFields()
    {
        string json = TaskRecordCodecs.Codec().Write(TaskRecordFixture.Create()).ThrowIfError();

        Assert.DoesNotContain("\"ReworkTargets\":", json);
        Assert.DoesNotContain("\"RerunTargets\":", json);
    }

    [Fact(DisplayName = "写入输出保存时间与阻塞字段")]
    public void WriteEmitsSaveTimeAndBlockFields()
    {
        string json = TaskRecordCodecs.Codec().Write(TaskRecordFixture.Create()).ThrowIfError();

        Assert.Contains("\"SavedAt\":", json);
        Assert.Contains("\"Block\":", json);
        Assert.Contains("\"Summary\": \"读取失败。\"", json);
        Assert.Contains("\"Code\": \"Test.Failure\"", json);
        Assert.Contains("\"Message\": \"读取失败。\"", json);
    }

    [Fact(DisplayName = "写入与读取保留执行器身份与报告")]
    public void WriteAndReadPreserveTheExecutorAndTheReport()
    {
        TaskRecordCodec codec = TaskRecordCodecs.Codec();
        string json = codec.Write(TaskRecordFixture.Create()).ThrowIfError();

        TaskRecord loaded = codec.Read(json).ThrowIfError();
        ExecutionRecord original = TaskRecordFixture.Create().Executions[0];
        ExecutionRecord restored = loaded.Executions[0];

        Assert.Contains("\"Executor\":", json);
        Assert.Contains("\"Data\":", json);
        Assert.Contains("\"Report\":", json);
        Assert.Equal(original.Executor, restored.Executor);
        Assert.Equal(original.Data.Report, restored.Data.Report);
        Assert.True(restored.Data.IsReportRecorded);
    }

    [Fact(DisplayName = "写入与读取保留执行记录条目")]
    public void WriteAndReadPreserveExecutionRecordEntries()
    {
        TaskRecordCodec codec = TaskRecordCodecs.Codec();
        TaskRecord original = TaskRecordFixture.Create();
        ExecutionId execution = original.Executions[0].Id;
        TaskRecord record = original with
        {
            RecordEntries =
            [
                .. original.RecordEntries,
                new ProcessRecordEntry(DateTimeOffset.UnixEpoch, ProcessRecordLevel.Information, "工具", "调用", execution),
            ],
        };

        TaskRecord loaded = codec.Read(codec.Write(record).ThrowIfError()).ThrowIfError();

        ProcessRecordEntry entry = Assert.Single(loaded.RecordEntries, item => item.Execution == execution);
        Assert.Equal("工具", entry.Label);
        Assert.Equal("调用", entry.Text);
    }

    [Fact(DisplayName = "读取保留未记录报告")]
    public void ReadKeepsTheNotRecordedReport()
    {
        TaskRecordCodec codec = TaskRecordCodecs.Codec();
        TaskRecord loaded = codec.Read(codec.Write(TaskRecordFixture.Create()).ThrowIfError()).ThrowIfError();

        Assert.False(loaded.Executions[2].Data.IsReportRecorded);
        Assert.Equal(TaskRecordFixture.Create().Executions[2].Data, loaded.Executions[2].Data);
    }

    [Fact(DisplayName = "读取拒绝缺少执行器身份")]
    public void ReadRejectsAMissingExecutor() =>
        AssertRejected((execution, _) => execution.Remove("Executor"));

    [Fact(DisplayName = "读取拒绝缺少执行数据")]
    public void ReadRejectsAMissingData() =>
        AssertRejected((execution, _) => execution.Remove("Data"));

    [Fact(DisplayName = "读取拒绝缺少执行器报告")]
    public void ReadRejectsAMissingReport() =>
        AssertRejected((_, data) => data.Remove("Report"));

    [Fact(DisplayName = "读取拒绝缺少报告格式")]
    public void ReadRejectsAReportWithoutAFormat() =>
        AssertRejected((_, data) => data["Report"]!.AsObject().Remove("Format"));

    [Fact(DisplayName = "读取拒绝缺少报告负载")]
    public void ReadRejectsAReportWithoutAPayload() =>
        AssertRejected((_, data) => data["Report"]!.AsObject().Remove("Payload"));

    [Fact(DisplayName = "读取拒绝旧版尝试字段")]
    public void ReadRejectsTheLegacyAttemptField() =>
        AssertRejected((execution, _) => execution["Attempt"] = 2);

    [Fact(DisplayName = "写入省略旧版尝试字段")]
    public void WriteOmitsLegacyAttemptField()
    {
        string json = TaskRecordCodecs.Codec().Write(TaskRecordFixture.Create()).ThrowIfError();

        Assert.DoesNotContain("\"Attempt\"", json);
    }

    /// <summary>改写存档里第一条执行与其报告后读取，断言按格式错误拒绝。</summary>
    private static void AssertRejected(
        Action<System.Text.Json.Nodes.JsonObject, System.Text.Json.Nodes.JsonObject> change)
    {
        System.Text.Json.Nodes.JsonObject root = System.Text.Json.Nodes.JsonNode
            .Parse(TaskRecordCodecs.Codec().Write(TaskRecordFixture.Create()).ThrowIfError())
            ?.AsObject()
            ?? throw new InvalidOperationException("存档不是 JSON 对象。");
        System.Text.Json.Nodes.JsonArray executions = root["Task"]?["Executions"]?.AsArray()
            ?? throw new InvalidOperationException("存档没有执行列表。");
        System.Text.Json.Nodes.JsonObject execution = executions[0]?.AsObject()
            ?? throw new InvalidOperationException("存档没有执行。");
        System.Text.Json.Nodes.JsonObject data = execution["Data"]?.AsObject()
            ?? throw new InvalidOperationException("存档执行没有执行数据。");

        change(execution, data);

        Assert.Equal(
            FlowErrorCodes.RecordFormat,
            TaskRecordCodecs.Codec().Read(root.ToJsonString()).FirstError.Code);
    }

    [Fact(DisplayName = "写入输出执行器自定义数据")]
    public void WriteEmitsExecutionCustomData()
    {
        string json = TaskRecordCodecs.Codec().Write(TaskRecordFixture.Create()).ThrowIfError();

        Assert.Contains("\"Data\":", json);
        Assert.Contains("\"Custom\":", json);
        Assert.Contains("\"Format\": \"test.data.v1\"", json);
    }

    [Fact(DisplayName = "写入与读取保留恢复数据")]
    public void WriteAndReadPreserveRestoreData()
    {
        TaskRecord record = TaskRecordFixture.Create();
        ExecutionRecord first = record.Executions[0] with
        {
            Data = record.Executions[0].Data with { Restore = new ExecutionPayload("test", """{"payload":true}""") },
            ContinuedFrom = new ExecutionId(6),
        };
        TaskRecord changed = record with { Executions = [first, .. record.Executions.Skip(1)] };
        TaskRecordCodec codec = TaskRecordCodecs.Codec();

        string json = codec.Write(changed).ThrowIfError();
        TaskRecord loaded = codec.Read(json).ThrowIfError();

        Assert.Contains("\"Restore\":", json);
        Assert.Equal(first.Data.Restore, loaded.Executions[0].Data.Restore);
        Assert.Equal(first.ContinuedFrom, loaded.Executions[0].ContinuedFrom);
    }

    [Fact(DisplayName = "写入与读取保留输出状态的两段端口表")]
    public void WriteAndReadPreserveBothOutputSections()
    {
        TaskRecord record = TaskRecordFixture.Create();
        Execution.Contract.PortContract.ExecutionPortName contractPort = new("结论");
        Execution.Contract.PortContract.ExecutionPortName executorPort = new("固定");
        Execution.Contract.PortContract.ExecutionOutputValue contractValue = new(contractPort, "内容", false);
        Execution.Contract.PortContract.ExecutionOutputValue executorValue = new(executorPort, "执行器内容");
        ExecutionOutputStateRecord outputs = new(
            new Dictionary<Execution.Contract.PortContract.ExecutionPortName, Execution.Contract.PortContract.ExecutionOutputValue>
            {
                [contractPort] = contractValue,
            },
            new Dictionary<Execution.Contract.PortContract.ExecutionPortName, Execution.Contract.PortContract.ExecutionOutputValue>
            {
                [executorPort] = executorValue,
            });
        ExecutionRecord first = record.Executions[0] with { Outputs = outputs };
        TaskRecord changed = record with { Executions = [first, .. record.Executions.Skip(1)] };
        TaskRecordCodec codec = TaskRecordCodecs.Codec();

        string json = codec.Write(changed).ThrowIfError();
        TaskRecord loaded = codec.Read(json).ThrowIfError();
        ExecutionOutputStateRecord? restored = loaded.Executions[0].Outputs;

        Assert.Contains("\"Outputs\":", json);
        Assert.Contains("\"ContractOutputs\":", json);
        Assert.Contains("\"ExecutorOutputs\":", json);
        Assert.NotNull(restored);
        Assert.Equal(
            contractValue,
            Assert.Single(restored.ContractOutputs ?? throw new InvalidOperationException("契约段没有产出。")).Value);
        Assert.Equal(
            executorValue,
            Assert.Single(restored.ExecutorOutputs ?? throw new InvalidOperationException("执行器段没有产出。")).Value);
    }

    [Fact(DisplayName = "写入与读取保留无法完成上报")]
    public void WriteAndReadPreserveTheCannotCompleteReport()
    {
        TaskRecord record = TaskRecordFixture.Create();
        ExecutionRecord first = record.Executions[0] with
        {
            Outputs = new ExecutionOutputStateRecord(CannotComplete: new CannotCompleteReport("缺少资料")),
        };
        TaskRecord changed = record with { Executions = [first, .. record.Executions.Skip(1)] };
        TaskRecordCodec codec = TaskRecordCodecs.Codec();

        string json = codec.Write(changed).ThrowIfError();
        TaskRecord loaded = codec.Read(json).ThrowIfError();
        ExecutionOutputStateRecord outputs = loaded.Executions[0].Outputs
            ?? throw new InvalidOperationException("记录没有输出状态。");

        Assert.Contains("\"CannotComplete\":", json);
        Assert.Contains("\"Reason\": \"缺少资料\"", json);
        Assert.Equal("缺少资料", outputs.CannotComplete?.Reason);
        Assert.Null(outputs.ContractOutputs);
        Assert.Null(outputs.ExecutorOutputs);
    }

    [Fact(DisplayName = "写入保留非 ASCII 字符")]
    public void WriteKeepsNonAsciiCharacters()
    {
        string json = TaskRecordCodecs.Codec().Write(TaskRecordFixture.Create()).ThrowIfError();

        Assert.Contains("计划结果", json);
    }

    [Fact(DisplayName = "写入保留报告与恢复负载中的非 ASCII 字符")]
    public void WriteKeepsNonAsciiCharactersInPayloads()
    {
        TaskRecord record = TaskRecordFixture.Create();
        ExecutionRecord first = record.Executions[0] with
        {
            Data = record.Executions[0].Data with
            {
                Report = new ExecutionPayload("test.report.v1", "{\"detail\":\"计划结果\"}"),
                Restore = new ExecutionPayload("test", "{\"text\":\"计划结果\"}"),
            },
        };
        TaskRecord changed = record with { Executions = [first, .. record.Executions.Skip(1)] };

        string json = TaskRecordCodecs.Codec().Write(changed).ThrowIfError();

        Assert.Contains("计划结果", json);
        Assert.DoesNotContain("\\u", json);
    }
}
