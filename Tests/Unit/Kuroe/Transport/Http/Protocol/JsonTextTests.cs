using System.Text.Json;
using ErrorOr;
using Kuroe.Application.Model;
using Xunit;

namespace Kuroe.Transport.Http.Protocol.Tests;

/// <summary>JSON 文本写出：只做传输形状，补全视图字段、报告取值判别与流式事件。</summary>
public sealed class JsonTextTests
{
    [Fact(DisplayName = "摘要没有模型时写出 null")]
    public void SummaryWritesANullModel()
    {
        using JsonDocument document = JsonDocument.Parse(TransportJson.Summary(new StartupSummary(null, 1, 2, 3, 4)));

        Assert.Equal(JsonValueKind.Null, document.RootElement.GetProperty("model").ValueKind);
        Assert.Equal(1, document.RootElement.GetProperty("providers").GetInt32());
    }

    [Fact(DisplayName = "报告取值带判别类型并保留 token 明细")]
    public void ReportValuesCarryTheirTypeAndTokenDetails()
    {
        ExecutionSnapshot execution = Snapshot() with
        {
            Report = ExecutionReportView.Of(new ExecutionReportData(
                new ExecutorIdentity("console.test.executor"),
                ExecutionReportKinds.Llm,
                ExecutionReportPhase.Succeeded,
                [
                    new ExecutionReportField(
                        ExecutionReportFields.Tokens,
                        new ExecutionReportValue.Tokens(10, 2, 12, 4, 1)),
                    new ExecutionReportField(
                        ExecutionReportFields.Model,
                        new ExecutionReportValue.Text("示例模型")),
                ],
                null)),
        };

        using JsonDocument document = JsonDocument.Parse(TransportJson.ExecutionList([execution]));
        JsonElement report = document.RootElement[0].GetProperty("report");
        JsonElement fields = report.GetProperty("fields");
        JsonElement tokens = fields[0];
        Assert.Equal("tokens", tokens.GetProperty("type").GetString());
        Assert.Equal(4, tokens.GetProperty("cachedInput").GetInt64());
        Assert.Equal(1, tokens.GetProperty("reasoning").GetInt64());
        JsonElement model = fields[1];
        Assert.Equal("text", model.GetProperty("type").GetString());
        Assert.Equal("示例模型", model.GetProperty("text").GetString());
    }

    [Fact(DisplayName = "任务与执行视图写出输入、输出、用量与过程记录")]
    public void TasksAndExecutionsWriteInputsOutputsUsageAndRecords()
    {
        ExecutionSnapshot execution = Snapshot() with
        {
            Outputs = new ExecutionOutputState(
                ExecutionOutputCache.Empty.WriteTo(
                    ExecutionOutputOrigin.Contract,
                    [new ExecutionOutputValue(new PortName("结论"), "完成")
                    {
                        Parts = [new ExecutionValuePart("第一段", "上游甲")],
                    }])),
            Usage = new ExecutionUsage(2, 1, new TokenUsage(10, 5, 15, 3, 2)) { ContextTokens = 7 },
        };
        TaskSnapshot task = new(
            new TaskId(1),
            "示例任务",
            new StartInputs([new StartInput(new PortName("目标"), "做点事")]),
            new FlowView("默认", "graph", null, [], [], [], new FlowImplementation("graph")),
            TaskState.Running,
            1,
            [new ProcessRecordEntry(Snapshot().CreatedAt, ProcessRecordLevel.Information, "信息", "过程", new ExecutionId(7))],
            Snapshot().CreatedAt,
            Snapshot().CreatedAt)
        {
            Pending = [new PendingStepView("节点甲", PendingStepKind.Input, "要什么")],
            Executions = [execution],
            StartTexts = new FlowTexts(new Dictionary<PortName, string> { [new PortName("目标")] = "做点事" }),
        };

        using JsonDocument document = JsonDocument.Parse(TransportJson.Task(task));
        JsonElement root = document.RootElement;
        Assert.Equal("目标", root.GetProperty("inputs")[0].GetProperty("port").GetString());
        Assert.Equal("做点事", root.GetProperty("startTexts").GetProperty("目标").GetString());
        Assert.Equal("节点甲", root.GetProperty("pendingSteps")[0].GetProperty("path").GetString());
        Assert.Equal("过程", root.GetProperty("records")[0].GetProperty("text").GetString());
        JsonElement written = root.GetProperty("executions")[0];
        Assert.Equal(3, written.GetProperty("tokens").GetProperty("cachedInput").GetInt64());
        Assert.Equal("第一段", written.GetProperty("outputs").GetProperty("contract")[0].GetProperty("parts")[0].GetProperty("text").GetString());
        Assert.Equal("完成", written.GetProperty("outputs").GetProperty("contract")[0].GetProperty("text").GetString());
    }

