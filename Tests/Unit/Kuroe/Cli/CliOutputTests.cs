using ErrorOr;
using Xunit;

namespace Kuroe.Cli.Tests;

/// <summary>stdout 与 stderr 的分流与行闭合。</summary>
public sealed class CliOutputTests
{
    private static readonly DateTimeOffset At = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    [Fact(DisplayName = "文本与行进入标准输出错误进入标准错误")]
    public void Text_and_lines_go_to_stdout_and_errors_go_to_stderr()
    {
        StringWriter output = new();
        StringWriter error = new();
        CliOutput cli = new(output, error);

        cli.Text("回答");
        cli.EnsureLine();
        cli.Line("完成");
        cli.Hint("提示");
        cli.Report([Error.Failure("Test.Code", "失败说明")]);

        Assert.Equal($"回答{Environment.NewLine}完成{Environment.NewLine}", output.ToString());
        Assert.Equal($"提示{Environment.NewLine}错误：Test.Code：失败说明{Environment.NewLine}", error.ToString());
    }

    [Fact(DisplayName = "主要结果写标准输出并丢弃推理")]
    public void Record_writes_reply_to_stdout_and_drops_reasoning()
    {
        StringWriter output = new();
        StringWriter error = new();
        CliOutput cli = new(output, error);

        cli.Record(Change("kuroe.record.assistant.reasoning.v1", "思考"));
        cli.Record(Change("kuroe.record.assistant.reply.v1", "回答"));

        Assert.Equal("回答", output.ToString());
        Assert.Empty(error.ToString());
    }

    [Fact(DisplayName = "主要结果新增条目写条目文本")]
    public void Record_writes_added_main_entry_text_to_stdout()
    {
        StringWriter output = new();
        StringWriter error = new();
        CliOutput cli = new(output, error);

        cli.Record(Change("kuroe.record.command.output.v1", "无输出。", delta: string.Empty));

        Assert.Equal("无输出。", output.ToString());
        Assert.Empty(error.ToString());
    }

    [Fact(DisplayName = "问题条目写标准错误并忽略信息条目")]
    public void Record_writes_problem_to_stderr_and_ignores_information()
    {
        StringWriter output = new();
        StringWriter error = new();
        CliOutput cli = new(output, error);

        cli.Record(Change("kuroe.record.tool.call.v1", "工具 file/read", ProcessRecordLevel.Information));
        cli.Record(Change("kuroe.record.tool.call.v1", "file/read {}" + Environment.NewLine + "失败原因", ProcessRecordLevel.Warning));

        Assert.Empty(output.ToString());
        Assert.Equal(
            $"工具 file/read {{}}{Environment.NewLine}失败原因{Environment.NewLine}",
            error.ToString());
    }

    [Fact(DisplayName = "问题条目切分 CRLF 与 CR 文本")]
    public void Record_splits_crlf_and_cr_text()
    {
        StringWriter output = new();
        StringWriter error = new();
        CliOutput cli = new(output, error);

        cli.Record(Change(
            "kuroe.record.tool.call.v1",
            "file/read {}" + Environment.NewLine + "1 |一\r\n2 |二\r3 |三",
            ProcessRecordLevel.Warning));

        Assert.Empty(output.ToString());
        Assert.Equal(
            $"工具 file/read {{}}{Environment.NewLine}1 |一{Environment.NewLine}" +
            $"2 |二{Environment.NewLine}3 |三{Environment.NewLine}",
            error.ToString());
    }

    private static ProcessRecordChange Change(
        string format,
        string text,
        ProcessRecordLevel level = ProcessRecordLevel.Information,
        string? delta = null) =>
        new(
            new TaskId(1),
            0,
            new ProcessRecordEntry(At, level, format, "工具", text),
            delta ?? (format == "kuroe.record.assistant.reply.v1" || format == "kuroe.record.command.output.v1"
                ? text
                : string.Empty),
            true);
}
