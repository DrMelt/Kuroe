using Microsoft.Extensions.AI;
using Xunit;
using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.Request;

namespace Kuroe.Host.Ability.Runner.Llm.Tests;

/// <summary>本轮请求历史：白名单端口按说明与文本写成模型消息。</summary>
public sealed class ExecutionHistoryTests
{
    [Fact(DisplayName = "输入消息使用端口说明且不带来源")]
    public void Input_message_uses_port_description_without_source()
    {
        ExecutionRequest request = Request(
            [new ExecutionInputValue(
                new ExecutionPortName("计划"),
                "计划产出",
                "节点「整体/制定计划」的端口「计划」产出")],
            [new ExecutionInputPort(new ExecutionPortName("计划"), ExecutionPortKind.Text, true, null, "计划说明")]);
        List<ChatMessage> messages = [];

        History(request, ["计划"]).LayOut(messages);

        Assert.Equal("输入端口「计划」：计划说明\n计划产出", Assert.Single(messages).Text);
    }

    [Fact(DisplayName = "空白名单不生成输入消息")]
    public void Empty_prompt_inputs_produce_no_input_message()
    {
        ExecutionRequest request = Request(
            [new ExecutionInputValue(new ExecutionPortName("计划"), "计划产出", null)]);
        List<ChatMessage> messages = [];

        History(request, []).LayOut(messages);

        Assert.Empty(messages);
    }

    [Fact(DisplayName = "只生成白名单端口的消息")]
    public void Prompt_inputs_select_matching_ports_only()
    {
        ExecutionRequest request = Request(
            [
                new ExecutionInputValue(new ExecutionPortName("计划"), "计划产出", null),
                new ExecutionInputValue(new ExecutionPortName("正文"), "正文内容", null),
            ]);
        List<ChatMessage> messages = [];

        History(request, ["正文"]).LayOut(messages);

        Assert.Equal("正文内容", Assert.Single(messages).Text);
    }

    [Fact(DisplayName = "白名单顺序决定消息顺序")]
    public void Prompt_inputs_order_controls_message_order()
    {
        ExecutionRequest request = Request(
            [
                new ExecutionInputValue(new ExecutionPortName("甲"), "甲内容", null),
                new ExecutionInputValue(new ExecutionPortName("乙"), "乙内容", null),
            ]);
        List<ChatMessage> messages = [];

        History(request, ["乙", "甲"]).LayOut(messages);

        Assert.Equal(["乙内容", "甲内容"], messages.Select(message => message.Text));
    }

    [Fact(DisplayName = "无说明时只输出内容")]
    public void Input_without_description_keeps_the_text()
    {
        ExecutionRequest request = Request(
            [new ExecutionInputValue(new ExecutionPortName("正文"), "正文内容", null)]);

        List<ChatMessage> messages = [];

        History(request, ["正文"]).LayOut(messages);

        Assert.Equal("正文内容", Assert.Single(messages).Text);
    }

    [Fact(DisplayName = "端口说明换行压成空格")]
    public void Port_description_line_endings_become_spaces()
    {
        ExecutionRequest request = Request(
            [new ExecutionInputValue(new ExecutionPortName("正文"), "正文内容", null)],
            [new ExecutionInputPort(new ExecutionPortName("正文"), ExecutionPortKind.Text, true, null, "第一行\n第二行")]);
        List<ChatMessage> messages = [];

        History(request, ["正文"]).LayOut(messages);

        Assert.Equal("输入端口「正文」：第一行 第二行\n正文内容", Assert.Single(messages).Text);
    }

    [Fact(DisplayName = "长输入布局不截断")]
    public void Long_input_is_laid_out_without_truncation()
    {
        string text = new('一', 3000);
        ExecutionRequest request = Request(
            [new ExecutionInputValue(new ExecutionPortName("正文"), text, null)]);
        List<ChatMessage> messages = [];

        History(request, ["正文"]).LayOut(messages);

        Assert.Equal(text, Assert.Single(messages).Text);
    }

    [Fact(DisplayName = "输入追加到已有历史")]
    public void Inputs_are_appended_to_the_existing_history()
    {
        ExecutionRequest request = Request(
            [new ExecutionInputValue(new ExecutionPortName("追问"), "继续", null)]);
        List<ChatMessage> messages = [new ChatMessage(ChatRole.Assistant, "上一轮回复")];

        History(request, ["追问"]).LayOut(messages);

        Assert.Equal(["上一轮回复", "继续"], messages.Select(message => message.Text));
    }

    private static ExecutionHistory History(ExecutionRequest request, IReadOnlyList<string> promptInputs) =>
        new(request, new LlmExecutionParameters(null, [], [], new Dictionary<string, IReadOnlyDictionary<string, string>>(), null)
        {
            PromptInputs = [.. promptInputs.Select(name => new ExecutionPortName(name))],
        });

    private static ExecutionRequest Request(
        IReadOnlyList<ExecutionInputValue> inputs,
        IReadOnlyList<ExecutionInputPort>? ports = null) =>
        new(
            new ExecutionOwnerId("1"),
            new ExecutionStepId("实施"),
            LlmExecutionReports.Executor,
            ports ?? [],
            inputs,
            []);
}
