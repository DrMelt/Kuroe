using System.Text.Json;
using Kuroe.Host.Ability.Tool.Contract.Shared.Arguments;
using Kuroe.Host.Platform.Configuration;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Implementation.KuroeInfo.Tests;

/// <summary>配置查询工具：用户层文件、各节设置项与来源标记。</summary>
public sealed class SettingsKuroeInfoToolTests
{
    [Fact(DisplayName = "描述渲染分节与来源标记")]
    public void Describe_renders_sections_and_source_marks()
    {
        SettingsKuroeInfoTool tool = new(new FakeSettings());

        JsonElement data = Assert.Single(tool.Functions)
            .Invoke(new ToolCallArguments(new Dictionary<string, object?>())).Value.Data;

        Assert.Equal("settings.json", data.GetProperty("userSettingsFile").GetString());
        JsonElement section = Assert.Single(data.GetProperty("sections").EnumerateArray());
        Assert.Equal("运行", section.GetProperty("name").GetString());
        JsonElement entry = Assert.Single(section.GetProperty("entries").EnumerateArray());
        Assert.Equal("模型", entry.GetProperty("name").GetString());
        Assert.Equal("fake", entry.GetProperty("value").GetString());
        Assert.True(entry.GetProperty("fromUserLayer").GetBoolean());
    }

    private sealed class FakeSettings : ISettingsView
    {
        public string UserSettingsFile => "settings.json";

        public IReadOnlyList<SettingSection> Sections =>
        [
            new SettingSection("运行", [new SettingEntry("Runtime.Model", "模型", "fake", true)]),
        ];
    }
}
