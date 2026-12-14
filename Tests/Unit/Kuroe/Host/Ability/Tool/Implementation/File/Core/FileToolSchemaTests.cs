using System.Text.Json;
using Kuroe.Host.Ability.Tool.Contract.Shared.Tools;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Implementation.File.Tests;

/// <summary>文件工具 schema：读取为单一原文结构，搜索匹配内容为可选，全部 data 要求基准路径。</summary>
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

    [Fact(DisplayName = "搜索 data 不包含出现次数")]
    public void Search_schema_omits_occurrences()
    {
        JsonElement data = SearchTextTool.Definition.ReturnSchema.Json
            .GetProperty("anyOf")[0]
            .GetProperty("properties")
            .GetProperty("data");

        Assert.False(data.GetProperty("properties").TryGetProperty("occurrences", out _));
    }

    [Fact(DisplayName = "文件工具返回 schema 都要求基准路径")]
    public void File_data_schemas_require_the_base_path()
    {
        ToolDefinition[] definitions =
        [
            ReadFileTool.Definition,
            SearchTextTool.Definition,
            ListDirectoryTool.Definition,
            GetFileInfoTool.Definition,
            WriteFileTool.Definition,
            ReplaceTextTool.Definition,
            MoveFileTool.Definition,
            DeleteFileTool.Definition,
        ];

        foreach (ToolDefinition definition in definitions)
        {
            JsonElement data = definition.ReturnSchema.Json
                .GetProperty("anyOf")[0]
                .GetProperty("properties")
                .GetProperty("data");

            Assert.True(data.GetProperty("properties").TryGetProperty("basePath", out _));
            Assert.Contains("basePath", Strings(data.GetProperty("required")));
        }
    }

    private static string?[] Strings(JsonElement array) =>
        [.. array.EnumerateArray().Select(value => value.GetString())];
}