using System.Text.Json;
using Microsoft.Extensions.AI;

namespace Kuroe.Host.Ability.Runner.Llm.Conversation;

/// <summary>会话消息来源的存储标记：随 MAF 消息的附加属性进入恢复数据，读取时还原为来源枚举。</summary>
internal static class LlmMessageOriginMetadata
{
    private const string Key = "kuroe.llm.origin";
    private const string InputValue = "input";
    private const string RuntimeValue = "runtime";

    /// <summary>给消息标上来源，没有来源时清除标记。</summary>
    internal static ChatMessage Mark(ChatMessage message, LlmMessageOrigin origin)
    {
        AdditionalPropertiesDictionary properties = message.AdditionalProperties?.Clone() ?? [];
        switch (origin)
        {
            case LlmMessageOrigin.Input:
                properties[Key] = InputValue;
                break;

            case LlmMessageOrigin.Runtime:
                properties[Key] = RuntimeValue;
                break;

            default:
                properties.Remove(Key);
                break;
        }

        message.AdditionalProperties = properties.Count == 0 ? null : properties;

        return message;
    }

    /// <summary>读取消息来源，没有标记或取值无法识别时为空来源。</summary>
    internal static LlmMessageOrigin Read(ChatMessage message)
    {
        if (message.AdditionalProperties is not { } properties
            || !properties.TryGetValue(Key, out object? value))
        {
            return LlmMessageOrigin.None;
        }

        string? text = value switch
        {
            string direct => direct,
            JsonElement { ValueKind: JsonValueKind.String } element => element.GetString(),
            _ => null,
        };

        return text switch
        {
            InputValue => LlmMessageOrigin.Input,
            RuntimeValue => LlmMessageOrigin.Runtime,
            _ => LlmMessageOrigin.None,
        };
    }

    /// <summary>替换消息内容并保留身份、时间与附加属性等元数据。</summary>
    internal static ChatMessage Replace(ChatMessage source, IReadOnlyList<AIContent> contents) =>
        new(source.Role, [.. contents])
        {
            AuthorName = source.AuthorName,
            CreatedAt = source.CreatedAt,
            MessageId = source.MessageId,
            AdditionalProperties = source.AdditionalProperties?.Clone(),
        };
}
