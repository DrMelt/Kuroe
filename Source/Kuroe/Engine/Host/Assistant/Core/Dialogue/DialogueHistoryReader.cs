using ErrorOr;
using Kuroe.Host.Ability.Runner.Llm.Conversation;
using Kuroe.Host.Assistant.Dialogue.Flow;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.Kernel.TaskModel.Runtime;

namespace Kuroe.Host.Assistant.Dialogue;

/// <summary>会话历史的读取：基础历史取最后一次可读的会话载荷，基础轮次输入取执行输入端口，
/// 其后的执行作为尾部返回。</summary>
internal sealed class DialogueHistoryReader(
    TaskRegistry registry,
    ILlmConversationReader conversations)
{
    private static readonly ExecutionPortName InputPort = new(DialogueFlow.InputPort.Value);

    /// <summary>读取会话历史。会话载荷不可读时记录错误并从前一份继续，尾部仍按执行记录给出。</summary>
    internal async Task<ErrorOr<DialogueHistory>> ReadAsync(TaskId id, CancellationToken cancellationToken)
    {
        ErrorOr<WorkTask> found = registry.Find(id);
        if (found.IsError)
        {
            return found.ErrorsOrEmptyList;
        }

        WorkTask task = found.Value;
        ExecutionSnapshot[] executions = task.UnderLock<ExecutionSnapshot[]>(
            () => [.. task.Executions.Select(execution => execution.Snapshot())]);

        List<Error> errors = [];
        LlmConversation conversation = LlmConversation.Empty;
        int baseIndex = -1;
        for (int index = executions.Length - 1; index >= 0; index--)
        {
            if (conversations.RestorePayload(executions[index].Data) is not { } restore)
            {
                continue;
            }

            ErrorOr<LlmConversation> read = await conversations
                .ReadAsync(restore, cancellationToken)
                .ConfigureAwait(false);
            if (read.IsError)
            {
                errors.AddRange(read.ErrorsOrEmptyList);
                continue;
            }

            conversation = read.Value;
            baseIndex = index;
            break;
        }

        IReadOnlyList<string> inputs = baseIndex < 0
            ? []
            : [.. executions.Take(baseIndex + 1).Select(InputOf).Where(input => input.Length > 0)];
        IReadOnlyList<DialogueTail> tail = baseIndex < 0
            ? [.. executions.Select(execution => new DialogueTail(execution, InputOf(execution)))]
            : [.. executions.Skip(baseIndex + 1).Select(execution => new DialogueTail(execution, InputOf(execution)))];

        return new DialogueHistory(conversation, inputs, tail, errors);
    }

    /// <summary>取一轮执行的用户输入：只取对话输入端口，恢复后端口名仍保留在执行请求的输入取值里。</summary>
    internal static string InputOf(ExecutionSnapshot execution) =>
        execution.Request.Text(InputPort) ?? string.Empty;
}