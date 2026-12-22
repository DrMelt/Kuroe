using Kuroe.Cli.CommandGroup;
using Kuroe.Cli.Tests.Support;
using Kuroe.Host.Ability.Runner.Llm.Usage;
using Xunit;

namespace Kuroe.Cli.Tests.CommandGroup;

/// <summary>run 命令的驱动语义与退出码。</summary>
public sealed class RunCommandTests
{
    [Fact(DisplayName = "完成流程流式输出文本并返回成功")]
    public async Task DoneFlowStreamsTextAndReturnsSuccess()
    {
        await using CliEnvironment environment = CliEnvironment.Create(CliFlows.Done);
        (RunCommand command, StringWriter output, StringWriter error) = Build(environment);

        int code = await command.RunAsync("默认", "graph", null, ["目标=目标"]);

        Assert.Equal(ExitCodes.Success, code);
        Assert.Contains("输出", output.ToString());
        Assert.EndsWith(Environment.NewLine, output.ToString());
        Assert.Contains("已完成", error.ToString());
    }

    [Theory(DisplayName = "含等待节点的流程没有可用实现，命令失败并报错")]
    [InlineData(CliFlows.Input, Label = "输入节点流程")]
    [InlineData(CliFlows.Approval, Label = "审批节点流程")]
    public async Task WaitingNodeFlowIsUnavailable(string flowsJson)
    {
        await using CliEnvironment environment = CliEnvironment.Create(flowsJson);
        (RunCommand command, _, StringWriter error) = Build(environment);

        int code = await command.RunAsync("默认", "graph", null, ["目标=目标"]);

        Assert.Equal(ExitCodes.Failure, code);
        Assert.Contains("没有实现 graph", error.ToString());
    }

    [Fact(DisplayName = "阻塞流程返回阻塞码")]
    public async Task BlockedFlowReturnsBlocked()
    {
        await using CliEnvironment environment = CliEnvironment.Create(CliFlows.Blocked);
        (RunCommand command, _, StringWriter error) = Build(environment);

        int code = await command.RunAsync("默认", "graph", null, ["目标=目标"]);

        Assert.Equal(ExitCodes.Blocked, code);
        Assert.Contains("已阻塞", error.ToString());
    }

    [Fact(DisplayName = "多个输入按端口名给出")]
    public async Task MultipleInputsAreGivenByPortName()
    {
        await using CliEnvironment environment = CliEnvironment.Create(CliFlows.MultiStart);
        (RunCommand command, StringWriter output, _) = Build(environment);

        int code = await command.RunAsync("默认", "graph", null, ["目标=写致辞", "风格=口语"]);

        Assert.Equal(ExitCodes.Success, code);
        Assert.Contains("输出", output.ToString());
    }

    [Fact(DisplayName = "缺少开始输入被拒绝")]
    public async Task MissingStartInputIsRejected()
    {
        await using CliEnvironment environment = CliEnvironment.Create(CliFlows.MultiStart);
        (RunCommand command, _, StringWriter error) = Build(environment);

        int code = await command.RunAsync("默认", "graph", null, ["目标=写致辞"]);

        Assert.Equal(ExitCodes.Failure, code);
        Assert.Contains("开始端口 风格 没有输入。", error.ToString());
    }

    [Fact(DisplayName = "宿主开始端口输入被拒绝")]
    public async Task HostStartPortInputIsRejected()
    {
        await using CliEnvironment environment = CliEnvironment.Create(CliFlows.HostInput);
        (RunCommand command, _, StringWriter error) = Build(environment);

        int code = await command.RunAsync("默认", "graph", null, ["目标=目标", "启动路径=."]);

        Assert.Equal(ExitCodes.Failure, code);
        Assert.Contains("开始端口 启动路径 由宿主提供，不接受提交输入。", error.ToString());
    }

    [Fact(DisplayName = "没有端口名的输入被拒绝")]
    public async Task InputWithoutPortNameIsRejected()
    {
        await using CliEnvironment environment = CliEnvironment.Create(CliFlows.Done);
        (RunCommand command, _, StringWriter error) = Build(environment);

        int code = await command.RunAsync("默认", "graph", null, ["目标"]);

        Assert.Equal(ExitCodes.Failure, code);
        Assert.Contains("端口=值", error.ToString());
    }

    [Fact(DisplayName = "完成流程报告请求用量与上下文")]
    public async Task DoneFlowReportsRequestsTokensAndContext()
    {
        await using CliEnvironment environment = CliEnvironment.Create(CliFlows.Done);
        environment.Runner.Payloads.Add(LlmExecutionData.Encode(
            new ExecutionUsage(2, 0, new TokenUsage(100, 20, 120, 80, 5))
            {
                ContextTokens = 75,
            }));
        (RunCommand command, _, StringWriter error) = Build(environment);

        int code = await command.RunAsync("默认", "graph", null, ["目标=目标"]);

        Assert.Equal(ExitCodes.Success, code);
        Assert.Contains("请求次数 2 次", error.ToString());
        Assert.Contains("输入 100（83%），缓存输入 80（占输入 80%）", error.ToString());
        Assert.Contains("输出 20（17%），推理 5（占输出 25%）", error.ToString());
        Assert.Contains("合计 120", error.ToString());
        Assert.Contains("上下文 75", error.ToString());
    }

    [Fact(DisplayName = "没有模型请求的执行不输出用量摘要")]
    public async Task AnExecutionWithoutModelRequestsHasNoUsageSummary()
    {
        await using CliEnvironment environment = CliEnvironment.Create(CliFlows.Done);
        environment.Runner.Payloads.Add(LlmExecutionData.Encode(ExecutionUsage.None));
        (RunCommand command, _, StringWriter error) = Build(environment);

        int code = await command.RunAsync("默认", "graph", null, ["目标=目标"]);

        Assert.Equal(ExitCodes.Success, code);
        Assert.DoesNotContain("请求次数", error.ToString());
        Assert.DoesNotContain("上下文", error.ToString());
    }

    [Fact(DisplayName = "完成流程报告未知上下文")]
    public async Task DoneFlowReportsUnknownContext()
    {
        await using CliEnvironment environment = CliEnvironment.Create(CliFlows.Done);
        environment.Runner.Payloads.Add(LlmExecutionData.Encode(
            new ExecutionUsage(1, 1, TokenUsage.None)));
        (RunCommand command, _, StringWriter error) = Build(environment);

        int code = await command.RunAsync("默认", "graph", null, ["目标=目标"]);

        Assert.Equal(ExitCodes.Success, code);
        Assert.Contains("请求次数 1 次（均未返回用量）", error.ToString());
        Assert.Contains("用量 未提供", error.ToString());
        Assert.Contains("上下文 未提供", error.ToString());
    }

    private static (RunCommand Command, StringWriter Output, StringWriter Error) Build(CliEnvironment environment)
    {
        StringWriter output = new();
        StringWriter error = new();
        CliOutput cli = new(output, error);
        RunCommand command = new(environment.Session, cli);

        return (command, output, error);
    }
}