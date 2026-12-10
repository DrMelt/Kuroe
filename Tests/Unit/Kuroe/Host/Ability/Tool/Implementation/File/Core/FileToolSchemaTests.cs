using System.Text.Json;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Implementation.File.Tests;

/// <summary>读取文件的两类 data 各自生成分支 schema。</summary>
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

    private static string?[] Strings(JsonElement array) =>
        [.. array.EnumerateArray().Select(value => value.GetString())];
}