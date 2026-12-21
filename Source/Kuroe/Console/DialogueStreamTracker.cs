using Kuroe.Console.PortContract;
using Kuroe.Console.Presentation;
using Kuroe.Host.Ability.Runner.Llm;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.Kernel.TaskModel.Presentation.Contract;

namespace Kuroe.Console;

/// <summary>任务记录到中性流式更新的转换：回复与工具调用逐条转换，同一任务的连续思考合并为一个稳定块，
/// 较长思考被记录拆成多个条目时仍沿用首个条目的稳定标识并给出累计原文。</summary>
internal sealed class DialogueStreamTracker
{
    private readonly Lock _gate = new();
    private readonly Dictionary<TaskId, ReasoningGroup> _reasoning = [];

    /// <summary>把一条记录变化转成流式更新；其它格式不产生更新并结束该任务的思考分组。</summary>
    internal DialogueStreamUpdate? Update(ProcessRecordChange change)
    {
        lock (_gate)
        {
            return Convert(change);
        }
    }

    private DialogueStreamUpdate? Convert(ProcessRecordChange change)
    {
        if (change.Entry.Format != LlmRecordFormats.Reasoning)
        {
            _reasoning.Remove(change.Task);
        }

        if (change.Entry.Format == LlmRecordFormats.Reply)
        {
            return change.Delta.Length == 0
                ? null
                : new DialogueStreamUpdate.Reply(change.Task, change.Delta);
        }

        if (change.Entry.Format == LlmRecordFormats.Tool && change.Added)
        {
            return change.Entry.Text.Length == 0
                ? null
                : new DialogueStreamUpdate.Block(
                    change.Task,
                    AssistantLines.ToolBlock($"stream:tool:{change.Index}", change.Entry.Text, change.Entry.Level));
        }

        if (change.Entry.Format != LlmRecordFormats.Reasoning || change.Entry.Text.Length == 0)
        {
            return null;
        }

        ReasoningGroup group = Advance(change);

        return new DialogueStreamUpdate.Block(
            change.Task,
            AssistantLines.ReasoningBlock($"stream:reasoning:{group.StartIndex}", group.Text));
    }

    /// <summary>推进任务的思考分组：同一条目更新时替换末段，新条目时把先前累计原文作为前缀。</summary>
    private ReasoningGroup Advance(ProcessRecordChange change)
    {
        if (!_reasoning.TryGetValue(change.Task, out ReasoningGroup? group)
            || !Equals(group.Execution, change.Entry.Execution)
            || (change.Added ? change.Index <= group.LastIndex : change.Index != group.LastIndex))
        {
            ReasoningGroup created = new(
                change.Index,
                change.Index,
                change.Entry.Execution,
                Prefix: string.Empty,
                Current: change.Entry.Text);
            _reasoning[change.Task] = created;

            return created;
        }

        ReasoningGroup updated = change.Added && change.Index != group.LastIndex
            ? group with
            {
                LastIndex = change.Index,
                Prefix = group.Text,
                Current = change.Entry.Text,
            }
            : group with { Current = change.Entry.Text };
        _reasoning[change.Task] = updated;

        return updated;
    }

    /// <summary>一条任务上连续的思考记录：首个条目位置、末条目位置、先前累计原文与末条目全文。</summary>
    private sealed record ReasoningGroup(
        int StartIndex,
        int LastIndex,
        ExecutionId? Execution,
        string Prefix,
        string Current)
    {
        /// <summary>累计原文：先前条目原文加当前末条目全文。</summary>
        public string Text => Prefix + Current;
    }
}
