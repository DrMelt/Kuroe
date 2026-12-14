using Kuroe.Kernel.Execution.Contract.Runtime;

namespace Kuroe.Integration.Tests.Support;

/// <summary>测试用的记录入口：把写入转给执行请求入口，条目最终落在任务记录。</summary>
internal sealed class RecordingRecordWriter(IExecutionRequestEntry requests)
{
    /// <summary>追加一条发给模型的输入，随后清空当前活动。</summary>
    public void AppendPrompt(string input)
    {
        requests.AppendRecord(LlmRecordFormats.Input, "输入", input, string.Empty);
        requests.ReportProgress(string.Empty);
    }

    /// <summary>追加一次工具调用。</summary>
    public void AppendToolCall(string name, string arguments, string outcome, bool failed)
    {
        string invocation = arguments.Length == 0 ? name : $"{name} {arguments}";
        string text = outcome.Length == 0 ? invocation : $"{invocation}\n{outcome}";

        requests.AppendEntry(
            LlmRecordFormats.Tool,
            "工具",
            text,
            string.Empty,
            failed ? ProcessRecordLevel.Warning : ProcessRecordLevel.Information);
    }

    /// <summary>报告当前活动。</summary>
    public void ReportProgress(string text) => requests.ReportProgress(text);

    /// <summary>追加一段产出内容。</summary>
    public void AppendContent(string format, string label, string delta)
    {
        requests.AppendContent(format, label, delta);
        requests.ReportProgress(format == LlmRecordFormats.Reasoning ? "思考" : "输出");
    }

    /// <summary>追加一条记录。</summary>
    public void Append(ProcessRecordEntry entry) =>
        requests.AppendEntry(entry.Format, entry.Label, entry.Text, entry.Payload, entry.Level);
}
