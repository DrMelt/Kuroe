using ApiHub.Contract.Models;
using ChangeWaiter = Kuroe.Flow.TestSupport.ChangeWaiter;
using ErrorOr;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.Host.Ability.Node.Llm;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Assistant.Dialogue;
using RunnerModelErrorCodes = Kuroe.Host.Ability.Runner.Contract.ModelErrorCodes;
using Kuroe.Host.Composition.Configuration.FileSystem;
using Kuroe.Host.Composition.Pending;
using Kuroe.Kernel.Control.Contract;
using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Notice;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.Kernel.TaskModel.Contract;
using Xunit;

namespace Kuroe.Integration.Tests.Hosting;

/// <summary>内置助手会话宿主：无模型时报模型未选择、一轮落到代码流程、多轮在同一会话上接续、语言与模型只影响新建会话、会话隔离与忙时拒绝、历史与任务域生命周期。</summary>
public sealed class DialogueHostTests
{
    [Fact(DisplayName = "未选择模型时报出模型错误")]
    public async Task WithoutModelReportsTheModelError()
    {
        using TestEnvironment environment = TestEnvironment.Create(seedCatalog: false);

        ErrorOr<Success> reply = await environment.SayAsync("你好", null);

        reply.AssertError(RunnerModelErrorCodes.NotSelected, "当前未选择模型。");
    }

    [Fact(DisplayName = "选择模型后通过对话任务回复")]
    public async Task WithModelRepliesThroughDialogueTask()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        environment.Runner.CodeReply = _ => "回复你好";
        RecordingOutput observer = new();

        ErrorOr<Success> reply = await environment.SayAsync("你好", observer.Record);

