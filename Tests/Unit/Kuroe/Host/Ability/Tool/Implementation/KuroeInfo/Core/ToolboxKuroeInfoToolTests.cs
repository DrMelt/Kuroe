using System.Text.Json;
using Kuroe.Host.Ability.Tool.Contract.Shared.Arguments;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Implementation.KuroeInfo.Tests;

/// <summary>工具面查询工具：放行前缀与未配置命令工具的提示。</summary>
public sealed class ToolboxKuroeInfoToolTests
{
    [Fact(DisplayName = "描述列出对话模式与空命令工具提示")]
    public void Describe_lists_the_dialogue_modes_and_the_empty_command_tools_hint()
    {
        ToolboxKuroeInfoTool tool = new(
            [
                new DialogueToolGroup("只读", [new ToolPath("file/read"), new ToolPath("git/read")]),
                new DialogueToolGroup("更改", [new ToolPath("file/read"), new ToolPath("file/write")]),
            ],
            []);

        JsonElement data = Assert.Single(tool.Functions)
            .Invoke(new ToolCallArguments(new Dictionary<string, object?>())).Value.Data;

        JsonElement readOnly = data.GetProperty("dialogueGroups").EnumerateArray().First();
        Assert.Equal("只读", readOnly.GetProperty("name").GetString());
        Assert.Equal(["file/read", "git/read"],
            readOnly.GetProperty("tools").EnumerateArray().Select(item => item.GetString()));
        Assert.Empty(data.GetProperty("configuredTools").EnumerateArray());
    }
}
