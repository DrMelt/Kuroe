using Kuroe.Host.Ability.Runner.Llm;
using Xunit;

namespace Kuroe.Host.Ability.Node.Llm.Tests;

/// <summary>Llm 声明到执行参数的内容组合：本轮要做的事、系统指令与上下文输入。</summary>
public sealed class LlmNodeComposeTests
{
    [Fact(DisplayName = "提示排在轮次之前")]
    public void PromptLeadsTheInstruction() =>
        Assert.Equal("围绕目标展开\n这是第 2 轮实施。",
            Typed(new LlmParameters { Prompt = "围绕目标展开" }, 2).Instruction());

    [Fact(DisplayName = "没有声明时轮次保持不变")]
    public void WithoutADeclarationTheRoundRemains() =>
        Assert.Equal("这是第 2 轮实施。", Typed(new LlmParameters(), 2).Instruction());

    [Fact(DisplayName = "整节点首轮没有说明")]
    public void AWholeNodeFirstRoundHasNoInstruction() =>
        Assert.Null(Typed(new LlmParameters(), 1).Instruction());

    [Fact(DisplayName = "块成为系统指令")]
    public void BlocksBecomeTheSystemInstruction() =>
        Assert.Equal("恒定块一\n恒定块二", Typed(new LlmParameters { SystemPrompt = ["恒定块一", "恒定块二"] }, 1).SystemPromptText());

    [Fact(DisplayName = "没有块时没有系统指令")]
    public void WithoutBlocksThereIsNoSystemInstruction() =>
        Assert.Null(Typed(new LlmParameters(), 1).SystemPromptText());

    [Fact(DisplayName = "普通消息输入进入执行参数")]
    public void PromptInputsEnterTheExecutionParameters()
    {
        LlmExecutionParameters parameters = Typed(
            new LlmParameters { PromptInputs = [new("目标"), new("正文")] },
            1);

        Assert.Equal(["目标", "正文"], parameters.PromptInputs.Select(port => port.Value));
    }

    [Fact(DisplayName = "上下文消息输入进入执行参数")]
    public void ContextInputsEnterTheExecutionParameters()
    {
        LlmExecutionParameters parameters = Typed(
            new LlmParameters { ContextInputs = [new("上轮")] },
            1);

        Assert.Equal(["上轮"], parameters.ContextInputs.Select(port => port.Value));
    }

    [Fact(DisplayName = "没有消息输入时执行参数为空")]
    public void WithoutMessageInputsTheExecutionParametersAreEmpty()
    {
        LlmExecutionParameters parameters = Typed(new LlmParameters(), 1);

        Assert.Empty(parameters.PromptInputs);
        Assert.Empty(parameters.ContextInputs);
    }

    private static LlmExecutionParameters Typed(
        LlmParameters parameters,
        int attempt) =>
        parameters.ToExecutionParameters(null, attempt: attempt);
}
