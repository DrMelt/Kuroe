using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Kernel.Execution.Contract.Usage;

namespace Kuroe.Host.Ability.Runner.Llm.SessionState;

/// <summary>模型服务调用的观察层：统计请求用量，并把思考与回复写进过程记录。</summary>
internal sealed class ExecutionChatClient(IChatClient inner, IExecutionRequestEntry requests) : DelegatingChatClient(inner)
{
    private volatile ExecutionUsage _usage = ExecutionUsage.None;

    /// <summary>本次执行的模型请求用量与最近一次请求的上下文。</summary>
    internal ExecutionUsage Usage => _usage;

    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        TokenUsage? usage = null;
        _usage = _usage.BeginRequest();
        try
        {
            ChatResponse response = await base.GetResponseAsync(messages, options, cancellationToken).ConfigureAwait(false);
            usage = response.Usage is { } details ? TokenUsageOf(details) : null;
            RecordContent(response, requests);

            return response;
        }
        finally
        {
            _usage = _usage.CompleteRequest(usage);
        }
    }

    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        TokenUsage? usage = null;
        _usage = _usage.BeginRequest();
        try
        {
            await foreach (ChatResponseUpdate update in base
                .GetStreamingResponseAsync(messages, options, cancellationToken)
                .ConfigureAwait(false))
            {
                usage = RecordContent(update, requests) ?? usage;
                yield return update;
            }
        }
        finally
        {
            _usage = _usage.CompleteRequest(usage);
        }
    }

    /// <summary>把本轮回复中的思考与回复内容按种类写进过程记录，其余内容由会话历史承载。</summary>
    private static void RecordContent(ChatResponse response, IExecutionRequestEntry requests)
    {
        foreach (AIContent content in response.Messages.SelectMany(message => message.Contents))
        {
            RecordContent(content, requests);
        }
    }

    /// <summary>把一段流式更新中的用量与内容写入过程记录，返回该段给出的用量。</summary>
    private static TokenUsage? RecordContent(ChatResponseUpdate update, IExecutionRequestEntry requests)
    {
        TokenUsage? usage = null;
        foreach (AIContent content in update.Contents)
        {
            if (content is UsageContent { Details: { } details })
            {
                usage = TokenUsageOf(details);
                continue;
            }

            RecordContent(content, requests);
        }

        return usage;
    }

    /// <summary>把一段内容按种类写进过程记录。</summary>
    private static void RecordContent(AIContent content, IExecutionRequestEntry requests)
    {
        switch (content)
        {
            case TextReasoningContent { Text.Length: > 0 } reasoning:
                requests.AppendContent(LlmRecordFormats.Reasoning, "思考", reasoning.Text);
                requests.ReportProgress("思考");
                break;

            case TextContent { Text.Length: > 0 } text:
                requests.AppendContent(LlmRecordFormats.Reply, "回复", text.Text);
                requests.ReportProgress("输出");
                break;
        }
    }

    /// <summary>把模型侧用量转成执行侧用量，合计缺失时由输入与输出补齐。</summary>
    private static TokenUsage TokenUsageOf(UsageDetails details)
    {
        long? input = details.InputTokenCount;
        long? output = details.OutputTokenCount;

        return new TokenUsage(
            input,
            output,
            details.TotalTokenCount ?? (input is { } inputCount && output is { } outputCount
                ? inputCount + outputCount
                : null),
            details.CachedInputTokenCount,
            details.ReasoningTokenCount);
    }
}