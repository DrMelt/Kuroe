using System.Text.Json;
using Kuroe.Host.Ability.Tool.Surface.Contract.Argument;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Implementation.ToolSchema.Tests;

/// <summary>工具返回 schema 查询：按路径或模型调用名返回指定工具的返回 schema。</summary>
public sealed class SchemaToolTests
{
    private static readonly ToolDefinition Read = new(new ToolPath("file/read/ReadFile"), "读取文件", ToolInputSchema.Empty)
    {
        ReturnSchema = ToolReturnSchema.Empty,
    };

    [Fact(DisplayName = "按工具路径与模型调用名返回 schema")]
    public void ReturnsTheReturnSchemaByPathAndCallName()
    {
        SchemaTool tool = new([Read]);

        foreach (string name in new[] { "file/read/ReadFile", "file_read_ReadFile" })
        {
            JsonElement data = Call(tool.Function, name);
            Assert.Equal("file/read/ReadFile", data.GetProperty("tool").GetString());
            Assert.Equal(2, data.GetProperty("returnSchema").GetProperty("anyOf").GetArrayLength());
        }
    }

    [Fact(DisplayName = "未知或空工具名被拒绝")]
    public void UnknownOrEmptyToolNamesAreRejected()
    {
        SchemaTool tool = new([Read]);

        Assert.Contains("工具名不能为空", CallError(tool.Function, " "), StringComparison.Ordinal);
        Assert.Contains("找不到本执行可用的工具 missing", CallError(tool.Function, "missing"), StringComparison.Ordinal);
    }

    private static JsonElement Call(ToolFunction function, string name) =>
        function.Invoke(new ToolCallArguments(new Dictionary<string, object?> { ["tool"] = name })).Value.Data;

    private static string CallError(ToolFunction function, string name) =>
        function.Invoke(new ToolCallArguments(new Dictionary<string, object?> { ["tool"] = name }))
            .FirstError.Description;
}
