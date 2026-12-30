using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Agents.AI;
using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Restore;
using Kuroe.Kernel.Serialization.Contract;

namespace Kuroe.Host.Ability.Runner.Llm.SessionState;

/// <summary>一次执行的 MAF 会话快照与执行使用的模型；动态工具存在时附带模型调用名到工具路径的映射。</summary>
internal sealed record LlmAgentSessionPayload(
    string Model,
    JsonElement Session,
    IReadOnlyDictionary<string, string>? ToolPaths = null) : IExecutionRestoreData;

/// <summary>MAF 会话快照的编解码。</summary>
internal static class AgentSessionCodec
{
    /// <summary>当前会话恢复载荷的格式名。</summary>
    internal const string Format = "llm.agent.session.v1";

    /// <summary>把会话写成执行记录中的恢复负载。</summary>
    internal static ExecutionPayload Encode(LlmAgentSessionPayload payload) =>
        new(
            Format,
            JsonSerializer.Serialize(
                payload,
                LlmAgentSessionPayloadJson.WriteOptions.GetTypeInfo(typeof(LlmAgentSessionPayload))));

    /// <summary>生成项目控制的会话负载，会话快照由 MAF 负责。</summary>
    internal static async Task<LlmAgentSessionPayload> CaptureAsync(
        AIAgent agent,
        AgentSession session,
        string model,
        CancellationToken cancellationToken,
        IReadOnlyDictionary<string, string>? toolPaths = null)
    {
        JsonElement serialized = await agent
            .SerializeSessionAsync(session, null, cancellationToken)
            .ConfigureAwait(false);

        return new LlmAgentSessionPayload(model, serialized.Clone(), toolPaths);
    }

    /// <summary>从执行记录中的恢复负载读回。</summary>
    internal static LlmAgentSessionPayload Decode(ExecutionPayload data)
    {
        if (data.Format != Format)
        {
            throw new FormatException($"不支持的会话恢复载荷格式 {data.Format}。");
        }

        LlmAgentSessionPayload payload = JsonSerializer.Deserialize(
            data.Payload,
            LlmAgentSessionPayloadJson.Default.LlmAgentSessionPayload)
            ?? throw new FormatException("会话恢复载荷为空。");

        if (string.IsNullOrWhiteSpace(payload.Model))
        {
            throw new FormatException("会话恢复载荷缺少模型。");
        }

        if (payload.Session.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException("会话恢复载荷缺少会话状态。");
        }

        return payload;
    }

    /// <summary>从会话负载恢复 MAF 会话。</summary>
    internal static async Task<AgentSession> RestoreAsync(
        AIAgent agent,
        LlmAgentSessionPayload payload,
        CancellationToken cancellationToken) =>
        await agent
            .DeserializeSessionAsync(payload.Session, null, cancellationToken)
            .ConfigureAwait(false);
}

/// <summary>会话恢复负载的 JSON 绑定。</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(LlmAgentSessionPayload))]
internal sealed partial class LlmAgentSessionPayloadJson : JsonSerializerContext
{
    private static readonly Lazy<JsonSerializerOptions> LazyWrite = new(static () => JsonWriting.For(Default));

    /// <summary>写侧选项。</summary>
    internal static JsonSerializerOptions WriteOptions => LazyWrite.Value;
}