        Assert.False(reply.IsError, reply.ErrorsText());
        Assert.Equal(["回复你好"], observer.Texts);
    }

    [Fact(DisplayName = "多轮在同一对话任务上接续")]
    public async Task RoundsContinueOnTheSameDialogueTask()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        int round = 0;
        environment.Runner.CodeReply = _ => $"回复{++round}";
        RecordingOutput observer = new();

        ErrorOr<Success> first = await environment.SayAsync("第一问", observer.Record);
        ErrorOr<Success> second = await environment.SayAsync("第二问", observer.Record);

        Assert.False(first.IsError, first.ErrorsText());
        Assert.False(second.IsError, second.ErrorsText());
        Assert.Equal(["回复1", "回复2"], observer.Texts);
    }

    [Fact(DisplayName = "切换模式保留对话任务并改变下一轮工具")]
    public async Task SwitchingModeKeepsTheDialogueTaskAndChangesTheNextRoundTools()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        environment.Runner.CodeReply = _ => "回复";

        await environment.SayAsync("第一问", null);
        environment.Dialogue.SelectMode(environment.Session.Id, DialogueMode.Edit).ThrowIfError();
        await environment.SayAsync("第二问", null);

        Assert.Equal(DialogueMode.Edit, environment.Session.Mode);
        Assert.Equal(
            environment.Runner.StartedCode[0].Request.Owner.Value,
            environment.Runner.StartedCode[1].Request.Owner.Value);

        LlmParameters read = Parameters(environment, 0);
        LlmParameters edit = Parameters(environment, 1);

        Assert.DoesNotContain(read.Tools, tool => tool.Value == "file/write");
        Assert.Contains(edit.Tools, tool => tool.Value == "file/write");
        Assert.DoesNotContain(edit.Tools, tool => tool.Value == "git/write");
        Assert.DoesNotContain(edit.Tools, tool => tool.Value == "dotnet/write");
        Assert.Contains("只读模式", read.SystemPrompt[1], StringComparison.Ordinal);
        Assert.Contains("更改模式", edit.SystemPrompt[1], StringComparison.Ordinal);
    }

    [Fact(DisplayName = "会话修改工具清单后下一轮按新清单建立工具面并保留任务")]
    public async Task ChangingSessionToolsAppliesToTheNextRound()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        environment.Runner.CodeReply = _ => "回复";

        await environment.SayAsync("第一问", null);
        environment.Dialogue.SelectTools(environment.Session.Id, [new ToolPath("file"), new ToolPath("GetLocalTime")]).ThrowIfError();
        await environment.SayAsync("第二问", null);

        Assert.Equal(
            environment.Runner.StartedCode[0].Request.Owner.Value,
            environment.Runner.StartedCode[1].Request.Owner.Value);
        LlmParameters second = Parameters(environment, 1);
        Assert.Equal([new ToolPath("file"), new ToolPath("GetLocalTime")], second.Tools);
        Assert.Equal(
            ["file", "GetLocalTime"],
            environment.Dialogue.Sessions.Single(session => session.Id == environment.Session.Id).Tools.Select(tool => tool.Value));
    }

    [Fact(DisplayName = "不同会话的工具清单相互独立")]
    public async Task SessionsKeepSeparateToolLists()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        environment.Runner.CodeReply = _ => "回复";
        DialogueSessionInfo first = environment.Dialogue.Create().ThrowIfError();
        DialogueSessionInfo second = environment.Dialogue.Create().ThrowIfError();

        environment.Dialogue.SelectTools(first.Id, [new ToolPath("file/read")]).ThrowIfError();

        await environment.Dialogue.SendAsync(first.Id, "第一问");
        await environment.Dialogue.SendAsync(second.Id, "第二问");

        Assert.Equal(
            ["file/read"],
            environment.Dialogue.Sessions.Single(session => session.Id == first.Id).Tools.Select(tool => tool.Value));
        Assert.Equal(
            DialogueMode.Read.Tools,
            environment.Dialogue.Sessions.Single(session => session.Id == second.Id).Tools);
        Assert.Equal([new ToolPath("file/read")], Parameters(environment, 0).Tools);
        Assert.Equal(DialogueMode.Read.Tools, Parameters(environment, 1).Tools);
    }

    [Fact(DisplayName = "切换模式把该会话的工具清单重置为模式默认白名单")]
    public async Task SwitchingModeResetsThatSessionsTools()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        environment.Runner.CodeReply = _ => "回复";
        DialogueSessionInfo session = environment.Dialogue.Create().ThrowIfError();
        environment.Dialogue.SelectTools(session.Id, [new ToolPath("file/read")]).ThrowIfError();

        environment.Dialogue.SelectMode(session.Id, DialogueMode.Edit).ThrowIfError();
        await environment.Dialogue.SendAsync(session.Id, "你好");

        Assert.Equal(DialogueMode.Edit.Tools, environment.Session.Tools);
        Assert.Equal(DialogueMode.Edit.Tools, Parameters(environment, 0).Tools);
    }

    [Fact(DisplayName = "空工具清单的会话不向模型放行任何白名单工具")]
    public async Task AnEmptyToolListGrantsNoWhitelistedTools()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        environment.Runner.CodeReply = _ => "回复";
        DialogueSessionInfo session = environment.Dialogue.Create().ThrowIfError();

        environment.Dialogue.SelectTools(session.Id, []).ThrowIfError();
        await environment.Dialogue.SendAsync(session.Id, "你好");

        LlmParameters parameters = Parameters(environment, 0);
        Assert.Empty(parameters.Tools);
        Assert.Contains("只读模式", parameters.SystemPrompt[1], StringComparison.Ordinal);
    }

    [Fact(DisplayName = "旧存档缺工具清单时恢复为模式默认白名单")]
    public async Task RestoringAnOldRecordFallsBackToTheModeWhitelist()
    {
        using TestEnvironment first = TestEnvironment.Create(persistTasks: true);
        first.Runner.CodeReply = _ => "回复";
        DialogueSessionInfo session = first.Dialogue.Create(mode: DialogueMode.Edit).ThrowIfError();
        await first.Dialogue.SendAsync(session.Id, "第一问");
        await first.Tasks.ShutdownAsync();
        await first.Dialogue.CloseAsync();
        string record = Path.Combine(
            KuroePaths.At(first.Root).AssistantRecordsDirectory,
            $"{session.Id.Value}.json");
        string text = first.Files.ReadText(record);

        // 从存档里去掉 tools 键，模拟旧版本存档（Task.Flow.State.Values）
        System.Text.Json.Nodes.JsonObject saved = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.Nodes.JsonObject>(text)!;
        System.Text.Json.Nodes.JsonObject values = saved["Task"]!.AsObject()["Flow"]!.AsObject()["State"]!.AsObject()["Values"]!.AsObject();
        Assert.True(values.Remove("tools"), $"存档应包含 tools 键：{text}");
        first.WriteFile(record, saved.ToJsonString());

        using TestEnvironment second = TestEnvironment.Create(
            seedCatalog: false,
            persistTasks: true,
            root: first.Root,
            files: first.Files,
            leases: first.Leases);
        var report = second.Dialogue.Restore();

        Assert.Empty(report.Failures);
        DialogueSessionInfo restored = Assert.Single(second.Dialogue.Sessions);
        Assert.Equal(DialogueMode.Edit, restored.Mode);
        Assert.Equal(DialogueMode.Edit.Tools, restored.Tools);
    }

    [Fact(DisplayName = "修改工具清单不重建任务也不影响当前轮次")]
    public async Task ChangingToolsDuringARunningRoundDoesNotInterruptIt()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        environment.Runner.CodeReply = _ => "回复";
        environment.Runner.Gate.Hold(NodePath.Of("回话"));
        DialogueSessionInfo session = environment.Dialogue.Create().ThrowIfError();

        Task<ErrorOr<Success>> running = environment.Dialogue.SendAsync(session.Id, "第一问");
        await environment.Runner.Gate.Entered(NodePath.Of("回话"));

        environment.Dialogue.SelectTools(session.Id, [new ToolPath("source")]).ThrowIfError();

        environment.Runner.Gate.ClearHolds();
        ErrorOr<Success> first = await running.WaitAsync(TestContext.Current.CancellationToken);
        Assert.False(first.IsError, first.ErrorsText());

        await environment.Dialogue.SendAsync(session.Id, "第二问");
        Assert.Equal([new ToolPath("source")], Parameters(environment, 1).Tools);
    }

    [Fact(DisplayName = "建立会话时给出的模式作用于首轮")]
    public async Task TheModeGivenAtCreationAppliesToTheFirstRound()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        environment.Runner.CodeReply = _ => "回复";
        environment.Dialogue.Create(mode: DialogueMode.Edit).ThrowIfError();

        await environment.SayAsync("你好", null);

        LlmParameters parameters = Parameters(environment, 0);

        Assert.Contains(parameters.Tools, tool => tool.Value == "file/write");
        Assert.Contains("更改模式", parameters.SystemPrompt[1], StringComparison.Ordinal);
    }

    [Fact(DisplayName = "下一轮从上次执行会话快照继续")]
    public async Task RoundsContinueFromThePreviousExecutionSessionSnapshot()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        environment.Runner.CodeReply = _ => "回复";
        ExecutionPayload seed = new("fake", "{\"session\":{}}");
        environment.Runner.Payloads.Add(seed);

        await environment.SayAsync("第一问", null);
        await environment.SayAsync("第二问", null);

        LlmExecutionParameters first = Assert.IsType<LlmExecutionParameters>(
            environment.Runner.StartedParameters[0]);
        LlmExecutionParameters second = Assert.IsType<LlmExecutionParameters>(
            environment.Runner.StartedParameters[1]);

        Assert.Null(first.ConversationSeed);
        Assert.Equal(ExecutionData.Of(seed), second.ConversationSeed);
    }

    [Fact(DisplayName = "语言变化不改变已有会话，新会话使用新语言")]
    public async Task LanguageChangeKeepsTheExistingSessionAndAppliesToANewSession()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        environment.Runner.CodeReply = _ => "回复";

        await environment.SayAsync("第一问", null);
        string firstOwner = environment.Runner.StartedCode[0].Request.Owner.Value;
        environment.Settings.Set("Assistant:Language", "English").ThrowIfError();
        await environment.SayAsync("第二问", null);
        environment.Dialogue.Create().ThrowIfError();
        await environment.SayAsync("第三问", null);

        Assert.Equal(firstOwner, environment.Runner.StartedCode[1].Request.Owner.Value);
        Assert.NotEqual(firstOwner, environment.Runner.StartedCode[2].Request.Owner.Value);
    }

    [Fact(DisplayName = "模型变化不改变已有会话，新会话使用新模型")]
    public async Task ModelChangeKeepsTheExistingSessionAndAppliesToANewSession()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        environment.Runner.CodeReply = _ => "回复";

        await environment.SayAsync("第一问", null);
        string firstOwner = environment.Runner.StartedCode[0].Request.Owner.Value;
        environment.Catalog.AddModel(
            ModelName.Create("second").Value,
            ProviderName.Create("test").Value,
            ProviderModelName.Create("second").Value).ThrowIfError();
        environment.Models.Select(ModelName.Create("second").Value).ThrowIfError();
        await environment.SayAsync("第二问", null);
        environment.Dialogue.Create().ThrowIfError();
        await environment.SayAsync("第三问", null);

        Assert.Equal(
            ["fake", "fake", "second"],
            environment.Runner.StartedParameters
                .Select(parameters => Assert.IsType<LlmExecutionParameters>(parameters).Model));
        Assert.Equal(firstOwner, environment.Runner.StartedCode[1].Request.Owner.Value);
        Assert.NotEqual(firstOwner, environment.Runner.StartedCode[2].Request.Owner.Value);
    }

    [Fact(DisplayName = "各会话保持独立的任务与模式")]
    public async Task SessionsKeepSeparateTasksAndModes()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        environment.Runner.CodeReply = _ => "回复";
        DialogueSessionInfo first = environment.Dialogue.Create().ThrowIfError();
        await environment.Dialogue.SendAsync(first.Id, "第一问");
        environment.Dialogue.SelectMode(first.Id, DialogueMode.Edit).ThrowIfError();
        DialogueSessionInfo second = environment.Dialogue.Create().ThrowIfError();
        await environment.Dialogue.SendAsync(second.Id, "第二问");

        Assert.Equal(2, environment.Dialogue.Sessions.Count);
        Assert.Equal(DialogueMode.Edit, environment.Dialogue.Sessions.Single(session => session.Id == first.Id).Mode);
        Assert.Equal(DialogueMode.Read, environment.Dialogue.Sessions.Single(session => session.Id == second.Id).Mode);
        Assert.NotEqual(first.Id, second.Id);
    }

    [Fact(DisplayName = "运行中的会话拒绝第二次发送")]
    public async Task ARunningSessionRejectsASecondSend()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        environment.Runner.CodeReply = _ => "回复";
        environment.Runner.Gate.Hold(NodePath.Of("回话"));
        DialogueSessionInfo session = environment.Dialogue.Create().ThrowIfError();

        Task<ErrorOr<Success>> running = environment.Dialogue.SendAsync(session.Id, "第一问");
        await environment.Runner.Gate.Entered(NodePath.Of("回话"));

        ErrorOr<Success> second = await environment.Dialogue.SendAsync(session.Id, "第二问");

        second.AssertErrorCode(DialogueErrorCodes.Busy);
        Assert.Contains("正在执行", second.FirstError.Description, StringComparison.Ordinal);

        environment.Runner.Gate.ClearHolds();
        ErrorOr<Success> first = await running.WaitAsync(TestContext.Current.CancellationToken);
        Assert.False(first.IsError, first.ErrorsText());
    }

    [Fact(DisplayName = "后台发送接受后立即返回，轮次结束后经事件给出并拒绝并发发送")]
    public async Task BackgroundSendReturnsImmediatelyAndReportsThroughTheTurnEvent()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        environment.Runner.CodeReply = _ => "回复";
        environment.Runner.Gate.Hold(NodePath.Of("回话"));
        DialogueSessionInfo session = environment.Dialogue.Create().ThrowIfError();
        List<DialogueTurnNotice> notices = [];
        ChangeWaiter waiter = new();
        environment.Dialogue.TurnCompleted += notice =>
        {
            notices.Add(notice);
            waiter.Raise();
        };
        List<DialogueTurnInput> inputs = [];
        environment.Dialogue.InputSubmitted += inputs.Add;

        ErrorOr<Success> accepted = environment.Dialogue.Send(session.Id, "第一问");

        Assert.False(accepted.IsError, accepted.ErrorsText());
        await environment.Runner.Gate.Entered(NodePath.Of("回话"));
        Assert.Empty(notices);
        Assert.True(environment.Dialogue.Sessions.Single(candidate => candidate.Id == session.Id).Busy);
        Assert.Equal("第一问", environment.Dialogue.Sessions.Single(candidate => candidate.Id == session.Id).Title);
        ErrorOr<Success> second = environment.Dialogue.Send(session.Id, "第二问");
        second.AssertErrorCode(DialogueErrorCodes.Busy);

        environment.Runner.Gate.ClearHolds();
        await waiter.UntilAsync(() => notices.Count > 0);

        DialogueTurnNotice notice = Assert.Single(notices);
        Assert.Equal(session.Id, notice.Session);
        Assert.True(notice.Succeeded);
        Assert.Equal(["第一问"], inputs.Select(input => input.Input));
    }

    [Fact(DisplayName = "后台发送的轮次失败经通知给出错误")]
    public async Task FailedBackgroundSendReportsThroughTheTurnEvent()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        environment.Runner.CodeReply = _ => throw new InvalidOperationException("模型炸了");
        DialogueSessionInfo session = environment.Dialogue.Create().ThrowIfError();
        List<DialogueTurnNotice> notices = [];
        ChangeWaiter waiter = new();
        environment.Dialogue.TurnCompleted += notice =>
        {
            notices.Add(notice);
            waiter.Raise();
        };

        ErrorOr<Success> accepted = environment.Dialogue.Send(session.Id, "第一问");

        Assert.False(accepted.IsError, accepted.ErrorsText());
        await waiter.UntilAsync(() => notices.Count > 0);
        DialogueTurnNotice notice = Assert.Single(notices);
        Assert.False(notice.Succeeded);
        Assert.Contains(notice.Errors, error => error.Description.Contains("模型炸了", StringComparison.Ordinal));
        Assert.False(environment.Dialogue.Sessions.Single(candidate => candidate.Id == session.Id).Busy);
    }

    [Fact(DisplayName = "首条输入成为会话标题")]
    public async Task TheFirstInputBecomesTheSessionTitle()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        environment.Runner.CodeReply = _ => "回复";
        DialogueSessionInfo session = environment.Dialogue.Create().ThrowIfError();

        await environment.Dialogue.SendAsync(session.Id, "帮我看看 README");

        Assert.Equal(
            "帮我看看 README",
            environment.Dialogue.Sessions.Single(candidate => candidate.Id == session.Id).Title);
    }

    [Fact(DisplayName = "历史返回每轮执行输入并区分基础与尾部")]
    public async Task HistoryReturnsInputsPerExecution()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        environment.Runner.CodeReply = _ => "回复";
        DialogueSessionInfo session = environment.Dialogue.Create().ThrowIfError();
        await environment.Dialogue.SendAsync(session.Id, "第一问");
        await environment.Dialogue.SendAsync(session.Id, "第二问");

        ErrorOr<DialogueHistory> history = await environment.Dialogue.ReadHistoryAsync(
            session.Id,
            TestContext.Current.CancellationToken);

        Assert.False(history.IsError, history.ErrorsText());
        Assert.Empty(history.Value.Inputs);
        Assert.Equal(["第一问", "第二问"], history.Value.Tail.Select(tail => tail.Input));
    }

    [Fact(DisplayName = "一次输入建立时给出一轮输入事件")]
    public async Task SendingRaisesTheInputSubmittedEvent()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        environment.Runner.CodeReply = _ => "回复";
        DialogueSessionInfo session = environment.Dialogue.Create().ThrowIfError();
        List<DialogueTurnInput> inputs = [];
        environment.Dialogue.InputSubmitted += inputs.Add;

        await environment.Dialogue.SendAsync(session.Id, "你好");

        DialogueTurnInput input = Assert.Single(inputs);
        Assert.Equal(session.Id, input.Session);
        Assert.Equal("你好", input.Input);
    }

    [Fact(DisplayName = "会话忙碌时发送不产生输入事件")]
    public async Task BusyRefusalDoesNotRaiseInputSubmitted()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        environment.Runner.CodeReply = _ => "回复";
        environment.Runner.Gate.Hold(NodePath.Of("回话"));
        DialogueSessionInfo session = environment.Dialogue.Create().ThrowIfError();
        List<DialogueTurnInput> inputs = [];
        environment.Dialogue.InputSubmitted += inputs.Add;

        Task<ErrorOr<Success>> running = environment.Dialogue.SendAsync(session.Id, "第一问");
        await environment.Runner.Gate.Entered(NodePath.Of("回话"));
        ErrorOr<Success> second = await environment.Dialogue.SendAsync(session.Id, "第二问");

        Assert.True(second.IsError);
        Assert.Single(inputs);
        environment.Runner.Gate.ClearHolds();
        await running.WaitAsync(TestContext.Current.CancellationToken);
    }

    [Fact(DisplayName = "恢复数据不可读时尾部给出该执行与输入")]
    public async Task UnreadableRestoreHistoryCarriesTheExecutionInput()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        environment.Runner.CodeReply = _ => "回复";
        environment.Runner.Payloads.Add(new ExecutionPayload("unknown", "{}"));
        DialogueSessionInfo session = environment.Dialogue.Create().ThrowIfError();
        await environment.Dialogue.SendAsync(session.Id, "第一问");

        ErrorOr<DialogueHistory> history = await environment.Dialogue.ReadHistoryAsync(
            session.Id,
            TestContext.Current.CancellationToken);

        Assert.False(history.IsError, history.ErrorsText());
        DialogueTail tail = Assert.Single(history.Value.Tail);
        Assert.Equal("第一问", tail.Input);
    }

    [Fact(DisplayName = "基础历史轮次输入取回答端口内容")]
    public async Task BaseHistoryInputsComeFromTheAnswerPort()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        environment.Runner.CodeReply = _ => "回复";
        DialogueSessionInfo session = environment.Dialogue.Create().ThrowIfError();
        await environment.Dialogue.SendAsync(session.Id, "写说明");

        ErrorOr<DialogueHistory> history = await environment.Dialogue.ReadHistoryAsync(
            session.Id,
            TestContext.Current.CancellationToken);

        Assert.False(history.IsError, history.ErrorsText());
        DialogueHistory read = history.Value;
        Assert.Equal(read.Conversation.Messages.Count > 0, read.Inputs.Count > 0);
        Assert.All(read.Inputs, input => Assert.False(string.IsNullOrWhiteSpace(input)));
    }

    [Fact(DisplayName = "删除会话不影响其他会话")]
    public async Task DeletingASessionLeavesTheOtherSessions()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        environment.Runner.CodeReply = _ => "回复";
        DialogueSessionInfo first = environment.Dialogue.Create().ThrowIfError();
        DialogueSessionInfo second = environment.Dialogue.Create().ThrowIfError();
        await environment.Dialogue.SendAsync(first.Id, "第一问");
        await environment.Dialogue.SendAsync(second.Id, "第二问");

        (await environment.Dialogue.DeleteAsync(first.Id, TestContext.Current.CancellationToken)).ThrowIfError();

        DialogueSessionInfo remaining = Assert.Single(environment.Dialogue.Sessions);
        Assert.Equal(second.Id, remaining.Id);
    }

    [Fact(DisplayName = "删除当前会话后选中最近剩余的会话")]
    public async Task DeletingTheActiveSessionSelectsTheMostRecentRemainingOne()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        environment.Runner.CodeReply = _ => "回复";
        DialogueSessionInfo first = environment.Dialogue.Create().ThrowIfError();
        await environment.Dialogue.SendAsync(first.Id, "第一问");
        DialogueSessionInfo second = environment.Dialogue.Create().ThrowIfError();
        await environment.Dialogue.SendAsync(second.Id, "第二问");

        (await environment.Dialogue.DeleteAsync(second.Id, TestContext.Current.CancellationToken)).ThrowIfError();

        Assert.Equal(first.Id, environment.Dialogue.Active?.Id);
    }

    [Fact(DisplayName = "重命名会话改变其标题")]
    public async Task RenamingASessionChangesItsTitle()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        DialogueSessionInfo session = environment.Dialogue.Create().ThrowIfError();

        environment.Dialogue.Rename(session.Id, "排查构建失败").ThrowIfError();

        Assert.Equal("排查构建失败", Assert.Single(environment.Dialogue.Sessions).Title);
    }

    [Fact(DisplayName = "完成的一轮通过宿主事件报告")]
    public async Task AFinishedTurnReportsThroughTheHostEvent()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        environment.Runner.CodeReply = _ => "回复";
        List<DialogueTurnNotice> notices = [];
        environment.Dialogue.TurnCompleted += notices.Add;
        DialogueSessionInfo session = environment.Dialogue.Create().ThrowIfError();

        await environment.Dialogue.SendAsync(session.Id, "你好");

        DialogueTurnNotice notice = Assert.Single(notices);
        Assert.Equal(session.Id, notice.Session);
        Assert.True(notice.Succeeded);
    }

    [Fact(DisplayName = "无法读取的恢复快照把执行留在历史尾部")]
    public async Task AnUnreadableRestoreSnapshotLeavesTheExecutionInTheHistoryTail()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        environment.Runner.CodeReply = _ => "回复";
        environment.Runner.Payloads.Add(new ExecutionPayload("llm.agent.session.v1", "不是 JSON"));
        DialogueSessionInfo session = environment.Dialogue.Create().ThrowIfError();
        await environment.Dialogue.SendAsync(session.Id, "第一问");

        ErrorOr<DialogueHistory> history = await environment.Dialogue.ReadHistoryAsync(
            session.Id,
            TestContext.Current.CancellationToken);

        Assert.False(history.IsError, history.ErrorsText());
        Assert.Empty(history.Value.Conversation.Messages);
        Assert.Single(history.Value.Tail);
        Assert.NotEmpty(history.Value.Errors);
    }

    [Fact(DisplayName = "关闭助手写入会话记录")]
    public async Task ClosingTheAssistantWritesSessionRecords()
    {
        using TestEnvironment environment = TestEnvironment.Create(persistTasks: true);
        environment.Runner.CodeReply = _ => "回复";
        DialogueSessionInfo session = environment.Dialogue.Create().ThrowIfError();
        await environment.Dialogue.SendAsync(session.Id, "第一问");

        await environment.Dialogue.CloseAsync();

        string records = KuroePaths.At(environment.Root).AssistantRecordsDirectory;
        Assert.True(environment.DirectoryExists(records), $"{records} 不存在。");
        Assert.NotEmpty(environment.FileNames(records));
    }

    [Fact(DisplayName = "删除已持久化的会话同时删除其记录")]
    public async Task DeletingAPersistedSessionRemovesItsRecord()
    {
        using TestEnvironment environment = TestEnvironment.Create(persistTasks: true);
        DialogueSessionInfo session = environment.Dialogue.Create().ThrowIfError();
        string record = Path.Combine(
            KuroePaths.At(environment.Root).AssistantRecordsDirectory,
            $"{session.Id.Value}.json");
        Assert.True(environment.FileExists(record), $"{record} 不存在。");

        (await environment.Dialogue.DeleteAsync(session.Id, TestContext.Current.CancellationToken)).ThrowIfError();

        Assert.False(environment.FileExists(record), $"{record} 不应存在。");
    }

    [Fact(DisplayName = "新实例从助手记录恢复会话")]
    public async Task ANewInstanceRestoresSessionsFromTheAssistantRecords()
    {
        using TestEnvironment first = TestEnvironment.Create(persistTasks: true);
        first.Runner.CodeReply = _ => "回复";
        DialogueSessionInfo session = first.Dialogue.Create().ThrowIfError();
        await first.Dialogue.SendAsync(session.Id, "第一问");
        await first.Tasks.ShutdownAsync();
        await first.Dialogue.CloseAsync();

        using TestEnvironment second = TestEnvironment.Create(
            seedCatalog: false,
            persistTasks: true,
            root: first.Root,
            files: first.Files,
            leases: first.Leases);
        var report = second.Dialogue.Restore();

        Assert.Empty(report.Failures);
        DialogueSessionInfo restored = Assert.Single(second.Dialogue.Sessions);
        Assert.Equal("第一问", restored.Title);
        TaskSnapshot? task = second.Dialogue.Snapshot(restored.Id);
        Assert.NotNull(task);
        Assert.Equal(TaskState.Running, task.State);
    }

    [Fact(DisplayName = "对话轮次不发任务通知")]
    public async Task DialogueRoundEmitsNoTaskNotice()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        environment.Runner.CodeReply = _ => "回复你好";
        List<ExecutionNotice> notices = [];
        environment.Registry.Notified += notices.Add;

        ErrorOr<Success> reply = await environment.SayAsync("你好", null);

        Assert.False(reply.IsError, reply.ErrorsText());
        Assert.Empty(notices);
    }

    [Fact(DisplayName = "连续轮次不报告任务收口")]
    public async Task ConsecutiveRoundsNeverReportSettlement()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        int round = 0;
        environment.Runner.CodeReply = _ => $"回复{++round}";
        RecordingOutput observer = new();

        for (int index = 1; index <= 8; index++)
        {
            ErrorOr<Success> reply = await environment.SayAsync($"第{index}问", observer.Record);

            Assert.False(reply.IsError, reply.ErrorsText());
        }

        Assert.Equal(
            [.. Enumerable.Range(1, 8).Select(index => $"回复{index}")],
            observer.Texts);
        Assert.Single(environment.Runner.StartedCode.Select(execution => execution.Request.Owner).Distinct());
    }

    [Fact(DisplayName = "一轮把工具调用交给观察者")]
    public async Task ARoundHandsToolCallsToItsObserver()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        environment.Runner.CodeReply = _ => "回复你好";
        environment.Runner.CodeEmits = (_, recordWriter) =>
            recordWriter.AppendToolCall("GetLocalTime", "{}", "2026-10-18 19:10:48", false);
        RecordingOutput observer = new();

        ErrorOr<Success> reply = await environment.SayAsync("你好", observer.Record);

        Assert.False(reply.IsError, reply.ErrorsText());
        ProcessRecordEntry entry = Assert.Single(observer.Entries);
        Assert.Equal("工具", entry.Label);
        Assert.Equal("GetLocalTime {}\n2026-10-18 19:10:48", entry.Text);
    }

    [Fact(DisplayName = "一轮记录节点条目并流式输出内容")]
    public async Task ARoundRecordsNodeEntriesAndStreamsContent()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        environment.Runner.CodeReply = _ => "回复你好";
        environment.Runner.CodeEmits = (_, recordWriter) =>
        {
            recordWriter.AppendPrompt("问题");
            recordWriter.AppendContent(LlmRecordFormats.Reply, "回复", "增量");
        };
        RecordingOutput observer = new();

        ErrorOr<Success> reply = await environment.SayAsync("你好", observer.Record);

        Assert.False(reply.IsError, reply.ErrorsText());
        Assert.Equal(["增量", "回复你好"], observer.Texts);

        IExecution round = Assert.Single(environment.Runner.StartedCode);
        List<ProcessRecordEntry> entries = [.. environment.Dialogue.Snapshot(environment.Session.Id)?.RecordEntries ?? []];
        Assert.Contains(entries, entry => entry.Label == "输入" && entry.Text == "问题");
        Assert.Contains(entries, entry => entry.Text.Contains("增量", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "一轮把推理内容交给观察者")]
    public async Task ARoundHandsReasoningToItsObserver()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        environment.Runner.CodeReply = _ => string.Empty;
        environment.Runner.CodeEmits = (_, recordWriter) =>
            recordWriter.AppendContent(LlmRecordFormats.Reasoning, "思考", "先想");
        RecordingOutput observer = new();

        ErrorOr<Success> reply = await environment.SayAsync("你好", observer.Record);

        Assert.False(reply.IsError, reply.ErrorsText());
        Assert.Equal(["先想"], observer.Reasonings);
        Assert.Empty(observer.Texts);
    }

    [Fact(DisplayName = "已收口对话的错误按展示名报出状态")]
    public void SettledDialogueErrorNamesTheStateInItsDisplayForm()
    {
        Error error = PendingErrors.DialogueSettled(TaskState.Blocked);

        Assert.Equal(FlowErrorCodes.TaskAsk, error.Code);
        Assert.Equal("对话已阻塞，无法继续对话。", error.Description);
    }

    [Fact(DisplayName = "暂停中断运行中的对话轮次恢复后继续")]
    public async Task PauseInterruptsARunningDialogueRoundAndResumeContinues()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        environment.Runner.CodeReply = _ => "回复";
        environment.Runner.Gate.Hold(NodePath.Of("回话"));

        Task<ErrorOr<Success>> running = environment.SayAsync("第一问", null);
        await environment.Runner.Gate.Entered(NodePath.Of("回话"));
        IExecution execution = Assert.Single(environment.Runner.StartedCode);
        ITaskFlowContext owner = environment.Executions.FindOwned(execution.Id).ThrowIfError().Owner;

        lock (owner.Gate)
        {
            owner.Pause().ThrowIfError();
            environment.Driver.Pause(owner);
        }

        await WaitUntilSettledAsync(execution);
        Assert.Equal(ExecutionState.Interrupted, execution.State);
        (await running.WaitAsync(TestContext.Current.CancellationToken)).AssertErrorCode(FlowErrorCodes.TaskAsk);

        lock (owner.Gate)
        {
            owner.ResumeTask().ThrowIfError();
            environment.Driver.ResumeTask(owner);
        }

        environment.Runner.Gate.ClearHolds();

        ErrorOr<Success> reply = await environment.SayAsync("第二问", null);

        Assert.False(reply.IsError, reply.ErrorsText());
        Assert.Equal(2, environment.Runner.StartedCode.Count);
    }

    /// <summary>等执行收口，靠执行的变更通知唤醒。</summary>
    private static async Task WaitUntilSettledAsync(IExecution execution)
    {
        ChangeWaiter waiter = new();
        void OnChanged() => waiter.Raise();

        execution.Changed += OnChanged;
        try
        {
            await waiter.UntilAsync(() => !execution.IsLive);
        }
        finally
        {
            execution.Changed -= OnChanged;
        }
    }

    private static LlmParameters Parameters(TestEnvironment environment, int round)
    {
        LlmExecutionParameters execution = Assert.IsType<LlmExecutionParameters>(
            environment.Runner.StartedParameters[round]);

        return new LlmParameters
        {
            Prompt = execution.Prompt,
            Tools = [.. execution.Tools.Select(tool => new ToolPath(tool))],
            SystemPrompt = execution.SystemPrompt,
            ToolPorts = execution.ToolPorts,
        };
    }

    /// <summary>记下收到的过程，供断言。</summary>
    private sealed class RecordingOutput
    {
        public List<string> Texts { get; } = [];

        public List<string> Reasonings { get; } = [];

        public List<ProcessRecordEntry> Entries { get; } = [];

        public void Record(ProcessRecordChange change)
        {
            if (change.Entry.Format == LlmRecordFormats.Reasoning)
            {
                Reasonings.Add(change.Delta);
                return;
            }

            if (change.Entry.Format == LlmRecordFormats.Reply)
            {
                if (change.Delta.Length > 0)
                {
                    Texts.Add(change.Delta);
                }

                return;
            }

            if (change.Added && change.Entry.Format == LlmRecordFormats.Tool)
            {
                Entries.Add(change.Entry);
            }
        }
    }
}