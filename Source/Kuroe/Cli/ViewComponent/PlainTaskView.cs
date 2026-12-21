using ErrorOr;
using Kuroe.Kernel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Presentation.Contract;
using Kuroe.Kernel.Execution.Contract.ErrorModel;
using Kuroe.Kernel.Execution.Contract.State;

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

    /// <summary>按执行给出执行器给出的用量摘要，没有摘要的执行不输出。</summary>
    public static void Usage(CliOutput output, TaskSnapshot task, ExecutionPresentationCatalog presentations)
    {
        foreach (ExecutionSnapshot execution in task.Executions)
        {
            ErrorOr<FlowPresentationSection?> summary = presentations.Summary(execution);
            if (summary.IsError || summary.Value is not { Elements.Count: > 0 } section)
            {
                continue;
            }

            List<FlowSectionElement.Field> fields = [.. section.Elements.OfType<FlowSectionElement.Field>()];
            if (fields.Count == 0)
            {
                continue;
            }

            output.Hint($"步骤 {execution.Request.Step} 第 {task.RoundOf(execution)} 轮");
            foreach (FlowSectionElement.Field field in fields)
            {
                output.Hint($"  {field.Name} {field.Value}");
            }
        }
    }
}
