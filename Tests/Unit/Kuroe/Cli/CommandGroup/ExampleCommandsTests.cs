using Kuroe.Cli.CommandGroup;
using Kuroe.Host.FlowIntegration.Example;
using Kuroe.Cli.Tests.Support;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Cli.Tests.CommandGroup;

/// <summary>example 命令：只在配置目录不存在时创建示例文件。</summary>
public sealed class ExampleCommandsTests
{
    [Fact(DisplayName = "示例创建流程文件与宿主开始输入表")]
    public async Task ExampleAddCreatesBothFiles()
    {
        await using CliEnvironment environment = CliEnvironment.CreateEmpty();
        StringWriter output = new();
        StringWriter error = new();

        int code = new ExampleCommands(environment.Session, new CliOutput(output, error)).Add("快速开始");

        Assert.Equal(ExitCodes.Success, code);
        Assert.True(environment.Files.FileExists(FlowFile(environment)));
        Assert.True(environment.Files.FileExists(HostInputsFile(environment)));
        Assert.Contains(FlowFile(environment), output.ToString(), StringComparison.Ordinal);
        Assert.Contains(HostInputsFile(environment), output.ToString(), StringComparison.Ordinal);
        Assert.Empty(error.ToString());
        Assert.Contains(environment.Session.Templates.All(), flow => flow.Name == "快速开始");
    }

    [Fact(DisplayName = "示例创建后再次装配同时出现图流程与 MAF 流程")]
    public async Task ExampleAddRegistersBothImplementations()
    {
        await using CliEnvironment environment = CliEnvironment.CreateEmpty();
        StringWriter output = new();
        StringWriter error = new();
        Assert.Equal(
            ExitCodes.Success,
            new ExampleCommands(environment.Session, new CliOutput(output, error)).Add("快速开始"));

        await using CliSession reopened = environment.OpenSession();

        Assert.Equal(2, reopened.Templates.FindAll(new FlowName("快速开始")).Count);
    }

    [Fact(DisplayName = "配置目录存在时示例创建失败")]
    public async Task ExampleAddFailsWhenTheConfigDirectoryExists()
    {
        await using CliEnvironment environment = CliEnvironment.Create(CliFlows.Done);
        StringWriter output = new();
        StringWriter error = new();

        int code = new ExampleCommands(environment.Session, new CliOutput(output, error)).Add("快速开始");

        Assert.Equal(ExitCodes.Failure, code);
        Assert.Contains(FlowExampleErrorCodes.ConfigurationExists, error.ToString(), StringComparison.Ordinal);
        Assert.False(environment.Files.FileExists(FlowFile(environment)));
        Assert.Empty(output.ToString());
    }

    [Fact(DisplayName = "空配置目录也阻止示例创建")]
    public async Task ExampleAddFailsWhenAnEmptyConfigDirectoryExists()
    {
        await using CliEnvironment environment = CliEnvironment.CreateEmpty();
        environment.Files.AddDirectory(Path.Combine(environment.Root, ".kuroe", "config"));
        StringWriter output = new();
        StringWriter error = new();

        int code = new ExampleCommands(environment.Session, new CliOutput(output, error)).Add("快速开始");

        Assert.Equal(ExitCodes.Failure, code);
        Assert.Contains(FlowExampleErrorCodes.ConfigurationExists, error.ToString(), StringComparison.Ordinal);
        Assert.False(environment.Files.FileExists(FlowFile(environment)));
    }

    [Fact(DisplayName = "只有任务与助手目录时仍可创建示例")]
    public async Task ExampleAddCreatesConfigWhenOnlyRuntimeDirectoriesExist()
    {
        await using CliEnvironment environment = CliEnvironment.CreateEmpty();
        environment.Files.AddDirectory(Path.Combine(environment.Root, ".kuroe", "tasks"));
        environment.Files.AddDirectory(Path.Combine(environment.Root, ".kuroe", "assistant"));
        StringWriter output = new();
        StringWriter error = new();

        int code = new ExampleCommands(environment.Session, new CliOutput(output, error)).Add("快速开始");

        Assert.Equal(ExitCodes.Success, code);
        Assert.True(environment.Files.FileExists(FlowFile(environment)));
        Assert.True(environment.Files.FileExists(HostInputsFile(environment)));
        Assert.Empty(error.ToString());
    }

    [Fact(DisplayName = "示例创建后重复执行失败")]
    public async Task ExampleAddFailsAfterTheFirstCreation()
    {
        await using CliEnvironment environment = CliEnvironment.CreateEmpty();
        StringWriter output = new();
        StringWriter error = new();
        ExampleCommands commands = new(environment.Session, new CliOutput(output, error));
        Assert.Equal(ExitCodes.Success, commands.Add("快速开始"));
        output.GetStringBuilder().Clear();
        error.GetStringBuilder().Clear();

        int code = commands.Add("快速开始");

        Assert.Equal(ExitCodes.Failure, code);
        Assert.Contains(FlowExampleErrorCodes.ConfigurationExists, error.ToString(), StringComparison.Ordinal);
    }

    [Fact(DisplayName = "示例列表打印内置示例")]
    public async Task ExampleListPrintsBuiltInExamples()
    {
        await using CliEnvironment environment = CliEnvironment.CreateEmpty();
        StringWriter output = new();
        StringWriter error = new();

        int code = new ExampleCommands(environment.Session, new CliOutput(output, error)).List();

        Assert.Equal(ExitCodes.Success, code);
        Assert.Contains("快速开始", output.ToString(), StringComparison.Ordinal);
        Assert.Empty(error.ToString());
    }

    [Fact(DisplayName = "从文本安装拒绝越出配置目录的路径")]
    public async Task ImportTextRejectsAPathOutsideTheConfigDirectory()
    {
        await using CliEnvironment environment = CliEnvironment.Create(CliFlows.Done);

        var imported = environment.Session.Library.ImportText(
            Path.Combine("..", "outside.flow.json"),
            CliFlows.Done);

        imported.AssertErrorCode(FlowErrorCodes.FlowInvalidPath);
        Assert.Contains("越出配置目录", imported.FirstError.Description, StringComparison.Ordinal);
    }

    private static string FlowFile(CliEnvironment environment) =>
        Path.Combine(environment.Root, ".kuroe", "config", "flows", "快速开始.flow.json");

    private static string HostInputsFile(CliEnvironment environment) =>
        Path.Combine(environment.Root, ".kuroe", "config", "hostStartInputs.json");
}