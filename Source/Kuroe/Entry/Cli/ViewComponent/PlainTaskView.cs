using ErrorOr;
using Kuroe.Kernel.Execution.Contract.ErrorModel;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.Kernel.TaskModel.Presentation.Contract;

namespace Kuroe.Cli.ViewComponent;

/// <summary>任务与执行的纯文本呈现：阻塞失败说明与执行器给出的用量摘要。</summary>
internal static class PlainTaskView
{
    /// <summary>列出执行级的失败说明，写到 stderr。</summary>
    public static void Failures(CliOutput output, TaskSnapshot task)
    {
        foreach (ExecutionSnapshot execution in task.Executions)
        {
            foreach (ExecutionFailure failure in execution.Failures)
            {
                output.ErrorLine($"步骤 {execution.Request.Step}：{failure.Message}");
            }
        }
    }

    /// <summary>按执行给出执行器摘要，没有摘要的执行不输出。</summary>
    public static void Usage(CliOutput output, TaskSnapshot task, ExecutionReportDecoderCatalog decoders)
    {
        foreach (ExecutionSnapshot execution in task.Executions)
        {
            ErrorOr<ExecutionReportData?> summary = decoders.Summary(execution);
            if (summary.IsError || summary.Value is not { } report)
            {
                continue;
            }

            output.Hint($"步骤 {execution.Request.Step} 第 {task.RoundOf(execution)} 轮");
            foreach (ExecutionReportField field in report.Fields)
            {
                if (field.Key == "tokens" && field.Value is ExecutionReportValue.Tokens tokens)
                {
                    foreach ((string label, string value) in PlainText.TokenEntries(tokens))
                    {
                        output.Hint($"  {label} {value}");
                    }

                    continue;
                }

                output.Hint($"  {Label(field)} {Value(field.Value)}");
            }
        }
    }

    private static string Label(ExecutionReportField field) => field.Key switch
    {
        "requests" => "请求次数",
        "context" => "上下文",
        _ => field.Key,
    };

    private static string Value(ExecutionReportValue value) => value switch
    {
        ExecutionReportValue.Text text => text.Value is { Length: > 0 } content ? content : "—",
        ExecutionReportValue.Flag flag => flag.Value ? "是" : "否",
        ExecutionReportValue.Count count => count.Value?.ToString("N0") ?? "—",
        ExecutionReportValue.Elapsed elapsed => elapsed.Value is { } span
            ? (span.TotalMinutes < 1 ? $"{span.TotalSeconds:0}秒" : $"{(int)span.TotalMinutes}分{span.Seconds:00}秒")
            : "—",
        ExecutionReportValue.Requests requests => PlainText.Requests(requests),
        ExecutionReportValue.Tokens tokens => string.Join('，', PlainText.TokenEntries(tokens).Select(entry => $"{entry.Label} {entry.Value}")),
        ExecutionReportValue.Context context => PlainText.Context(context),
        ExecutionReportValue.Texts texts => texts.Values.Count > 0 ? string.Join(' ', texts.Values) : "—",
        _ => "—",
    };
}
