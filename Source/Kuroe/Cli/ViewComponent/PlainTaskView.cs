using Kuroe.Kernel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Presentation.Contract;
using Kuroe.Kernel.Execution.Contract.ErrorModel;
using Kuroe.Kernel.Execution.Contract.State;

namespace Kuroe.Cli.ViewComponent;

/// <summary>任务与执行的纯文本呈现：阻塞失败说明与执行用量。</summary>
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

    /// <summary>按执行给出请求次数、上下文与 token 条目，没有模型请求的执行不输出。</summary>
    public static void Usage(CliOutput output, TaskSnapshot task)
    {
        foreach (ExecutionSnapshot execution in task.Executions)
        {
            if (execution.Usage.RequestCount == 0)
            {
                continue;
            }

            output.Hint($"步骤 {execution.Request.Step} 第 {task.RoundOf(execution)} 轮"
                + $" · 请求 {InfoLabels.Requests(execution.Usage)}"
                + $" · 上下文 {InfoLabels.Context(execution.Usage)}");
            foreach ((string label, string value) in InfoLabels.TokenEntries(execution.Usage))
            {
                output.Hint($"  {label} {value}");
            }
        }
    }
}