using System.Text.Json;
using Kuroe.Application.Contract;
using Kuroe.Host.Ability.Runner.Llm.Conversation;
using Kuroe.Host.Assistant.Dialogue;

namespace Kuroe.Application;

/// <summary>会话历史的视图装配：把执行器的会话载荷转成中性的消息段与尾部执行，不按界面分支。</summary>
internal static class AssistantHistory
{
    internal static DialogueHistoryView View(DialogueHistory history) =>
        new(
            Messages(history.Conversation, history.Inputs),
            [.. history.Tail.Select(Tail)],
            history.Errors);

    /// <summary>会话消息转视图：用户输入按执行输入依次成条，执行器注入的轮次指令与补交要求不显示；
    /// 同一轮的助手与工具内容归并为一条助手消息，工具结果按调用标识与工具调用配对。</summary>
    /// <param name="conversation">会话历史。</param>
    /// <param name="inputs">基础轮次的执行输入，按执行顺序；会话可能只保留其中最近一段。</param>
    internal static List<DialogueMessageView> Messages(
        LlmConversation conversation,
        IReadOnlyList<string> inputs)
    {
        IReadOnlyList<LlmMessage> messages = conversation.Messages;
        Dictionary<int, string> boundaries = Boundaries(messages, inputs);
        List<DialogueMessageView> views = [];
        List<LlmContentPart> round = [];
        for (int index = 0; index < messages.Count; index++)
        {
            if (boundaries.TryGetValue(index, out string? input))
            {
                Flush();
                if (input.Length > 0)
                {
                    views.Add(new DialogueMessageView(true, [new DialoguePartView.Text(input)]));
                }

                continue;
            }

            LlmMessage message = messages[index];
            if (message.Role == LlmMessageRole.User)
            {
                continue;
            }

            if (message.Role is LlmMessageRole.Assistant or LlmMessageRole.Tool)
            {
                round.AddRange(VisibleParts(message.Parts));
            }
        }

        Flush();

        return views;

        void Flush()
        {
            List<LlmContentPart> parts = VisibleParts(round);
            if (parts.Count > 0)
            {
                views.Add(new DialogueMessageView(false, PartsOf(parts)));
            }

            round.Clear();
        }
    }

    /// <summary>找出会话消息里的用户轮次边界并配上执行输入：有来源标记时输入消息即边界、运行时消息隐藏；
    /// 旧数据没有标记时按执行输入从后往前匹配，未匹配的用户消息按执行器注入处理。</summary>
    private static Dictionary<int, string> Boundaries(
        IReadOnlyList<LlmMessage> messages,
        IReadOnlyList<string> inputs)
    {
        Dictionary<int, string> boundaries = [];
        List<int> marked = [];
        List<int> legacy = [];
        for (int index = 0; index < messages.Count; index++)
        {
            LlmMessage message = messages[index];
            if (message.Role != LlmMessageRole.User || message.Origin == LlmMessageOrigin.Runtime)
            {
                continue;
            }

            if (message.Origin == LlmMessageOrigin.Input)
            {
                marked.Add(index);
            }
            else
            {
                legacy.Add(index);
            }
        }

        if (inputs.Count == 0)
        {
            foreach (int index in marked.Concat(legacy).Order())
            {
                boundaries[index] = TextOf(messages[index]);
            }

            return boundaries;
        }

        int markedStart = Math.Max(0, inputs.Count - marked.Count);
        for (int offset = 0; offset < marked.Count; offset++)
        {
            int input = markedStart + offset;
            boundaries[marked[offset]] = input < inputs.Count
                ? inputs[input]
                : TextOf(messages[marked[offset]]);
        }

        int cursor = markedStart - 1;
        for (int offset = legacy.Count - 1; offset >= 0 && cursor >= 0; offset--)
        {
            string text = TextOf(messages[legacy[offset]]);
            if (string.Equals(text, inputs[cursor], StringComparison.Ordinal))
            {
                boundaries[legacy[offset]] = inputs[cursor];
                cursor--;
            }
        }

        return boundaries;
    }

