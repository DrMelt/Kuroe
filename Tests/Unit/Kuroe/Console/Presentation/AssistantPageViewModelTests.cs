using Kuroe.Console.PortContract;
using Kuroe.Kernel.Execution.Contract.Record;
using Kuroe.Kernel.TaskModel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Contract;
using Xunit;

namespace Kuroe.Console.Tests.Presentation;

/// <summary>助手页运行中状态：回复格式进入流式消息，结束事件只触发一次。</summary>
public sealed class AssistantPageViewModelTests
{
    private static readonly DateTimeOffset At = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact(DisplayName = "回复记录开始流式消息并追加增量")]
    public void ReplyRecordsStartAndAppendStream()
    {
        AssistantPageViewModel model = new(StubAssistantSessions.Session("会话"), "Kuroe 助手");
        List<string> started = [];
        List<string> appended = [];
        bool ended = false;
        model.StreamStarted += message => started.AddRange(message.Lines.Select(line => line.Text));
        model.StreamAppended += appended.Add;
        model.StreamEnded += () => ended = true;

        model.AppendStream(Change(AssistantPageViewModel.ReplyFormat, "甲"));
        model.AppendStream(Change(AssistantPageViewModel.ReplyFormat, "乙"));
        model.EndStream();

        Assert.Contains("Kuroe 助手", started);
        Assert.Equal(["甲", "乙"], appended);
        Assert.True(ended);
    }

    [Fact(DisplayName = "非回复格式不进入流式消息")]
    public void OtherFormatsDoNotStartStream()
    {
        AssistantPageViewModel model = new(StubAssistantSessions.Session("会话"), "Kuroe 助手");
        bool started = false;
        model.StreamStarted += _ => started = true;

        model.AppendStream(Change("kuroe.record.assistant.reasoning.v1", "思考"));

        Assert.False(started);
    }

    private static ProcessRecordChange Change(string format, string delta) =>
        new(
            new TaskId(1),
            0,
            new ProcessRecordEntry(At, ProcessRecordLevel.Information, format, "回复", delta, delta),
            delta,
            true);
}
