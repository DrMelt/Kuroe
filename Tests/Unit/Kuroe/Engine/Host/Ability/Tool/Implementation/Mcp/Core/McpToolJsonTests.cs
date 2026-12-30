using System.Text.Json;
using Kuroe.Host.Ability.Tool.Implementation.Mcp.Tool;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Implementation.Mcp.Tests;

/// <summary>MCP 工具 data：内容块与结构化内容序列化，无结构化内容时省略该字段，data schema 描述两种字段。</summary>
public sealed class McpToolJsonTests
{
    [Fact(DisplayName = "内容块与结构化内容按工具 data 序列化")]
    public void PayloadSerializesContentAndStructuredContent()
    {
        IReadOnlyList<JsonElement> content = [JsonDocument.Parse("""{"type":"text","text":"hi"}""").RootElement.Clone()];
        JsonElement structured = JsonDocument.Parse("""{"a":1}""").RootElement.Clone();

        ToolPayload payload = ToolDataJson.Payload(new McpToolData(content, structured), McpToolJson.Default.McpToolData);

        Assert.Equal("text", payload.Data.GetProperty("content")[0].GetProperty("type").GetString());
        Assert.Equal(1, payload.Data.GetProperty("structuredContent").GetProperty("a").GetInt32());
    }

    [Fact(DisplayName = "没有结构化内容时 data 写出 null 结构化内容")]
    public void PayloadWritesNullStructuredContent()
    {
        IReadOnlyList<JsonElement> content = [JsonDocument.Parse("""{"type":"text","text":"hi"}""").RootElement.Clone()];

        ToolPayload payload = ToolDataJson.Payload(new McpToolData(content, null), McpToolJson.Default.McpToolData);

        Assert.Equal(JsonValueKind.Null, payload.Data.GetProperty("structuredContent").ValueKind);
    }

    [Fact(DisplayName = "data schema 描述内容块数组与可空结构化内容")]
    public void DataSchemaDescribesBothFields()
    {
        JsonElement schema = ToolDataSchema.FromType(McpToolJson.Default.McpToolData).Json;

        Assert.Equal("array", schema.GetProperty("properties").GetProperty("content").GetProperty("type").GetString());
        JsonElement structured = schema.GetProperty("properties").GetProperty("structuredContent");
        Assert.Equal(2, structured.GetProperty("type").GetArrayLength());
    }
}
