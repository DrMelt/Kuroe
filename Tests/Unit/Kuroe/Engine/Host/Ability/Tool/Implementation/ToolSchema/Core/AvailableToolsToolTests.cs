using System.Text.Json;
using Kuroe.Host.Ability.Tool.Surface.Contract.Argument;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Implementation.ToolSchema.Tests;

/// <summary>工具清单查询：按本轮可用定义列出路径、调用名、说明与输入参数名。</summary>
public sealed class AvailableToolsToolTests
{
    private static readonly ToolDefinition Read = new(
        new ToolPath("file/read/ReadFile"),
        "读取文件",
        ToolInputSchema.FromJson("""{"type":"object","properties":{"path":{"type":"string"},"start":{"type":"integer"}}}"""))
    {
        ReturnSchema = ToolReturnSchema.Empty,
    };

    [Fact(DisplayName = "列出可用工具的路径、调用名、说明与参数名")]
    public void ListsAvailableToolsWithPathCallNameDescriptionAndParameters()
    {
        AvailableToolsTool tool = new([Read]);

        JsonElement data = Call(tool.Function);

        JsonElement listed = Assert.Single(data.GetProperty("tools").EnumerateArray());
        Assert.Equal("file/read/ReadFile", listed.GetProperty("path").GetString());
        Assert.Equal("file_read_ReadFile", listed.GetProperty("callName").GetString());
        Assert.Equal("读取文件", listed.GetProperty("description").GetString());
        Assert.Equal(["path", "start"], listed.GetProperty("parameters").EnumerateArray().Select(item => item.GetString()));
    }

    [Fact(DisplayName = "没有可用工具时返回空清单")]
    public void ReturnsAnEmptyListWhenNoToolsAreAvailable()
    {
        AvailableToolsTool tool = new([]);

        JsonElement data = Call(tool.Function);

        Assert.Empty(data.GetProperty("tools").EnumerateArray());
    }

    private static JsonElement Call(ToolFunction function) =>
        function.Invoke(new ToolCallArguments(new Dictionary<string, object?>())).Value.Data;
}
