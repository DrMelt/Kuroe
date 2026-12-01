using Kuroe.Console.Views;
using Spectre.Console.Testing;
using Xunit;

namespace Kuroe.Console.Tests.Views;

/// <summary>带框选择的键盘移动与结果。</summary>
public sealed class MenuPromptTests
{
    [Fact(DisplayName = "菜单提示绘制边框并返回选中项")]
    public void Menu_prompt_draws_a_frame_and_returns_the_selected_choice()
    {
        Terminal terminal = ConsoleSession.NewTerminal(out TestConsole output, out _);
        output.Input.PushKey(ConsoleKey.Enter);

        string picked = terminal.Prompt(new MenuPrompt<string>("选择任务", ["一", "二"], value => value, "取消"));

        Assert.Equal("一", picked);
        Assert.Contains('╭', output.Output);
        Assert.Contains('╰', output.Output);
        Assert.Contains("选择任务", output.Output);
        Assert.Contains("一", output.Output);
        Assert.Contains("二", output.Output);
    }

    [Fact(DisplayName = "菜单提示用方向键移动")]
    public void Menu_prompt_moves_with_arrow_keys()
    {
        Terminal terminal = ConsoleSession.NewTerminal(out TestConsole output, out _);
        output.Input.PushKey(ConsoleKey.DownArrow);
        output.Input.PushKey(ConsoleKey.Enter);

        string picked = terminal.Prompt(new MenuPrompt<string>("选择任务", ["一", "二"], value => value, "取消"));

        Assert.Equal("二", picked);
    }

    [Fact(DisplayName = "菜单提示在返回键返回取消项")]
    public void Menu_prompt_returns_the_cancel_choice_on_escape()
    {
        Terminal terminal = ConsoleSession.NewTerminal(out TestConsole output, out _);
        output.Input.PushKey(ConsoleKey.Escape);

        string picked = terminal.Prompt(new MenuPrompt<string>("选择任务", ["一", "二"], value => value, "取消"));

        Assert.Equal("取消", picked);
    }
}