    private static string TextOf(LlmMessage message) =>
        string.Concat(message.Parts
            .OfType<LlmContentPart.Text>()
            .Select(part => part.Content));

    private static List<LlmContentPart> VisibleParts(IReadOnlyList<LlmContentPart> parts)
    {
        List<LlmContentPart> visible = [];
        foreach (LlmContentPart part in parts)
        {
            if (part is LlmContentPart.Text { Content.Length: > 0 }
                or LlmContentPart.Reasoning { Content.Length: > 0 }
                or LlmContentPart.ToolCall
                or LlmContentPart.ToolResult)
            {
                visible.Add(part);
            }
        }

        return visible;
    }

    /// <summary>把合并后的内容段转视图：同一调用标识的工具结果按顺序合并后并入对应工具调用，未配对的结果单独保留；
    /// 结果 JSON 标记 ok 为 false 时给出失败色调依据。</summary>
    private static List<DialoguePartView> PartsOf(IReadOnlyList<LlmContentPart> parts)
    {
        Dictionary<string, string> results = new(StringComparer.Ordinal);
        HashSet<string> calls = new(StringComparer.Ordinal);
        foreach (LlmContentPart part in parts)
        {
            if (part is LlmContentPart.ToolCall call && HasId(call.CallId))
            {
                calls.Add(call.CallId.Value);
            }
            else if (part is LlmContentPart.ToolResult result && HasId(result.CallId))
            {
                results[result.CallId.Value] = results.TryGetValue(result.CallId.Value, out string? existing)
                    ? $"{existing}\n{result.Content}"
                    : result.Content;
            }
        }

        List<DialoguePartView> views = [];
        foreach (LlmContentPart part in parts)
        {
            switch (part)
            {
                case LlmContentPart.Text text:
                    views.Add(new DialoguePartView.Text(text.Content));
                    break;

                case LlmContentPart.Reasoning reasoning:
                    views.Add(new DialoguePartView.Reasoning(reasoning.Content));
                    break;

                case LlmContentPart.ToolCall call:
                    string paired = string.Empty;
                    if (HasId(call.CallId))
                    {
                        results.Remove(call.CallId.Value, out string? found);
                        paired = found ?? string.Empty;
                    }

                    views.Add(new DialoguePartView.ToolCall(
                        call.Name.Value,
                        call.Arguments,
                        paired,
                        ToolFailed(paired)));
                    break;

                case LlmContentPart.ToolResult result:
                    if (HasId(result.CallId) && calls.Contains(result.CallId.Value))
                    {
                        break;
                    }

                    views.Add(new DialoguePartView.ToolResult(result.Content, ToolFailed(result.Content)));
                    break;
            }
        }

        return views;
    }

    private static bool HasId(LlmToolCallId id) => !string.IsNullOrEmpty(id.Value);

    /// <summary>工具结果是否标记失败：可读 JSON 且根对象的 ok 为 false，或旧数据里的框架错误文本。</summary>
    private static bool ToolFailed(string result)
    {
        if (result.Length == 0)
        {
            return false;
        }

        if (result.StartsWith("Error: Function failed.", StringComparison.Ordinal)
            || (result.StartsWith("Error: Requested function \"", StringComparison.Ordinal)
                && result.EndsWith("\" not found.", StringComparison.Ordinal))
            || result.StartsWith("Error: Function not found.", StringComparison.Ordinal)
            || result.StartsWith("Error: Function invocation failed.", StringComparison.Ordinal)
            || result.StartsWith("Error: Unknown status.", StringComparison.Ordinal)
            || result.StartsWith("Error: Unknown error.", StringComparison.Ordinal))
        {
            return true;
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(result);

            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("ok", out JsonElement ok)
                && ok.ValueKind == JsonValueKind.False;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    /// <summary>一段尾部执行：输入取宿主按对话输入端口给出的内容，失败原因原样转交。</summary>
    private static DialogueTailView Tail(DialogueTail tail) =>
        new(
            tail.Input,
            ViewStates.Of(tail.Execution.State),
            [.. tail.Execution.Failures.Select(failure => failure.Message)]);
}
