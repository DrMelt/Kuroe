using System.CommandLine;
using Xunit;

namespace Kuroe.Cli.Tests;

/// <summary>命令树的解析规则。</summary>
public sealed class CliCommandLineTests
{
    [Fact(DisplayName = "已知命令解析成功")]
    public void KnownCommandsParse()
    {
        Assert.Empty(Build().Parse(["flow", "show", "默认"]).Errors);
        Assert.Empty(Build().Parse(["run", "--flow", "默认", "--input", "目标=目标"]).Errors);
        Assert.Empty(Build().Parse(["model", "use", "gpt"]).Errors);
        Assert.Empty(Build().Parse(["config", "set", "Runtime:LogLevel", "Debug"]).Errors);
    }

    [Fact(DisplayName = "示例命令解析成功")]
    public void ExampleCommandsParse()
    {
        Assert.Empty(Build().Parse(["example"]).Errors);
        Assert.Empty(Build().Parse(["example", "list"]).Errors);
        Assert.Empty(Build().Parse(["example", "add", "快速开始"]).Errors);
    }

    [Fact(DisplayName = "提供方凭据参数可选")]
    public void ProviderCredentialArgumentIsOptional()
    {
        Assert.Empty(Build().Parse(["provider", "add", "p", "https://example.invalid/v1"]).Errors);
        Assert.Empty(Build().Parse(["provider", "key", "p"]).Errors);
    }

    [Fact(DisplayName = "模型添加接受可选的提供方模型名")]
    public void ModelAddAcceptsAnOptionalProviderModelName()
    {
        Assert.Empty(Build().Parse(["model", "add", "alias", "p"]).Errors);
        Assert.Empty(Build().Parse(["model", "add", "alias", "p", "upstream"]).Errors);
    }

    [Fact(DisplayName = "重复输入选项解析")]
    public void RepeatedInputOptionsParse()
    {
        ParseResult result = Build().Parse(
            ["run", "--flow", "默认", "--input", "目标=一", "--input", "风格=二"]);

        Assert.Empty(result.Errors);
    }

    [Fact(DisplayName = "缺少流程选项是解析错误")]
    public void MissingFlowOptionIsAParseError()
    {
        Assert.NotEmpty(Build().Parse(["run", "目标"]).Errors);
    }

    [Fact(DisplayName = "助手命令不可用")]
    public void AssistantCommandIsNotAvailable()
    {
        Assert.NotEmpty(Build().Parse(["ask", "你好"]).Errors);
    }

    [Theory(DisplayName = "等待节点选项按命令行规则报错")]
    [InlineData("--answer", Label = "回答长选项")]
    [InlineData("--answer=背景", Label = "带值回答长选项")]
    [InlineData("-a", Label = "回答短选项")]
    [InlineData("--approve", Label = "批准长选项")]
    [InlineData("-y", Label = "批准短选项")]
    public void WaitingNodeOptionsReportTheCliRule(string token)
    {
        List<string> args = ["run", "--flow", "默认", token];
        if (!token.Contains('='))
        {
            args.Add("背景");
        }

        ParseResult result = Build().Parse([.. args]);

        Assert.Contains(result.Errors,
            error => error.Message.Contains("run 不接受 --answer 或 --approve", StringComparison.Ordinal));
    }

    [Theory(DisplayName = "等待节点选项缺值被拒绝")]
    [InlineData("--answer", Label = "回答长选项")]
    [InlineData("--approve", Label = "批准长选项")]
    public void WaitingNodeOptionWithoutValueIsRejected(string token)
    {
        ParseResult result = Build().Parse(["run", "--flow", "默认", token]);

        Assert.NotEmpty(result.Errors);
    }

    [Theory(DisplayName = "输入文本可以写成选项形状的值")]
    [InlineData("--answer", Label = "回答长选项")]
    [InlineData("-a", Label = "回答短选项")]
    [InlineData("--approve", Label = "批准长选项")]
    [InlineData("-y", Label = "批准短选项")]
    public void OptionShapedValuesAreInputText(string token)
    {
        ParseResult result = Build().Parse(["run", "--flow", "默认", "--input", $"目标={token}"]);

        Assert.Empty(result.Errors);
    }

    [Fact(DisplayName = "工作目录选项递归生效")]
    public void WorkDirectoryOptionIsRecursive()
    {
        RootCommand root = Build();
        ParseResult result = root.Parse(["flow", "list", "-d", "workspace"]);

        Assert.Empty(result.Errors);
        Assert.Equal("workspace", result.GetValue(root.Options.OfType<Option<string?>>().Single()));
    }

    private static RootCommand Build()
    {
        CliApplication application = new(
            new StringWriter(),
            new StringWriter(),
            _ => throw new InvalidOperationException("解析测试不装配会话。"));

        return CliCommandLine.Build(application);
    }
}