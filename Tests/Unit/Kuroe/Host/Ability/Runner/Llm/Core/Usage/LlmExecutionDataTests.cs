using Kuroe.Host.Ability.Runner.Llm.Usage;
using Kuroe.Kernel.Execution.Contract.Data;
using Xunit;

namespace Kuroe.Host.Ability.Runner.Llm.Tests.Usage;

/// <summary>Llm 执行自定义数据的编解码：用量往返、格式校验与缺失字段拒绝。</summary>
public sealed class LlmExecutionDataTests
{
    [Fact(DisplayName = "执行用量以 Llm 自定义数据往返")]
    public void UsageRoundTripsThroughLlmCustomData()
    {
        ExecutionUsage usage = new(2, 1, new TokenUsage(30, 8, 38, 4, 2))
        {
            ContextTokens = 12,
        };

        ExecutionPayload data = LlmExecutionData.Encode(usage);
        ExecutionUsage decoded = LlmExecutionData.Decode(data);

        Assert.Equal(LlmExecutionData.Format, data.Format);
        Assert.Equal(usage, decoded);
    }

    [Fact(DisplayName = "其它格式按格式错误拒绝")]
    public void AnotherFormatIsRejected()
    {
        ExecutionPayload data = new("other.execution.data.v1", "{}");

        Assert.Throws<FormatException>(() => LlmExecutionData.Decode(data));
    }

    [Fact(DisplayName = "缺少 token 用量按格式错误拒绝")]
    public void MissingTokensAreRejected()
    {
        ExecutionPayload data = new(
            LlmExecutionData.Format,
            """{"requestCount":1,"requestsWithoutUsage":0}""");

        Assert.Throws<FormatException>(() => LlmExecutionData.Decode(data));
    }

    [Fact(DisplayName = "负载不是 JSON 按格式错误拒绝")]
    public void UnreadablePayloadIsRejected()
    {
        ExecutionPayload data = new(LlmExecutionData.Format, "不是 JSON");

        Assert.Throws<System.Text.Json.JsonException>(() => LlmExecutionData.Decode(data));
    }
}
