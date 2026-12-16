using System.Text.Json;
using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Surface.Contract.Tests;

/// <summary>工具调用结果的 JSON 渲染：成功写 data，失败写 errors。</summary>
public sealed class ToolResultTests
{
    [Fact(DisplayName = "渲染成功 envelope")]
    public void RenderWritesSuccessEnvelope()
    {
        ToolPayload payload = TestPayloads.Text("已写入 5 字符。");

        using JsonDocument document = JsonDocument.Parse(
            ToolResult.Render(payload, TimeSpan.FromSeconds(0.82)));

        JsonElement root = document.RootElement;
        Assert.True(root.GetProperty("ok").GetBoolean());
        Assert.Equal(0.82, root.GetProperty("elapsedSeconds").GetDouble());
        Assert.Equal("已写入 5 字符。", root.GetProperty("data").GetProperty("text").GetString());
    }

    [Fact(DisplayName = "渲染失败 envelope")]
    public void RenderWritesFailureEnvelope()
    {
        List<Error> errors =
        [
            Error.Validation(ToolErrorCodes.Argument, "条目缺少字段。"),
            Error.Validation(ToolErrorCodes.Argument, "分支越界。"),
        ];

        using JsonDocument document = JsonDocument.Parse(ToolResult.Render(errors));

        JsonElement root = document.RootElement;
        Assert.False(root.GetProperty("ok").GetBoolean());
        JsonElement items = root.GetProperty("errors");
        Assert.Equal(2, items.GetArrayLength());
        Assert.Equal(ToolErrorCodes.Argument, items[0].GetProperty("code").GetString());
        Assert.Equal("条目缺少字段。", items[0].GetProperty("message").GetString());
    }
}
