using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Assistant.Dialogue;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Assistant.Tests.Dialogue;

/// <summary>会话工具清单的文本形态：按行或逗号分隔、保序去重、空清单、非法路径与格式化。</summary>
public sealed class DialogueToolsTests
{
    [Fact(DisplayName = "工具清单按行与逗号分隔并保留顺序去重")]
    public void ParsingSplitsLinesAndCommasAndDeduplicates()
    {
        ErrorOr<IReadOnlyList<ToolPath>> tools = DialogueTools.Parse("file/read\nKuroeInfo, file/write\n\nfile/read\n");

        Assert.Equal(
            [new ToolPath("file/read"), new ToolPath("KuroeInfo"), new ToolPath("file/write")],
            tools.ThrowIfError());
    }

    [Fact(DisplayName = "空文本与全空白解析为空清单，表示不放行任何工具")]
    public void BlankTextIsAnEmptyWhitelist()
    {
        Assert.Empty(DialogueTools.Parse(string.Empty).ThrowIfError());
        Assert.Empty(DialogueTools.Parse(" \n ,\n\t").ThrowIfError());
        Assert.Empty(DialogueTools.Parse((string?)null).ThrowIfError());
        Assert.Empty(DialogueTools.Parse([]).ThrowIfError());
    }

    [Fact(DisplayName = "非法路径一次给出全部错误")]
    public void InvalidPathsAreAllReported()
    {
        ErrorOr<IReadOnlyList<ToolPath>> tools = DialogueTools.Parse("/file\nfile//read\nbad tool\nok");

        Assert.True(tools.IsError);
        Assert.Equal(3, tools.ErrorsOrEmptyList.Count);
        Assert.All(tools.ErrorsOrEmptyList, error => Assert.Equal(DialogueErrorCodes.Tools, error.Code));
        Assert.Contains("不能以 / 开头或结尾", tools.ErrorsOrEmptyList[0].Description, StringComparison.Ordinal);
        Assert.Contains("段不能为空", tools.ErrorsOrEmptyList[1].Description, StringComparison.Ordinal);
        Assert.Contains("bad tool", tools.ErrorsOrEmptyList[2].Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "格式化把工具清单写成每行一个工具路径，并可原样解析回来")]
    public void FormatRoundTrips()
    {
        IReadOnlyList<ToolPath> tools = [new ToolPath("GetLocalTime"), new ToolPath("file/read"), new ToolPath("file/write")];

        string text = DialogueTools.Format(tools);

        Assert.Equal("GetLocalTime\nfile/read\nfile/write", text);
        Assert.Equal(tools, DialogueTools.Parse(text).ThrowIfError());
    }
}
