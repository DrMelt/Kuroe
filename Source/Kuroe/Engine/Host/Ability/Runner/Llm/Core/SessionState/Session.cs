using ErrorOr;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Kuroe.Host.Ability.Runner.Llm.Conversation;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Host.Ability.Runner.Llm.Tool;
using Kuroe.Host.Ability.Runner.Llm.Usage;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;

namespace Kuroe.Host.Ability.Runner.Llm.SessionState;

/// <summary>一段连续的模型对话。历史由 MAF 会话与历史提供者承载，来源决定模型、系统指令与工具面。</summary>
internal sealed class Session(
    ChatClientAgent agent,
    AgentSession session,
    InMemoryChatHistoryProvider history,
    ISessionHistory source,
    IExecutionRequestEntry requests,
    ExecutionChatClient client,
    bool restored,
    ToolSet? tools = null,
    IAsyncDisposable? disposal = null) : IConversation
{
    private readonly ChatClientAgent _agent = agent;
    private readonly AgentSession _session = session;
    private readonly InMemoryChatHistoryProvider _history = history;
    private readonly ISessionHistory _source = source;
    private readonly IExecutionRequestEntry _requests = requests;
    private readonly ExecutionChatClient _client = client;
    private readonly bool _isRestored = restored;
    private readonly ToolSet? _tools = tools;
    private readonly IAsyncDisposable? _disposal = disposal;
    private int _roundStart;
    private int _disposed;

    /// <summary>本次对话的模型请求用量与最近一次请求的上下文。</summary>
    public ExecutionUsage Usage => _client.Usage;

    /// <summary>本次执行是否从恢复载荷开始。</summary>
    public bool IsRestored => _isRestored;

    /// <summary>本次执行可用的工具数量，取本轮工具面内的函数定义数。</summary>
    public int ToolCount => _tools?.Definitions.Count ?? 0;

    /// <summary>发起一轮请求，input 不为 null 时作为本轮输入写入历史。工具调用由 MAF 在同一会话内完成。
    /// 输入先写入历史再请求，请求失败时输入仍留在历史与恢复载荷里。</summary>
    public async Task<ErrorOr<Success>> AskAsync(string? input, CancellationToken cancellationToken)
    {
        List<ChatMessage> messages = _history.GetMessages(_session);
        _roundStart = messages.Count;

        if (input is not null)
        {
            if (!string.IsNullOrWhiteSpace(input))
            {
                _requests.AppendRecord(LlmRecordFormats.Input, "输入", input, string.Empty);
            }

            _requests.ReportProgress(string.Empty);
            messages.Add(LlmMessageOriginMetadata.Mark(
                new ChatMessage(ChatRole.User, input),
                LlmMessageOrigin.Runtime));
        }

        try
        {
            await foreach (AgentResponseUpdate update in _agent
                .RunStreamingAsync(_session, null, cancellationToken)
                .ConfigureAwait(false))
            {
                _ = update;
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return Error.Failure(LlmErrorCodes.Request, $"模型请求失败：{ex.Message}");
        }

        NormalizeHistory();

        return Result.Success;
    }

    /// <summary>生成本次执行可恢复的数据，会话历史为空时为空。</summary>
    public async Task<LlmAgentSessionPayload?> CreateRestoreDataAsync(CancellationToken cancellationToken)
    {
        if (_source.Model is not { } model)
        {
            return null;
        }

        List<ChatMessage> messages = _history.GetMessages(_session);
        if (messages.Count == 0)
        {
            return null;
        }

        return await AgentSessionCodec
            .CaptureAsync(_agent, _session, model.Value, cancellationToken, ToolPathsOf(_tools))
            .ConfigureAwait(false);
    }

    /// <summary>本轮工具面内模型调用名到工具路径的映射，没有工具时为空。</summary>
    private static Dictionary<string, string>? ToolPathsOf(ToolSet? tools)
    {
        if (tools is null || tools.Definitions.Count == 0)
        {
            return null;
        }

        Dictionary<string, string> paths = new(StringComparer.Ordinal);
        foreach (ToolDefinition definition in tools.Definitions)
        {
            paths.TryAdd(definition.Path.CallName.Value, definition.Path.Value);
        }

        return paths;
    }

    /// <summary>释放本次执行占有的资源；重复调用只释放一次。</summary>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        if (_disposal is not null)
        {
            await _disposal.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>丢弃尚未收口的一轮，回到本轮开始前的历史。</summary>
    public void DiscardRound()
    {
        List<ChatMessage> messages = _history.GetMessages(_session);
        if (messages.Count > _roundStart)
        {
            messages.RemoveRange(_roundStart, messages.Count - _roundStart);
            _history.SetMessages(_session, messages);
        }
    }

    /// <summary>规范本轮消息：过滤用量与空内容，合并连续助手消息，空回复整轮丢弃。</summary>
    private void NormalizeHistory()
    {
        List<ChatMessage> messages = _history.GetMessages(_session);
        List<ChatMessage> normalized = [];
        foreach (ChatMessage message in messages)
        {
            List<AIContent> contents = [.. message.Contents.Where(content => content is not UsageContent)];
            if (contents.Count == 0)
            {
                continue;
            }

            ChatMessage current = LlmMessageOriginMetadata.Replace(message, contents);
            if (normalized.Count > 0
                && current.Role == ChatRole.Assistant
                && normalized[^1].Role == ChatRole.Assistant)
            {
                ChatMessage previous = normalized[^1];
                normalized[^1] = LlmMessageOriginMetadata.Replace(
                    previous,
                    [.. previous.Contents, .. current.Contents]);
            }
            else
            {
                normalized.Add(current);
            }
        }

        int roundStart = Math.Min(_roundStart, normalized.Count);
        bool hasReply = normalized
            .Skip(roundStart)
            .Any(message => message.Role == ChatRole.Assistant
                && message.Contents.Any(content => content is TextContent or TextReasoningContent));

        if (!hasReply && !_isRestored)
        {
            if (normalized.Count > roundStart)
            {
                normalized.RemoveRange(roundStart, normalized.Count - roundStart);
            }

            _requests.AppendRecord(LlmRecordFormats.Discard, "丢弃", "本轮未计入上下文。", string.Empty, ProcessRecordLevel.Warning);
        }

        _history.SetMessages(_session, normalized);
    }
}

