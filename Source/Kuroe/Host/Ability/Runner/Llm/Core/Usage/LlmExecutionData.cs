using System.Text.Json;
using System.Text.Json.Serialization;
using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Serialization.Contract;

namespace Kuroe.Host.Ability.Runner.Llm.Usage;

/// <summary>Llm 执行器的自定义数据：本次执行的模型请求用量。</summary>
public static class LlmExecutionData
{
    /// <summary>自定义数据格式名。</summary>
    public const string Format = "llm.execution.data.v1";

    /// <summary>把执行用量写成 Llm 自定义数据。</summary>
    public static ExecutionPayload Encode(ExecutionUsage usage) =>
        LlmExecutionDataCodec.Encode(usage);

    /// <summary>从 Llm 自定义数据读回执行用量。</summary>
    public static ExecutionUsage Decode(ExecutionPayload data) =>
        LlmExecutionDataCodec.Decode(data);
}

/// <summary>Llm 执行数据的负载形状：请求次数、未返回用量的请求数、token 与上下文。</summary>
internal sealed record LlmExecutionDataPayload(
    int RequestCount,
    int RequestsWithoutUsage,
    LlmTokenUsagePayload Tokens,
    long? ContextTokens);

/// <summary>Llm token 用量的负载形状。</summary>
internal sealed record LlmTokenUsagePayload(
    long? Input,
    long? Output,
    long? Total,
    long? CachedInput,
    long? Reasoning);

/// <summary>Llm 执行数据的编解码。</summary>
internal static class LlmExecutionDataCodec
{
    /// <summary>把执行用量写成执行器自定义数据。</summary>
    internal static ExecutionPayload Encode(ExecutionUsage usage) =>
        new(
            LlmExecutionData.Format,
            JsonSerializer.Serialize(
                new LlmExecutionDataPayload(
                    usage.RequestCount,
                    usage.RequestsWithoutUsage,
                    new LlmTokenUsagePayload(
                        usage.Tokens.Input,
                        usage.Tokens.Output,
                        usage.Tokens.Total,
                        usage.Tokens.CachedInput,
                        usage.Tokens.Reasoning),
                    usage.ContextTokens),
                LlmExecutionDataJson.WriteOptions.GetTypeInfo(typeof(LlmExecutionDataPayload))));

    /// <summary>从执行器自定义数据读回执行用量。</summary>
    internal static ExecutionUsage Decode(ExecutionPayload data)
    {
        if (data.Format != LlmExecutionData.Format)
        {
            throw new FormatException($"不支持的 Llm 执行数据格式 {data.Format}。");
        }

        LlmExecutionDataPayload payload = JsonSerializer.Deserialize(
            data.Payload,
            LlmExecutionDataJson.Default.LlmExecutionDataPayload)
            ?? throw new FormatException("Llm 执行数据为空。");

        if (payload.Tokens is not { } tokens)
        {
            throw new FormatException("Llm 执行数据缺少 token 用量。");
        }

        return new ExecutionUsage(
            payload.RequestCount,
            payload.RequestsWithoutUsage,
            new TokenUsage(tokens.Input, tokens.Output, tokens.Total, tokens.CachedInput, tokens.Reasoning))
        {
            ContextTokens = payload.ContextTokens,
        };
    }
}

/// <summary>Llm 执行数据的 JSON 绑定。</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(LlmExecutionDataPayload))]
internal sealed partial class LlmExecutionDataJson : JsonSerializerContext
{
    private static readonly Lazy<JsonSerializerOptions> LazyWrite = new(static () => JsonWriting.For(Default!.Options));

    /// <summary>写侧选项。</summary>
    internal static JsonSerializerOptions WriteOptions => LazyWrite.Value;
}
