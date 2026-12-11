using System.Text.Json;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Implementation.File.Tests;

/// <summary>读取文件的两类 data 各自生成分支 schema，搜索 data 的匹配内容字段为可选。</summary>
public sealed class FileToolSchemaTests
{
    [Fact(DisplayName = "读取文件 schema 区分原文与按行分支")]
    public void Read_schema_has_raw_and_lines_branches()
    {
        JsonElement data = ReadFileTool.Definition.ReturnSchema.Json
            .GetProperty("anyOf")[0]
            .GetProperty("properties")
            .GetProperty("data");
        JsonElement branches = data.GetProperty("anyOf");

        Assert.Equal(2, branches.GetArrayLength());
        Assert.True(branches[0].GetProperty("properties").TryGetProperty("text", out _));
        Assert.True(branches[1].GetProperty("properties").TryGetProperty("lines", out _));
        Assert.Contains("text", Strings(branches[0].GetProperty("required")));
        Assert.Contains("lines", Strings(branches[1].GetProperty("required")));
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