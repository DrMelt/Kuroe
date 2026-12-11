using System.CommandLine;
using Xunit;

namespace Kuroe.Cli.Tests;

/// <summary>命令树的解析规则。</summary>
public sealed class CliCommandLineTests
{
    [Fact(DisplayName = "已知命令解析成功")]
    public void Known_commands_parse()
    {
        Assert.Empty(Build().Parse(["flow", "show", "默认"]).Errors);
        Assert.Empty(Build().Parse(["run", "--flow", "默认", "--input", "目标=目标"]).Errors);
        Assert.Empty(Build().Parse(["model", "use", "gpt"]).Errors);
        Assert.Empty(Build().Parse(["config", "set", "Runtime:LogLevel", "Debug"]).Errors);
    }

    [Fact(DisplayName = "示例命令解析成功")]
    public void Example_commands_parse()
    {
        Assert.Empty(Build().Parse(["example"]).Errors);
        Assert.Empty(Build().Parse(["example", "list"]).Errors);
        Assert.Empty(Build().Parse(["example", "add", "快速开始"]).Errors);
    }

    [Fact(DisplayName = "提供方凭据参数可选")]
    public void Provider_credential_argument_is_optional()
    {
        Assert.Empty(Build().Parse(["provider", "add", "p", "https://example.invalid/v1"]).Errors);
        Assert.Empty(Build().Parse(["provider", "key", "p"]).Errors);
    }

    [Fact(DisplayName = "模型添加接受可选的提供方模型名")]
    public void Model_add_accepts_an_optional_provider_model_name()
    {
        Assert.Empty(Build().Parse(["model", "add", "alias", "p"]).Errors);
        Assert.Empty(Build().Parse(["model", "add", "alias", "p", "upstream"]).Errors);
    }

    [Fact(DisplayName = "重复输入选项解析")]
    public void Repeated_input_options_parse()
    {
        ParseResult result = Build().Parse(
            ["run", "--flow", "默认", "--input", "目标=一", "--input", "风格=二"]);

        Assert.Empty(result.Errors);
    }

    [Fact(DisplayName = "缺少流程选项是解析错误")]
    public void Missing_flow_option_is_a_parse_error()
    {
        Assert.NotEmpty(Build().Parse(["run", "目标"]).Errors);
    }

    [Fact(DisplayName = "助手命令不可用")]
    public void Assistant_command_is_not_available()
    {
        Assert.NotEmpty(Build().Parse(["ask", "你好"]).Errors);
    }

    [Theory]
    [InlineData("--answer", Label = "回答长选项")]
    [InlineData("--answer=背景", Label = "带值回答长选项")]
    [InlineData("-a", Label = "回答短选项")]
    [InlineData("--approve", Label = "批准长选项")]
    [InlineData("-y", Label = "批准短选项")]
    public void Waiting_node_options_report_the_cli_rule(string token)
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

    [Theory]
    [InlineData("--answer", Label = "回答长选项")]
    [InlineData("--approve", Label = "批准长选项")]
    public void Waiting_node_option_without_value_is_rejected(string token)
    {
        ParseResult result = Build().Parse(["run", "--flow", "默认", token]);

        Assert.NotEmpty(result.Errors);
    }

    [Theory]
    [InlineData("--answer", Label = "回答长选项")]
    [InlineData("-a", Label = "回答短选项")]
    [InlineData("--approve", Label = "批准长选项")]
    [InlineData("-y", Label = "批准短选项")]
    public void Option_shaped_values_are_input_text(string token)
    {
        ParseResult result = Build().Parse(["run", "--flow", "默认", "--input", $"目标={token}"]);

        Assert.Empty(result.Errors);
    }

    [Fact(DisplayName = "工作目录选项递归生效")]
    public void Work_directory_option_is_recursive()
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