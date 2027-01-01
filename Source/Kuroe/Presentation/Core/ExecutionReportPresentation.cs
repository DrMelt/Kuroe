using Kuroe.Application.Model;

namespace Kuroe.Presentation;

/// <summary>执行报告解码数据到表现段：按报告种类给出标题、字段与失败说明，不按执行器身份分支。</summary>
public static class ExecutionReportPresentation
{
    /// <summary>把解码后的报告与执行快照化为表现段。</summary>
    /// <param name="execution">执行快照。</param>
    /// <param name="report">解码后的报告或错误。</param>
    public static (string Title, IReadOnlyList<(string Label, string Value)> Fields, string? Detail, bool Messages)
        Of(ExecutionSnapshot execution, ExecutionReportView report)
    {
        if (report.Data is not { } data)
        {
            return ("执行器表现", [], string.Join('\n', report.Errors.Select(error => error.Description)), false);
        }

        string title = data.Kind switch
        {
            ExecutionReportKinds.Llm => "LLM 执行信息",
            ExecutionReportKinds.Command => "命令执行",
            ExecutionReportKinds.FileRead => "文件读取",
            ExecutionReportKinds.FileWrite => "文件写入",
            ExecutionReportKinds.Input => "输入等待",
            ExecutionReportKinds.Approval => "审批等待",
            ExecutionReportKinds.GitHub => "GitHub 操作",
            ExecutionReportKinds.GitLab => "GitLab 操作",
            ExecutionReportKinds.Forgejo => "Forgejo 操作",
            ExecutionReportKinds.Gitea => "Gitea 操作",
            _ => "执行器表现",
        };
        List<(string Label, string Value)> fields = [("阶段", Phase(data.Phase))];
        foreach (ExecutionReportField field in data.Fields)
        {
            fields.AddRange(Field(data.Kind, field, execution));
        }

        return (title, fields, data.Detail, data.Kind == ExecutionReportKinds.Llm);
    }

    private static string Phase(ExecutionReportPhase phase) => phase switch
    {
        ExecutionReportPhase.Started => "开始",
        ExecutionReportPhase.Succeeded => "成功",
        ExecutionReportPhase.Failed => "失败",
        ExecutionReportPhase.Interrupted => "中断",
        _ => phase.ToString(),
    };

    private static IEnumerable<(string Label, string Value)> Field(
        string kind,
        ExecutionReportField field,
        ExecutionSnapshot execution)
    {
        switch (field.Key)
        {
            case ExecutionReportFields.Step when kind is ExecutionReportKinds.Input or ExecutionReportKinds.Approval:
                yield return ("步骤", Text(field));
                break;
            case ExecutionReportFields.Question:
                yield return ("提问", Text(field));
                break;
            case ExecutionReportFields.Approved:
                yield return ("已批准", Flag(field));
                break;
            case ExecutionReportFields.OutputPorts:
                yield return ("产出端口", Count(field));
                break;
            case ExecutionReportFields.Waited:
                yield return ("等待耗时", Elapsed(field));
                break;
            case ExecutionReportFields.Answered:
                yield return ("已收到回答", Flag(field));
                break;
            case ExecutionReportFields.AnswerChars:
                yield return ("回答字符", Count(field));
                break;
            case ExecutionReportFields.Program:
                yield return ("程序", Text(field));
                break;
            case ExecutionReportFields.Arguments:
                yield return ("参数", Arguments(field));
                break;
            case ExecutionReportFields.WorkingDirectory:
                yield return ("工作目录", Text(field));
                break;
            case ExecutionReportFields.TimeoutSeconds:
                yield return ("等待上限", $"{Count(field)} 秒");
                break;
            case ExecutionReportFields.TimedOut:
                yield return ("超时", Flag(field));
                break;
            case ExecutionReportFields.ExitCode:
                yield return ("退出码", Count(field));
                break;
            case ExecutionReportFields.Elapsed:
                yield return ("耗时", Elapsed(field));
                break;
            case ExecutionReportFields.OutputChars:
                yield return ("输出字符", Count(field));
                break;
            case ExecutionReportFields.Truncated:
                yield return ("已截断", Flag(field));
                break;
            case ExecutionReportFields.Path:
                yield return ("路径", Text(field));
                break;
            case ExecutionReportFields.Bytes:
                yield return ("字节", Count(field));
                break;
            case ExecutionReportFields.Chars:
                yield return ("字符", Count(field));
                break;
            case ExecutionReportFields.Rejection:
                yield return ("拒绝原因", Text(field));
                break;
            case ExecutionReportFields.Model:
                yield return ("模型", Text(field));
                break;
            case ExecutionReportFields.Tools:
                yield return ("工具", Count(field));
                break;
            case ExecutionReportFields.HasSystemPrompt:
                yield return ("系统指令", Flag(field));
                break;
            case ExecutionReportFields.Requests:
                yield return ("请求次数", Requests(field, execution.Usage));
                break;
            case ExecutionReportFields.Tokens:
                foreach ((string label, string value) in Tokens(field, execution.Usage))
                {
                    yield return (label, value);
                }

                break;
            case ExecutionReportFields.Context:
                yield return ("上下文", Context(field, execution.Usage));
                break;
            case ExecutionReportFields.Resumable:
                yield return ("恢复数据", Flag(field));
                break;
            case ExecutionReportFields.Operation:
                yield return ("操作", Text(field));
                break;
            case ExecutionReportFields.Repository:
                yield return ("仓库", Text(field));
                break;
            case ExecutionReportFields.Project:
                yield return ("项目", Text(field));
                break;
            case ExecutionReportFields.StatusCode:
                yield return ("状态码", Count(field));
                break;
            default:
                yield return (field.Key, ValueText(field.Value));
                break;
        }
    }

