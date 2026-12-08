using Kuroe.Kernel.Execution.Records.Shared;
using Kuroe.Kernel.Execution.Shared.Contract;
using Kuroe.Kernel.Tasks.Records.Shared;
using Kuroe.Kernel.Tasks.Persistence.Serialization.Shared;
using Kuroe.Kernel.Tasks.Shared;
using Kuroe.Flow.TestSupport;
using Xunit;

namespace Kuroe.Kernel.Tasks.Persistence.Serialization.Json.Tests;

/// <summary>JSON 存档编解码的契约实现。</summary>
public sealed class TaskRecordCodecTests : TaskRecordCodecContractTests
{
    protected override ITaskRecordCodec CreateCodec() => TaskRecordCodecs.Codec();

    [Fact(DisplayName = "当前版本是只保存输出状态的 24，前一版按版本不符拒绝")]
    public void The_current_version_is_the_output_state_only_24()
    {
        TaskRecordCodec codec = TaskRecordCodecs.Codec();
        string json = codec.Write(TaskRecordFixture.Create()).ThrowIfError();

        Assert.Equal(24, TaskRecordSerializationVersion.Current);
        Assert.Contains($"\"Version\": {TaskRecordSerializationVersion.Current}", json);
        Assert.Equal(FlowErrorCodes.RecordVersion, codec.Read("""{"Version":23,"Task":{}}""").FirstError.Code);
    }

    [Fact(DisplayName = "写入输出当前版本")]
    public void Write_emits_current_version()
    {
        string json = TaskRecordCodecs.Codec().Write(TaskRecordFixture.Create()).ThrowIfError();

        Assert.Contains($"\"Version\": {TaskRecordSerializationVersion.Current}", json);
    }

    [Fact(DisplayName = "读取拒绝格式错误的 JSON")]
    public void Read_rejects_malformed_json()
    {
        Assert.True(TaskRecordCodecs.Codec().Read("{").IsError);
    }

    [Fact(DisplayName = "读取拒绝未知版本")]
    public void Read_rejects_unknown_version()
    {
        const string future = """{"Version":999,"Task":{}}""";

        Assert.Equal(FlowErrorCodes.RecordVersion, TaskRecordCodecs.Codec().Read(future).FirstError.Code);
    }

    [Fact(DisplayName = "读取接受当前版本")]
    public void Read_accepts_current_version()
    {
        TaskRecordCodec codec = TaskRecordCodecs.Codec();
        string json = codec.Write(TaskRecordFixture.Create()).ThrowIfError();

        Assert.Contains($"\"Version\": {TaskRecordSerializationVersion.Current}", json);
        Assert.False(codec.Read(json).IsError);
    }

    [Fact(DisplayName = "读取在映射字段前拒绝不支持的旧版本")]
    public void Read_rejects_unsupported_old_version_before_mapping_fields()
    {
        const string legacy = """{"Version":1,"Task":{"Nodes":[{"Kind":"Executable","PublishedExecution":1}]}}""";

        Assert.Equal(FlowErrorCodes.RecordVersion, TaskRecordCodecs.Codec().Read(legacy).FirstError.Code);
    }

    [Theory]
    [InlineData(13, Label = "版本十三")]
    [InlineData(14, Label = "版本十四")]
    [InlineData(15, Label = "版本十五")]
    [InlineData(22, Label = "版本二十二")]
    [InlineData(23, Label = "版本二十三")]
    public void Read_rejects_previous_versions(int version)
    {
        string previous = $"{{\"Version\":{version},\"Task\":{{}}}}";

        Assert.Equal(FlowErrorCodes.RecordVersion, TaskRecordCodecs.Codec().Read(previous).FirstError.Code);
    }

    [Fact(DisplayName = "写入输出端口历史且不内联发布")]
    public void Write_emits_port_history_without_inline_publication()
    {
        string json = TaskRecordCodecs.Codec().Write(TaskRecordFixture.Create()).ThrowIfError();

        Assert.Contains("\"Ports\":", json);
        Assert.DoesNotContain("\"Publication\":", json);
    }

    [Fact(DisplayName = "写入为重跑目标保留存档字段名")]
    public void Write_keeps_archive_field_name_for_rerun_targets()
    {
        string json = TaskRecordCodecs.Codec().Write(TaskRecordFixture.Create()).ThrowIfError();

        Assert.Contains("\"ReworkTargets\":", json);
        Assert.DoesNotContain("\"RerunTargets\":", json);
    }

