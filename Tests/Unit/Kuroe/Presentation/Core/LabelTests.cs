using ErrorOr;
using Kuroe.Application.Contract;
using Xunit;

namespace Kuroe.Presentation.Tests;

/// <summary>展示层文案与报告格式化：状态、时间与用量的展示文本，以及按报告种类给出的字段标题与取值。</summary>
public sealed class LabelTests
{
    [Fact(DisplayName = "用量条目按输入输出及其子集分组")]
    public void TokenEntriesGroupInputAndOutputWithTheirSubsets()
    {
        ExecutionUsage usage = new(1, 0, new TokenUsage(100, 20, 120, 80, 5));

        Assert.Equal(
            [
                ("输入", "100（83%），缓存输入 80（占输入 80%）"),
                ("输出", "20（17%），推理 5（占输出 25%）"),
                ("合计", "120"),
            ],
            InfoLabels.TokenEntries(usage));
    }

    [Fact(DisplayName = "请求追加没有用量的请求次数")]
    public void RequestsAppendTheCountOfRequestsWithoutUsage()
    {
        Assert.Equal("0 次", InfoLabels.Requests(ExecutionUsage.None));
        Assert.Equal("2 次（1 次未返回用量）", InfoLabels.Requests(new ExecutionUsage(2, 1, TokenUsage.None)));
        Assert.Equal("2 次（均未返回用量）", InfoLabels.Requests(new ExecutionUsage(2, 2, TokenUsage.None)));
    }

    [Fact(DisplayName = "行切分处理 CRLF 与 CR 并丢弃末尾终止符")]
    public void LinesSplitsCrlfAndDropsTrailingTerminator()
    {
        Assert.Equal("一\n二\n三", RecordText.Normalize("一\r\n二\r三"));
        Assert.Equal(["一", "二"], RecordText.Lines("一\r\n二\n"));
        Assert.Equal(["一", string.Empty], RecordText.Lines("一\n\n"));
    }

    [Fact(DisplayName = "状态与时间给出稳定文案")]
    public void StateAndTimeLabelsAreStable()
    {
        Assert.Equal("执行中", Labels.Of(TaskState.Running));
        Assert.Equal("已完成", Labels.Of(ExecutionState.Succeeded));
        Assert.Equal("待批准", Labels.Of(PendingStepKind.Approve));
        Assert.Equal("—", Labels.Clock(null));
        Assert.Equal("4秒", Labels.Elapsed(TimeSpan.FromSeconds(4)));
    }

    [Fact(DisplayName = "命令报告格式化为字段与失败说明")]
    public void CommandReportFormatsToFieldsAndDetail()
    {
        ExecutionSnapshot execution = Snapshot("command");
        (string title, IReadOnlyList<(string Label, string Value)> fields, string? detail, bool messages) =
            ExecutionReportPresentation.Of(execution, execution.Report);

        Assert.Equal("命令执行", title);
        Assert.Contains(("程序", "dotnet"), fields);
        Assert.Contains(("参数", "--version"), fields);
        Assert.Equal("失败说明", detail);
        Assert.False(messages);
    }

    [Fact(DisplayName = "Llm 报告给出消息呈现标记")]
    public void LlmReportRequestsMessages()
    {
        ExecutionSnapshot execution = Snapshot("llm");
        (string title, IReadOnlyList<(string Label, string Value)> fields, string? _, bool messages) =
            ExecutionReportPresentation.Of(execution, execution.Report);

        Assert.Equal("LLM 执行信息", title);
        Assert.True(messages);
        Assert.Contains(("模型", "示例模型"), fields);
    }

    [Fact(DisplayName = "解码失败的报告给出错误正文")]
    public void FailedReportFormatsErrors()
    {
        ExecutionSnapshot execution = Snapshot("command") with
        {
            Report = ExecutionReportView.Failed([Error.Failure("ExecutionReport.Report", "负载不可读")]),
        };
        (string title, IReadOnlyList<(string Label, string Value)> fields, string? detail, bool _) =
            ExecutionReportPresentation.Of(execution, execution.Report);

        Assert.Equal("执行器表现", title);
        Assert.Empty(fields);
        Assert.Contains("负载不可读", detail, StringComparison.Ordinal);
    }

    private static ExecutionSnapshot Snapshot(string kind) =>
        new(
            new ExecutionId(1),
            new ExecutionRequest(
                new ExecutionOwnerId("root"),
                new ExecutionStepId("节点甲"),
                new ExecutorIdentity("test.executor"),
                [],
                [],
                []),
            ExecutionState.Failed,
            string.Empty,
            DateTimeOffset.UnixEpoch,
            null,
            null,
            [],
            ExecutionUsage.None,
            false,
            ExecutionOutputState.Empty,
            ExecutionReportView.Of(new ExecutionReportData(
                new ExecutorIdentity("test.executor"),
                kind,
                ExecutionReportPhase.Failed,
                kind == "llm"
                    ? [new ExecutionReportField("model", new ExecutionReportValue.Text("示例模型"))]
                    :
                    [
                        new ExecutionReportField("program", new ExecutionReportValue.Text("dotnet")),
                        new ExecutionReportField("arguments", new ExecutionReportValue.Texts(["--version"])),
                    ],
                "失败说明")),
            null);
}
