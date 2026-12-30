using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using ErrorOr;
using Kuroe.Host.Ability.Runner.Llm.SessionState;
using Kuroe.Host.Ability.Runner.Llm.Tool;
using Kuroe.Host.Ability.Tool.Surface.Contract.Argument;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Kernel.Execution.Contract.Data;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace Kuroe.Host.Ability.Runner.Llm.Conversation;

/// <summary>Llm 会话历史的读取入口。读取只反序列化会话载荷，不接触模型客户端。</summary>
public sealed class LlmConversationReader : ILlmConversationReader
{
    private readonly Dictionary<string, string> _toolPaths;

    /// <summary>按工具定义建立读取入口，把模型调用名还原为工具路径。</summary>
    /// <param name="tools">当前装配的工具集合。</param>
    public LlmConversationReader(ToolSet tools)
    {
        ArgumentNullException.ThrowIfNull(tools);
        _toolPaths = [];
        foreach (ToolDefinition definition in tools.Definitions)
        {
            _toolPaths.TryAdd(definition.Path.CallName.Value, definition.Path.Value);
        }
    }

    /// <inheritdoc/>
    public ExecutionPayload? RestorePayload(ExecutionData data) => data.Find(AgentSessionCodec.Format);

    /// <inheritdoc/>
    public async Task<ErrorOr<LlmConversation>> ReadAsync(
        ExecutionPayload restore,
        CancellationToken cancellationToken = default)
    {
        try
        {
            LlmAgentSessionPayload payload = AgentSessionCodec.Decode(restore);
            InMemoryChatHistoryProvider provider = new(new InMemoryChatHistoryProviderOptions());
            ChatClientAgent agent = SessionFactory.CreateAgent(
                new UnavailableChatClient(),
                provider,
                systemPrompt: null,
                functions: []);
            AgentSession session = await AgentSessionCodec
                .RestoreAsync(agent, payload, cancellationToken)
                .ConfigureAwait(false);

            return session.TryGetInMemoryChatHistory(out List<ChatMessage>? messages) && messages is not null
                ? ConversationOf(messages, payload.ToolPaths)
                : LlmConversation.Empty;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return Error.Failure(LlmErrorCodes.Conversation, $"会话历史不可读：{ex.Message}");
        }
    }

    /// <summary>把 MAF 消息转为会话消息，保留内容种类、顺序与工具调用信息，不做展示过滤。</summary>
    private LlmConversation ConversationOf(
        IReadOnlyList<ChatMessage> messages,
        IReadOnlyDictionary<string, string>? payloadToolPaths)
    {
        List<LlmMessage> converted = [];
        foreach (ChatMessage message in messages)
        {
            List<LlmContentPart> parts = [];
            foreach (AIContent content in message.Contents)
            {
                switch (content)
                {
                    case TextContent text:
                        parts.Add(new LlmContentPart.Text(text.Text ?? string.Empty));
                        break;

                    case TextReasoningContent reasoning:
                        parts.Add(new LlmContentPart.Reasoning(reasoning.Text ?? string.Empty));
                        break;

                    case FunctionCallContent call:
                        parts.Add(new LlmContentPart.ToolCall(
                            new ToolName(DisplayNameOf(call.Name ?? string.Empty, payloadToolPaths)),
                            ArgumentsText(call.Arguments),
                            new LlmToolCallId(call.CallId)));
                        break;

                    case FunctionResultContent result:
                        parts.Add(new LlmContentPart.ToolResult(
                            new LlmToolCallId(result.CallId),
                            result.Result?.ToString() ?? string.Empty));
                        break;

                    case UsageContent:
                        break;

                    default:
                        parts.Add(new LlmContentPart.Other());
                        break;
                }
            }

            if (parts.Count > 0)
            {
                converted.Add(new LlmMessage(
                    RoleOf(message.Role),
                    parts,
                    LlmMessageOriginMetadata.Read(message)));
            }
        }

        return new LlmConversation(converted);
    }

    /// <summary>把模型调用名还原为工具路径：优先取载荷里的动态映射，其次取启动期工具目录，都没有时保留原文。</summary>
    private string DisplayNameOf(string callName, IReadOnlyDictionary<string, string>? payloadToolPaths)
    {
        if (payloadToolPaths is not null && payloadToolPaths.TryGetValue(callName, out string? dynamicPath))
        {
            return dynamicPath;
        }

        return _toolPaths.TryGetValue(callName, out string? path) ? path : callName;
    }

    /// <summary>工具实参写成 JSON 文本，无参时为空对象。</summary>
    private static string ArgumentsText(IDictionary<string, object?>? arguments)
    {
        using MemoryStream buffer = new();
        using (Utf8JsonWriter writer = new(buffer, new JsonWriterOptions
        {
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }))
        {
            if (arguments is null)
            {
                writer.WriteStartObject();
                writer.WriteEndObject();
            }
            else
            {
                ToolJsonText.WriteValue(writer, arguments);
            }
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    private static LlmMessageRole RoleOf(ChatRole role)
    {
        if (role == ChatRole.User)
        {
            return LlmMessageRole.User;
        }

        if (role == ChatRole.Assistant)
        {
            return LlmMessageRole.Assistant;
        }

        if (role == ChatRole.System)
        {
            return LlmMessageRole.System;
        }

        return role == ChatRole.Tool ? LlmMessageRole.Tool : LlmMessageRole.Other;
    }
}
