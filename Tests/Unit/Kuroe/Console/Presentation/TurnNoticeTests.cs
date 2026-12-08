using ErrorOr;
using Kuroe.Console.Notices;
using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;

namespace Kuroe.Console.Tests.Presentation;

/// <summary>后台轮次结束的一行通知：成功与失败各取一句与一种色调，交给通知队列后在界面空闲时冲刷，
/// 不在后台线程直接写屏幕。</summary>
public sealed class TurnNoticeTests
{
    [Fact(DisplayName = "成功的轮次给一行完成提示")]
    public void A_successful_turn_writes_one_line()
    {
        DialogueTurnArrival arrival = new(new TaskId(1), []);

        (string text, Tone tone) = AssistantResults.TurnNotice(arrival);

        Assert.Equal(AssistantResults.TurnCompleted(new TaskId(1)), text);
        Assert.Equal(Tone.Success, tone);
        Assert.True(arrival.Succeeded);
    }

    [Fact(DisplayName = "失败的轮次给一行失败提示并带上原因")]
    public void A_failed_turn_carries_the_reasons()
    {
        DialogueTurnArrival arrival = new(
            new TaskId(1),
            [Error.Failure("Dialogue.Round", "模型调用失败。")]);

        (string text, Tone tone) = AssistantResults.TurnNotice(arrival);

        Assert.Equal(AssistantResults.TurnFailed(new TaskId(1), arrival.Errors), text);
        Assert.Contains("模型调用失败。", text, StringComparison.Ordinal);
        Assert.Equal(Tone.Error, tone);
        Assert.False(arrival.Succeeded);
    }

    [Fact(DisplayName = "轮次通知先入队，界面空闲时逐行冲刷")]
    public void Arrivals_are_queued_and_flushed_one_line_per_round()
    {
        RecordingOutput output = new();
        NoticeQueue notices = new(output);
        (string text, Tone tone) = AssistantResults.TurnNotice(new DialogueTurnArrival(new TaskId(1), []));
        notices.Enqueue(new Notice(text, tone));

        Assert.Empty(output.Lines);
        Assert.Equal(1, notices.Pending);

        Assert.True(notices.FlushOne());
        Assert.Equal([(text, tone)], output.Lines);
        Assert.Equal(0, notices.Pending);
    }
}