    [Fact(DisplayName = "写入输出保存时间与阻塞字段")]
    public void Write_emits_save_time_and_block_fields()
    {
        string json = TaskRecordCodecs.Codec().Write(TaskRecordFixture.Create()).ThrowIfError();

        Assert.Contains("\"SavedAt\":", json);
        Assert.Contains("\"Block\":", json);
        Assert.Contains("\"Summary\": \"读取失败。\"", json);
    }

    [Fact(DisplayName = "读取接受旧版尝试字段")]
    public void Read_accepts_legacy_attempt_field()
    {
        TaskRecordCodec codec = TaskRecordCodecs.Codec();
        string json = codec.Write(TaskRecordFixture.Create()).ThrowIfError();

        System.Text.Json.Nodes.JsonObject root = System.Text.Json.Nodes.JsonNode.Parse(json)?.AsObject()
            ?? throw new InvalidOperationException("存档不是 JSON 对象。");
        System.Text.Json.Nodes.JsonArray executions = root["Task"]?["Executions"]?.AsArray()
            ?? throw new InvalidOperationException("存档没有执行列表。");
        System.Text.Json.Nodes.JsonObject execution = executions[0]?.AsObject()
            ?? throw new InvalidOperationException("存档没有执行。");
        execution["Attempt"] = 2;

        TaskRecord loaded = codec.Read(root.ToJsonString()).ThrowIfError();

        Assert.Equal(TaskRecordFixture.Create().Executions[0].Id, loaded.Executions[0].Id);
    }

    [Fact(DisplayName = "写入省略旧版尝试字段")]
    public void Write_omits_legacy_attempt_field()
    {
        string json = TaskRecordCodecs.Codec().Write(TaskRecordFixture.Create()).ThrowIfError();

        Assert.DoesNotContain("\"Attempt\"", json);
    }

    [Fact(DisplayName = "写入输出上下文用量")]
    public void Write_emits_context_tokens()
    {
        string json = TaskRecordCodecs.Codec().Write(TaskRecordFixture.Create()).ThrowIfError();

        Assert.Contains("\"ContextTokens\": 90", json);
    }

    [Fact(DisplayName = "写入与读取保留恢复数据")]
    public void Write_and_read_preserve_restore_data()
    {
        TaskRecord record = TaskRecordFixture.Create();
        ExecutionRecord first = record.Executions[0] with
        {
            RestoreData = new ExecutionRestoreRecord("test", """{"payload":true}"""),
            ContinuedFrom = new Execution.Shared.Identity.ExecutionId(6),
        };
        TaskRecord changed = record with { Executions = [first, .. record.Executions.Skip(1)] };
        TaskRecordCodec codec = TaskRecordCodecs.Codec();

        string json = codec.Write(changed).ThrowIfError();
        TaskRecord loaded = codec.Read(json).ThrowIfError();

        Assert.Contains("\"RestoreData\":", json);
        Assert.Equal(first.RestoreData, loaded.Executions[0].RestoreData);
        Assert.Equal(first.ContinuedFrom, loaded.Executions[0].ContinuedFrom);
    }

    [Fact(DisplayName = "写入与读取保留输出状态的两段端口表")]
    public void Write_and_read_preserve_both_output_sections()
    {
        TaskRecord record = TaskRecordFixture.Create();
        Execution.Shared.Ports.ExecutionPortName contractPort = new("结论");
        Execution.Shared.Ports.ExecutionPortName executorPort = new("固定");
        Execution.Shared.Ports.ExecutionOutputValue contractValue = new(contractPort, "内容", false);
        Execution.Shared.Ports.ExecutionOutputValue executorValue = new(executorPort, "执行器内容");
        ExecutionOutputStateRecord outputs = new(
            new Dictionary<Execution.Shared.Ports.ExecutionPortName, Execution.Shared.Ports.ExecutionOutputValue>
            {
                [contractPort] = contractValue,
            },
            new Dictionary<Execution.Shared.Ports.ExecutionPortName, Execution.Shared.Ports.ExecutionOutputValue>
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
    public void Write_and_read_preserve_the_cannot_complete_report()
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
    public void Write_keeps_non_ascii_characters()
    {
        string json = TaskRecordCodecs.Codec().Write(TaskRecordFixture.Create()).ThrowIfError();

        Assert.Contains("计划结果", json);
    }
}