    [Fact(DisplayName = "任务列表写出概要字段且不含执行与过程记录")]
    public void TaskListWritesSummaryFieldsOnly()
    {
        TaskSummary summary = new(
            new TaskId(1),
            "示例任务",
            "默认",
            TaskState.Blocked,
            2,
            3,
            5,
            1,
            new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 1, 1, 1, 0, 0, TimeSpan.Zero));

        using JsonDocument document = JsonDocument.Parse(TransportJson.TaskList([summary]));
        JsonElement task = document.RootElement[0];
        Assert.Equal(new TaskId(1).Value, task.GetProperty("id").GetString());
        Assert.Equal("示例任务", task.GetProperty("title").GetString());
        Assert.Equal("默认", task.GetProperty("flow").GetString());
        Assert.Equal("Blocked", task.GetProperty("state").GetString());
        Assert.Equal(2, task.GetProperty("liveExecutions").GetInt32());
        Assert.Equal(3, task.GetProperty("progress").GetInt32());
        Assert.Equal(5, task.GetProperty("totalSteps").GetInt32());
        Assert.Equal(1, task.GetProperty("pending").GetInt32());
        Assert.Equal(summary.CreatedAt, task.GetProperty("createdAt").GetDateTimeOffset());
        Assert.Equal(summary.LastActivityAt, task.GetProperty("lastActivityAt").GetDateTimeOffset());
        Assert.False(task.TryGetProperty("executions", out _));
        Assert.False(task.TryGetProperty("records", out _));
    }

    [Fact(DisplayName = "会话模式、注销、导出与导入写出各自字段")]
    public void CatalogAndSessionResultsWriteTheirFields()
    {
        using JsonDocument modes = JsonDocument.Parse(
            TransportJson.SessionModes([new SessionModeView("read", "只读")]));
        Assert.Equal("read", modes.RootElement[0].GetProperty("key").GetString());

        using JsonDocument session = JsonDocument.Parse(
            TransportJson.Session(new SessionView(
                new TaskId(1),
                "会话",
                "模型",
                "zh-CN",
                "read",
                "只读",
                "file/read\nKuroeInfo",
                TaskState.Running,
                false,
                1,
                DateTimeOffset.UnixEpoch,
                DateTimeOffset.UnixEpoch)));
        Assert.Equal("file/read\nKuroeInfo", session.RootElement.GetProperty("tools").GetString());

        using JsonDocument prefixes = JsonDocument.Parse(TransportJson.ToolPrefixes(["mcp/files", "mcp/remote"]));
        Assert.Equal("mcp/files", prefixes.RootElement[0].GetString());
        Assert.Equal("mcp/remote", prefixes.RootElement[1].GetString());

        using JsonDocument removal = JsonDocument.Parse(
            TransportJson.Removal(new ModelRemovalView(
                new ChangeEffectView(true, false, true),
                [Error.Failure("Settings.Write", "失败。")])));
        Assert.True(removal.RootElement.GetProperty("requiresRestart").GetBoolean());
        Assert.Equal("Settings.Write", removal.RootElement.GetProperty("failures")[0].GetProperty("code").GetString());

        using JsonDocument exported = JsonDocument.Parse(TransportJson.Exported("目录.json"));
        Assert.Equal("目录.json", exported.RootElement.GetProperty("path").GetString());

        using JsonDocument imported = JsonDocument.Parse(
            TransportJson.CatalogImported(new CatalogImportView("来源.json", ["说明"], ["提供商"])));
        Assert.Equal("来源.json", imported.RootElement.GetProperty("source").GetString());
        Assert.Equal("说明", imported.RootElement.GetProperty("notes")[0].GetString());
        Assert.Equal("提供商", imported.RootElement.GetProperty("placeholderProviders")[0].GetString());
    }

    [Fact(DisplayName = "流程模板写出种类、步骤、分组与属性")]
    public void FlowTemplateWritesKindStepsGroupsAndAttributes()
    {
        FlowTemplateView template = new(
            "默认",
            "示例流程",
            [new FlowStartPortView("目标", "Text", null, null, null, FlowStartKind.Content, null)],
            [
                new FlowStepView(
                    "节点甲",
                    "节点甲",
                    "Llm",
                    FlowItemState.Pending,
                    [],
                    [],
                    [],
                    FlowStepView.DefaultMaxExecutions,
                    new ExecutorIdentity("test.executor")) { Model = "示例模型" },
            ],
            [new FlowGroupView("整体", "整体", ["节点甲"])],
            new FlowImplementation("graph"))
        {
            Kind = "graph",
            Engine = "图流程",
            Attributes = [new FlowAttributeView("version", "1")],
        };

        using JsonDocument document = JsonDocument.Parse(TransportJson.Flows([template]));
        JsonElement flow = document.RootElement[0];
        Assert.Equal("graph", flow.GetProperty("kind").GetString());
        Assert.Equal("图流程", flow.GetProperty("engine").GetString());
        Assert.Equal("示例模型", flow.GetProperty("steps")[0].GetProperty("model").GetString());
        Assert.Equal("整体", flow.GetProperty("groups")[0].GetProperty("path").GetString());
        Assert.Equal("1", flow.GetProperty("attributes")[0].GetProperty("value").GetString());
    }

    [Fact(DisplayName = "设置写出用户层文件、各节与可写标记")]
    public void SettingsWritesSectionsAndEditable()
    {
        SettingSectionView section = new(
            "Runtime",
            [new SettingEntryView("Runtime:Model", "模型", "示例", true, "模型名")]);

        using JsonDocument document = JsonDocument.Parse(
            TransportJson.Settings("用户层.json", [section], path => path != "Runtime:Model"));
        Assert.Equal("用户层.json", document.RootElement.GetProperty("userLayerFile").GetString());
        JsonElement entry = document.RootElement.GetProperty("sections")[0].GetProperty("entries")[0];
        Assert.True(entry.GetProperty("fromUserLayer").GetBoolean());
        Assert.False(entry.GetProperty("editable").GetBoolean());
        Assert.Equal("模型名", entry.GetProperty("valueHint").GetString());
    }

    [Fact(DisplayName = "流式事件区分输入、回复与块")]
    public void StreamEventsDistinguishInputReplyAndBlock()
    {
        using JsonDocument input = JsonDocument.Parse(
            TransportJson.StreamEvent(new DialogueStreamUpdate.Input(new TaskId(1), "写说明")));
        Assert.Equal("input", input.RootElement.GetProperty("kind").GetString());
        Assert.Equal("写说明", input.RootElement.GetProperty("text").GetString());

        using JsonDocument reply = JsonDocument.Parse(
            TransportJson.StreamEvent(new DialogueStreamUpdate.Reply(new TaskId(1), "你好")));
        Assert.Equal("reply", reply.RootElement.GetProperty("kind").GetString());
        Assert.Equal("你好", reply.RootElement.GetProperty("delta").GetString());

        using JsonDocument block = JsonDocument.Parse(
            TransportJson.StreamEvent(new DialogueStreamUpdate.Block(
                new TaskId(1),
                "k",
                "reasoning",
                "思考",
                ProcessRecordLevel.Information)));
        Assert.Equal("block", block.RootElement.GetProperty("kind").GetString());
        Assert.Equal("reasoning", block.RootElement.GetProperty("blockKind").GetString());
        Assert.Equal("Information", block.RootElement.GetProperty("level").GetString());
    }

    [Fact(DisplayName = "历史工具段写出失败标记")]
    public void HistoryWritesTheFailedFlagOnToolParts()
    {
        DialogueHistoryView history = new(
            [
                new DialogueMessageView(
                    false,
                    [
                        new DialoguePartView.ToolCall("cmd/Run", "{}", "{\"ok\":false}", Failed: true),
                        new DialoguePartView.ToolResult("失败文本", Failed: true),
                    ]),
            ],
            [],
            []);

        using JsonDocument document = JsonDocument.Parse(TransportJson.History(history));
        JsonElement parts = document.RootElement.GetProperty("messages")[0].GetProperty("parts");
        Assert.True(parts[0].GetProperty("failed").GetBoolean());
        Assert.True(parts[1].GetProperty("failed").GetBoolean());
    }

    [Fact(DisplayName = "错误列表写出逐条错误码与说明")]
    public void ErrorsWriteCodeAndDescription()
    {
        using JsonDocument document = JsonDocument.Parse(
            TransportJson.Error([Error.Validation(FlowErrorCodes.RequestInvalid, "请求体不合法。")]));
        JsonElement error = document.RootElement.GetProperty("errors")[0];
        Assert.Equal(FlowErrorCodes.RequestInvalid, error.GetProperty("code").GetString());
        Assert.Equal("请求体不合法。", error.GetProperty("description").GetString());
    }

    private static ExecutionSnapshot Snapshot() =>
        new(
            new ExecutionId(7),
            new ExecutionRequest(
                new ExecutionOwnerId("root"),
                new ExecutionStepId("节点甲"),
                new ExecutorIdentity("console.test.executor"),
                [],
                [],
                []),
            ExecutionState.Succeeded,
            string.Empty,
            new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 1, 1, 0, 0, 1, TimeSpan.Zero),
            [],
            ExecutionUsage.None,
            ExecutionOutputState.Empty,
            ExecutionReportView.Failed([Error.Failure("ExecutionReport.Report", "未记录。")]),
            null);
}
