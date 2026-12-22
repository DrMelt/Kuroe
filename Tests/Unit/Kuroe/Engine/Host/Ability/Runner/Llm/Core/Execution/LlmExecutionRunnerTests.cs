using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Report;
using Xunit;

namespace Kuroe.Host.Ability.Runner.Llm.Tests.Execution;

/// <summary>LlmExecutionRunner 的补发循环：产出契约缺项时在同一会话里补发，补满上限即止，失败不再补发。</summary>
public sealed class LlmExecutionRunnerTests
{
    /// <summary>替身模型回复的失败码，只由本用例组的替身给出。</summary>
    private const string FailureCode = "Stub.ModelFailed";

    [Fact(DisplayName = "没有缺失时只询问一次")]
    public async Task MissingNothingAsksOnce()
    {
        List<string> asked = [];

        ErrorOr<Success> outcome = await LlmExecutionRunner.AskWithReminders(
            text => Ask(asked, text),
            "本轮指令",
            () => null);

        Assert.Equal(["本轮指令"], asked);
        Assert.False(outcome.IsError);
    }

    [Fact(DisplayName = "缺少输出时询问到上限")]
    public async Task MissingOutputAsksUntilTheLimit()
    {
        List<string> asked = [];

        ErrorOr<Success> outcome = await LlmExecutionRunner.AskWithReminders(
            text => Ask(asked, text),
            "本轮指令",
            () => "补交要求");

        Assert.Equal(["本轮指令", "补交要求", "补交要求"], asked);
        Assert.False(outcome.IsError);
    }

    [Fact(DisplayName = "输出填满后停止询问")]
    public async Task FilledOutputStopsAsking()
    {
        List<string> asked = [];
        int reminders = 0;

        ErrorOr<Success> outcome = await LlmExecutionRunner.AskWithReminders(
            text => Ask(asked, text),
            "本轮指令",
            () => ++reminders == 1 ? "补交要求" : null);

        Assert.Equal(["本轮指令", "补交要求"], asked);
        Assert.False(outcome.IsError);
    }

    [Fact(DisplayName = "失败回复不再提醒")]
    public async Task FailedReplyIsNotReminded()
    {
        List<string> asked = [];

        ErrorOr<Success> outcome = await LlmExecutionRunner.AskWithReminders(
            text => Failed(asked, text),
            "本轮指令",
            () => "补交要求");

        Assert.Equal(["本轮指令"], asked);
        outcome.AssertErrorCode(FailureCode);
    }

    [Fact(DisplayName = "执行报告编解码往返")]
    public void TheExecutionReportRoundTrips()
    {
        LlmExecutionReportPayload payload = new(
            ExecutionReportPhase.Succeeded,
            "fake",
            Tools: 3,
            HasSystemPrompt: true,
            Requests: 2,
            InputTokens: 30,
            OutputTokens: 8,
            ContextTokens: 12,
            ContractPorts: ["结论"],
            OutstandingPorts: [],
            Resumable: true,
            Detail: null);

        ExecutionReport report = LlmExecutionReportCodec.Encode(payload);
        LlmExecutionReportPayload decoded = LlmExecutionReportCodec.Decode(report);

        Assert.Equal(LlmExecutionReports.Executor, report.Executor);
        Assert.True(report.IsRecorded);
        Assert.Equal(payload.Phase, decoded.Phase);
        Assert.Equal(payload.Model, decoded.Model);
        Assert.Equal(payload.Tools, decoded.Tools);
        Assert.Equal(payload.HasSystemPrompt, decoded.HasSystemPrompt);
        Assert.Equal(payload.Requests, decoded.Requests);
        Assert.Equal(payload.InputTokens, decoded.InputTokens);
        Assert.Equal(payload.OutputTokens, decoded.OutputTokens);
        Assert.Equal(payload.ContextTokens, decoded.ContextTokens);
        Assert.Equal(payload.ContractPorts, decoded.ContractPorts);
        Assert.Equal(payload.OutstandingPorts, decoded.OutstandingPorts);
        Assert.Equal(payload.Resumable, decoded.Resumable);
        Assert.Equal(payload.Detail, decoded.Detail);
    }

    private static Task<ErrorOr<Success>> Ask(List<string> asked, string? text)
    {
        asked.Add(text ?? string.Empty);

        return Task.FromResult<ErrorOr<Success>>(Result.Success);
    }

    private static Task<ErrorOr<Success>> Failed(List<string> asked, string? text)
    {
        asked.Add(text ?? string.Empty);

        return Task.FromResult<ErrorOr<Success>>(Error.Failure(FailureCode, "模型失败"));
    }
}