    private static string Text(ExecutionReportField field) =>
        field.Value is ExecutionReportValue.Text { Value.Length: > 0 } text ? text.Value : "—";

    private static string Flag(ExecutionReportField field) =>
        field.Value is ExecutionReportValue.Flag value ? (value.Value ? "是" : "否") : "—";

    private static string Count(ExecutionReportField field) =>
        field.Value is ExecutionReportValue.Count { Value: { } value }
            ? value.ToString("N0")
            : "—";

    private static string Elapsed(ExecutionReportField field) =>
        field.Value is ExecutionReportValue.Elapsed { Value: { } value } ? Labels.Elapsed(value) : "—";

    private static string Arguments(ExecutionReportField field) =>
        field.Value is ExecutionReportValue.Texts { Values.Count: > 0 } texts ? string.Join(' ', texts.Values) : "—";

    private static string Requests(ExecutionReportField field, ExecutionUsage usage) =>
        field.Value is ExecutionReportValue.Requests requests
            ? InfoLabels.Requests(new ExecutionUsage(requests.Total, requests.WithoutUsage, usage.Tokens)
            {
                ContextTokens = usage.ContextTokens,
            })
            : InfoLabels.Requests(usage);

    private static IReadOnlyList<(string Label, string Value)> Tokens(ExecutionReportField field, ExecutionUsage usage)
    {
        if (field.Value is not ExecutionReportValue.Tokens tokens)
        {
            return InfoLabels.TokenEntries(usage);
        }

        return InfoLabels.TokenEntries(new ExecutionUsage(usage.RequestCount, usage.RequestsWithoutUsage, new TokenUsage(
            tokens.Input,
            tokens.Output,
            tokens.Total,
            tokens.CachedInput,
            tokens.Reasoning))
        {
            ContextTokens = usage.ContextTokens,
        });
    }

    private static string Context(ExecutionReportField field, ExecutionUsage usage) =>
        field.Value is ExecutionReportValue.Context { Value: { } value }
            ? value.ToString("N0")
            : InfoLabels.Context(usage);

    private static string ValueText(ExecutionReportValue value) => value switch
    {
        ExecutionReportValue.Text text => text.Value is { Length: > 0 } content ? content : "—",
        ExecutionReportValue.Flag flag => flag.Value ? "是" : "否",
        ExecutionReportValue.Count { Value: { } count } => count.ToString("N0"),
        ExecutionReportValue.Elapsed { Value: { } elapsed } => Labels.Elapsed(elapsed),
        ExecutionReportValue.Requests requests => $"{requests.Total} 次",
        ExecutionReportValue.Tokens tokens => string.Join(
            '，',
            new[]
            {
                tokens.Input is { } input ? $"输入 {input}" : null,
                tokens.Output is { } output ? $"输出 {output}" : null,
                tokens.Total is { } total ? $"合计 {total}" : null,
                tokens.CachedInput is { } cached ? $"缓存输入 {cached}" : null,
                tokens.Reasoning is { } reasoning ? $"推理 {reasoning}" : null,
            }.OfType<string>()),
        ExecutionReportValue.Context { Value: { } context } => context.ToString("N0"),
        ExecutionReportValue.Texts texts => texts.Values.Count > 0 ? string.Join(' ', texts.Values) : "—",
        _ => "—",
    };
}
