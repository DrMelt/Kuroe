using System.Text.Json;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Implementation.File.Tests;

/// <summary>读取文件 schema 为单一原文结构，搜索 data 的匹配内容字段为可选。</summary>
public sealed class FileToolSchemaTests
{
    [Fact(DisplayName = "读取文件 schema 只包含原文结构")]
    public void Read_schema_has_raw_fields()
    {
        JsonElement data = ReadFileTool.Definition.ReturnSchema.Json
            .GetProperty("anyOf")[0]
            .GetProperty("properties")
            .GetProperty("data");
        JsonElement properties = data.GetProperty("properties");

        Assert.True(properties.TryGetProperty("from", out _));
        Assert.True(properties.TryGetProperty("to", out _));
        Assert.True(properties.TryGetProperty("toBeyondEnd", out _));
        Assert.True(properties.TryGetProperty("text", out _));
        Assert.False(properties.TryGetProperty("lines", out _));
        string?[] required = Strings(data.GetProperty("required"));

        Assert.Contains("to", required);
        Assert.Contains("text", required);
    }

    [Fact(DisplayName = "搜索 schema 把匹配内容字段生成为可选")]
    public void Search_schema_makes_match_text_fields_optional()
    {
        JsonElement data = SearchTextTool.Definition.ReturnSchema.Json
            .GetProperty("anyOf")[0]
            .GetProperty("properties")
            .GetProperty("data");
        JsonElement match = data.GetProperty("properties")
            .GetProperty("matches")
            .GetProperty("items");
        string?[] required = Strings(match.GetProperty("required"));

        Assert.True(match.GetProperty("properties").TryGetProperty("text", out _));
        Assert.True(match.GetProperty("properties").TryGetProperty("length", out _));
        Assert.True(match.GetProperty("properties").TryGetProperty("truncated", out _));
        Assert.DoesNotContain("text", required);
        Assert.DoesNotContain("length", required);
        Assert.DoesNotContain("truncated", required);
        Assert.Contains("path", required);
        Assert.Contains("line", required);
        Assert.Contains("offset", required);
        Assert.Contains("endLine", required);
        Assert.Contains("endOffset", required);
    }

    private static string?[] Strings(JsonElement array) =>
        [.. array.EnumerateArray().Select(value => value.GetString())];
}