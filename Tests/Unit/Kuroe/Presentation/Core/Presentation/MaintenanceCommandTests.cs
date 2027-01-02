using ErrorOr;
using Kuroe.Transport.Client.Contract;
using Kuroe.Presentation.Contract;
using Kuroe.Application.Model;

using Xunit;

namespace Kuroe.Presentation.Tests.Presentation;

/// <summary>助手、流程、目录与设置四类命令的路由：按标识分派到对应端口，成功只写一行结果、
/// 失败写错误行与按错误码给出的指引；发送后立即返回、忙碌拒绝并给一行警告，
/// 删除会话、删除提供商、注销模型与删除用户层设置一律再确认且默认停在保留现状项，
/// 导出与导入的占位符凭据给出更换指引，设置写入按库给出的影响给措辞。全程以端口替身驱动。</summary>
public sealed class MaintenanceCommandTests
{
    /// <summary>替身目录端口导出失败的错误码，只由本用例组的替身给出。</summary>
    private const string StubCatalogExportFailure = "Stub.CatalogExportFailure";

    /// <summary>替身目录端口导入失败的错误码，只由本用例组的替身给出。</summary>
    private const string StubCatalogImportFailure = "Stub.CatalogImportFailure";

    private static readonly PagePath AssistantPage =
        PagePath.Empty.Append(PageNames.Root).Append(PageNames.Assistant);

    private static readonly PagePath FlowsPage = PagePath.Empty.Append(PageNames.Root).Append(PageNames.Flows);

    private static readonly PagePath CatalogPage = PagePath.Empty.Append(PageNames.Root).Append(PageNames.Catalog);

    private static readonly PagePath SettingPage = PagePath.Empty
        .Append(PageNames.Root)
        .Append(PageNames.Settings)
        .Append(PageKeys.Setting("Assistant:Language"));

    [Fact(DisplayName = "发送消息读入内容后交给会话端口，并写一行结果")]
    public void SendingAMessageDelegatesAndReportsOnce()
    {
        StubAssistantSessions assistant = new() { CurrentSession = StubAssistantSessions.Session("第一次对话") };
        ScriptedInteraction interaction = new([], ["写一份说明"]);
        RecordingOutput output = new();
        TaskCommandRouter router = Router(interaction, output, assistant: assistant);

        router.Execute(PageCommandKind.SendMessage, new PageCommandContext { Page = AssistantPage });

        Assert.Equal("写一份说明", assistant.Sent);
        Assert.Equal([CommandLabels.SendTitle], interaction.Asked);
        Assert.Equal((AssistantResults.Sent(new TaskId(1)), Tone.Success), Assert.Single(output.Lines));
    }

    [Fact(DisplayName = "内联输入直接发送，不再打开多行输入")]
    public void InlineTextSendsWithoutOpeningTheEditor()
    {
        StubAssistantSessions assistant = new() { CurrentSession = StubAssistantSessions.Session("第一次对话") };
        ScriptedInteraction interaction = new();
        RecordingOutput output = new();
        TaskCommandRouter router = Router(interaction, output, assistant: assistant);

        router.Execute(PageCommandKind.SendMessage, new PageCommandContext { Page = AssistantPage, Text = "直接发送" });

        Assert.Equal("直接发送", assistant.Sent);
        Assert.Empty(interaction.Asked);
        Assert.Equal((AssistantResults.Sent(new TaskId(1)), Tone.Success), Assert.Single(output.Lines));
    }

    [Fact(DisplayName = "没有当前会话时发送内联输入会先新建会话")]
    public void InlineTextCreatesASessionWhenNoneIsActive()
    {
        StubAssistantSessions assistant = new();
        ScriptedInteraction interaction = new();
        RecordingOutput output = new();
        TaskCommandRouter router = Router(interaction, output, assistant: assistant);

        router.Execute(PageCommandKind.SendMessage, new PageCommandContext { Page = AssistantPage, Text = "第一句" });

        Assert.Contains("create", assistant.Calls);
        Assert.Equal("第一句", assistant.Sent);
        Assert.Empty(interaction.Asked);
        Assert.Equal((AssistantResults.Sent(new TaskId(1)), Tone.Success), Assert.Single(output.Lines));
    }

    [Fact(DisplayName = "内联输入为空时不发送")]
    public void EmptyInlineTextIsNotSent()
    {
        StubAssistantSessions assistant = new() { CurrentSession = StubAssistantSessions.Session("第一次对话") };
        ScriptedInteraction interaction = new();
        RecordingOutput output = new();
        TaskCommandRouter router = Router(interaction, output, assistant: assistant);

        router.Execute(PageCommandKind.SendMessage, new PageCommandContext { Page = AssistantPage, Text = " " });

        Assert.Null(assistant.Sent);
        Assert.Empty(interaction.Asked);
        Assert.Empty(output.Lines);
    }

    [Fact(DisplayName = "会话忙碌时拒绝发送并给一行警告，不读入内容")]
    public void BusySessionsRefuseToSend()
    {
        StubAssistantSessions assistant = new()
        {
            CurrentSession = StubAssistantSessions.Session("第一次对话", busy: true),
        };
        ScriptedInteraction interaction = new();
        RecordingOutput output = new();
        TaskCommandRouter router = Router(interaction, output, assistant: assistant);

        router.Execute(PageCommandKind.SendMessage, new PageCommandContext { Page = AssistantPage });

        Assert.Null(assistant.Sent);
        Assert.Empty(interaction.Asked);
        Assert.Equal((AssistantLines.BusyRefused, Tone.Warning), Assert.Single(output.Lines));
    }

    [Fact(DisplayName = "忙碌拒绝的文案与页面状态说明同取展示层的一处，不另写字面量")]
    public void TheBusyWordingComesFromOnePlace()
    {
        StubAssistantSessions assistant = new()
        {
            CurrentSession = StubAssistantSessions.Session("第一次对话", busy: true),
        };
        RecordingOutput output = new();
        TaskCommandRouter router = Router(new ScriptedInteraction(), output, assistant: assistant);

        router.Execute(PageCommandKind.SendMessage, new PageCommandContext { Page = AssistantPage });

        // 拒绝一行直接取展示层的常量，状态说明的行取同一处的另一种措辞，两处都不写字面量副本
        Assert.Equal((AssistantLines.BusyRefused, Tone.Warning), Assert.Single(output.Lines));
        Assert.False(string.IsNullOrWhiteSpace(AssistantLines.BusyRefused));
        Assert.Equal(Labels.Of(TaskState.Running), AssistantLines.Busy);
    }

    [Fact(DisplayName = "切换模式点名一个模式后交给会话端口，说明下一轮生效")]
    public void SwitchingModeDelegatesThePickedMode()
    {
        StubAssistantSessions assistant = new() { CurrentSession = StubAssistantSessions.Session("第一次对话") };
        ScriptedInteraction interaction = new(1);
        RecordingOutput output = new();
        TaskCommandRouter router = Router(interaction, output, assistant: assistant);

        router.Execute(PageCommandKind.SwitchMode, new PageCommandContext { Page = AssistantPage });

        Assert.Equal("edit", assistant.Mode);
        Assert.Equal((AssistantResults.ModeSwitched("更改"), Tone.Success), Assert.Single(output.Lines));
    }

    [Fact(DisplayName = "修改工具以勾选树给出当前清单、工具目录与可选前缀，确认后交给会话端口并说明条目数")]
    public void ChangingToolsDelegatesTheTreeSelection()
    {
        StubAssistantSessions assistant = new() { CurrentSession = StubAssistantSessions.Session("第一次对话") };
        StubToolCatalog tools = new(
            new ToolCatalogEntry("file/read/ReadFile", "ReadFile", "读取文件", "路径*", null),
            new ToolCatalogEntry("file/write/WriteFile", "WriteFile", "写入文件", "内容*", null),
            new ToolCatalogEntry("GetLocalTime", "GetLocalTime", "查询时间", string.Empty, null))
        {
            PrefixList = ["mcp/files"],
        };
        ScriptedInteraction interaction = new();
        interaction.CheckedSelections.Enqueue(["file/read/ReadFile", "GetLocalTime", "mcp/files"]);
        RecordingOutput output = new();
        TaskCommandRouter router = Router(interaction, output, assistant: assistant, tools: tools);

        router.Execute(PageCommandKind.ChangeTools, new PageCommandContext { Page = AssistantPage });

        Assert.Equal("GetLocalTime\nfile/read/ReadFile\nmcp/files", assistant.Tools);
        Assert.Contains("changeTools", assistant.Calls);
        Assert.Equal([CommandLabels.ChangeTools], interaction.Asked);
        (string title, string hint, CheckTree tree) = Assert.Single(interaction.CheckedAsks);
        Assert.Equal(CommandLabels.ChangeTools, title);
        Assert.Equal(CommandLabels.ChangeToolsHint, hint);
        Assert.Contains(tree.Roots, root => root.Path == "file");
        Assert.Contains(tree.Roots, root => root.Path == "GetLocalTime" && root.Checked);
        Assert.Contains(tree.Roots, root => root.Path == "file" && !root.Checked);
        Assert.Contains(tree.Roots, root => root.Path == "mcp" && root.Children.Any(child => child.Path == "mcp/files"));
        Assert.Equal((AssistantResults.ToolsChanged(3), Tone.Success), Assert.Single(output.Lines));
    }

    [Fact(DisplayName = "修改工具取消即不调用会话端口，失败写错误行")]
    public void ChangingToolsCoversCancelAndFailure()
    {
        StubAssistantSessions assistant = new() { CurrentSession = StubAssistantSessions.Session("第一次对话") };
        RecordingOutput output = new();
        TaskCommandRouter router = Router(new ScriptedInteraction(), output, assistant: assistant);

        router.Execute(PageCommandKind.ChangeTools, new PageCommandContext { Page = AssistantPage });

        Assert.DoesNotContain("changeTools", assistant.Calls);
        Assert.Empty(output.Lines);

        StubAssistantSessions rejecting = new() { CurrentSession = StubAssistantSessions.Session("第一次对话") };
        rejecting.Results.Enqueue([Error.Validation("Dialogue.Tools", "工具路径 /bad 不合法。")]);
        ScriptedInteraction selected = new();
        selected.CheckedSelections.Enqueue(["/bad"]);
        RecordingOutput failed = new();
        TaskCommandRouter refusing = Router(selected, failed, assistant: rejecting);

        refusing.Execute(PageCommandKind.ChangeTools, new PageCommandContext { Page = AssistantPage });

        Assert.Contains("changeTools", rejecting.Calls);
        Assert.Equal(Tone.Error, failed.Lines[0].Tone);
    }

    [Fact(DisplayName = "修改工具确认空勾选合法，表示会话不放行任何工具")]
    public void ChangingToolsAcceptsAnEmptyList()
    {
        StubAssistantSessions assistant = new() { CurrentSession = StubAssistantSessions.Session("第一次对话") };
        ScriptedInteraction interaction = new();
        interaction.CheckedSelections.Enqueue([]);
        RecordingOutput output = new();
        TaskCommandRouter router = Router(interaction, output, assistant: assistant);

        router.Execute(PageCommandKind.ChangeTools, new PageCommandContext { Page = AssistantPage });

        Assert.Equal(string.Empty, assistant.Tools);
        Assert.Contains("changeTools", assistant.Calls);
        Assert.Equal((AssistantResults.ToolsChanged(0), Tone.Success), Assert.Single(output.Lines));
    }

    [Fact(DisplayName = "修改工具读不到工具目录时写错误行，不打开勾选树")]
    public void ChangingToolsReportsACatalogFailureWithoutOpeningTheTree()
    {
        StubAssistantSessions assistant = new() { CurrentSession = StubAssistantSessions.Session("第一次对话") };
        ScriptedInteraction interaction = new();
        RecordingOutput output = new();
        IClientSession session = new PartialClientSession(TestClient.Of(assistant: assistant))
        {
            ToolsPort = new FailingClientPorts
            {
                ToolsErrors = [Error.Failure("Stub.Tools", "工具表不可用。")],
            }.Tools,
        };
        TaskCommandRouter router = new(session, interaction, new DiagnosticsReport(output));

        router.Execute(PageCommandKind.ChangeTools, new PageCommandContext { Page = AssistantPage });

        Assert.Empty(interaction.CheckedAsks);
        Assert.DoesNotContain("changeTools", assistant.Calls);
        Assert.Contains(output.Lines, line => line.Tone == Tone.Error && line.Text.Contains("工具表不可用。", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "没有当前会话时修改工具什么都不做")]
    public void ChangingToolsWithoutASessionDoesNothing()
    {
        StubAssistantSessions assistant = new();
        ScriptedInteraction interaction = new();
        RecordingOutput output = new();
        TaskCommandRouter router = Router(interaction, output, assistant: assistant);

        router.Execute(PageCommandKind.ChangeTools, new PageCommandContext { Page = AssistantPage });

        Assert.Empty(interaction.Asked);
        Assert.Empty(output.Lines);
    }

    [Fact(DisplayName = "重命名会话读入新标题后交给会话端口")]
    public void RenamingASessionDelegatesTheTitle()
    {
        StubAssistantSessions assistant = new() { CurrentSession = StubAssistantSessions.Session("第一次对话") };
        ScriptedInteraction interaction = new([], ["改名后"]);
        RecordingOutput output = new();
        TaskCommandRouter router = Router(interaction, output, assistant: assistant);

        router.Execute(PageCommandKind.RenameSession, new PageCommandContext { Page = AssistantPage });

        Assert.Equal("改名后", assistant.Renamed);
        Assert.Equal((AssistantResults.Renamed, Tone.Success), Assert.Single(output.Lines));
    }

    [Fact(DisplayName = "删除会话再确认，默认停在保留现状项，拒绝时什么都不做")]
    public void DeletingASessionAsksFirstAndKeepsItByDefault()
    {
        StubAssistantSessions assistant = new() { CurrentSession = StubAssistantSessions.Session("第一次对话") };
        ScriptedInteraction declined = new([], [], [false]);
        RecordingOutput output = new();
        TaskCommandRouter router = Router(declined, output, assistant: assistant);

        router.Execute(PageCommandKind.DeleteSession, new PageCommandContext { Page = AssistantPage });

        Assert.DoesNotContain("delete", assistant.Calls);
        Assert.Empty(output.Lines);
        Assert.Equal(CommandLabels.ConfirmDeleteSession, Assert.Single(declined.Asked));

        ScriptedInteraction accepted = new([], [], [true]);
        RecordingOutput confirmed = new();
        TaskCommandRouter accepting = Router(accepted, confirmed, assistant: assistant);

        PageCommandOutcome outcome = accepting.Execute(PageCommandKind.DeleteSession, new PageCommandContext { Page = AssistantPage });

        Assert.Contains("delete", assistant.Calls);
        Assert.Equal((AssistantResults.Deleted, Tone.Success), Assert.Single(confirmed.Lines));
        Assert.Equal(PageCommandDisposition.Back, outcome.Disposition);
        Assert.Equal(1, outcome.Levels);
    }

    [Fact(DisplayName = "会话标识不合法时写错误行且不调用会话端口")]
    public void MalformedSessionSubjectReportsAnError()
    {
        StubAssistantSessions assistant = new() { CurrentSession = StubAssistantSessions.Session("第一次对话") };
        RecordingOutput output = new();
        TaskCommandRouter router = Router(new ScriptedInteraction(), output, assistant: assistant);

        router.Execute(
            PageCommandKind.SendMessage,
            new PageCommandContext { Page = AssistantPage, Subject = "不是会话标识", Text = "你好" });

        Assert.DoesNotContain("send", assistant.Calls);
        Assert.Contains(output.Lines, line => line.Tone == Tone.Error);
        Assert.DoesNotContain(output.Lines, line => line.Tone == Tone.Success);
    }

    [Fact(DisplayName = "读会话列表失败时选择会话写错误行而不当空列表")]
    public void SessionListFailureIsReported()
    {
        IClientSession session = FailingClient.Of(new FailingClientPorts
        {
            DialogueAllErrors = [Error.Failure("Stub.DialogueList", "会话列表不可用。")],
        });
        RecordingOutput output = new();
        TaskCommandRouter router = new(session, new ScriptedInteraction(), new DiagnosticsReport(output));

        router.Execute(PageCommandKind.SelectSession, new PageCommandContext { Page = AssistantPage.Append(PageNames.SessionList) });

        Assert.Contains(output.Lines, line => line.Tone == Tone.Error && line.Text.Contains("会话列表不可用。", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "读会话失败时发送与删除都写错误行")]
    public void ActiveSessionFailureIsReported()
    {
        IClientSession session = FailingClient.Of(new FailingClientPorts
        {
            DialogueActiveErrors = [Error.Failure("Stub.DialogueActive", "当前会话不可用。")],
        });
        RecordingOutput output = new();
        TaskCommandRouter router = new(session, new ScriptedInteraction(), new DiagnosticsReport(output));

        router.Execute(PageCommandKind.SendMessage, new PageCommandContext { Page = AssistantPage, Text = "你好" });
        router.Execute(PageCommandKind.DeleteSession, new PageCommandContext { Page = AssistantPage });

        Assert.Equal(2, output.Lines.Count(line => line.Tone == Tone.Error && line.Text.Contains("当前会话不可用。", StringComparison.Ordinal)));
    }

    [Fact(DisplayName = "读目录失败时切换模型与注销模型写错误行而不给假空的注册指引")]
    public void CatalogReadFailureIsReported()
    {
        IClientSession session = FailingClient.Of(new FailingClientPorts
        {
            CatalogReadErrors = [Error.Failure("Stub.CatalogRead", "目录不可用。")],
        });
        RecordingOutput output = new();
        TaskCommandRouter router = new(session, new ScriptedInteraction(), new DiagnosticsReport(output));

        router.Execute(PageCommandKind.SwitchModel, new PageCommandContext { Page = AssistantPage });
        router.Execute(PageCommandKind.RemoveModel, new PageCommandContext { Page = CatalogPage });

        Assert.Equal(2, output.Lines.Count(line => line.Tone == Tone.Error && line.Text.Contains("目录不可用。", StringComparison.Ordinal)));
        Assert.DoesNotContain(output.Lines, line => line.Text == CatalogResults.RegisterModel());
    }

    [Fact(DisplayName = "新建会话成功写一行结果，模型未选择时给错误行与选择指引")]
    public void CreatingASessionReportsTheOutcome()
    {
        StubAssistantSessions assistant = new();
        RecordingOutput output = new();
        TaskCommandRouter router = Router(new ScriptedInteraction(), output, assistant: assistant);

        router.Execute(PageCommandKind.NewSession, new PageCommandContext { Page = AssistantPage });

        Assert.Contains("create", assistant.Calls);
        Assert.Contains(output.Lines, line => line.Tone == Tone.Success && line.Text.Contains("新对话", StringComparison.Ordinal));

        StubAssistantSessions rejected = new();
        rejected.Results.Enqueue([Error.Validation("Runtime.Model", "当前未选择模型。")]);

        RecordingOutput failed = new();
        TaskCommandRouter refusing = Router(new ScriptedInteraction(), failed, assistant: rejected);

        refusing.Execute(PageCommandKind.NewSession, new PageCommandContext { Page = AssistantPage });

        Assert.Contains(failed.Lines, line => line.Tone == Tone.Error);
        Assert.Contains(failed.Lines, line => line.Tone == Tone.Hint && line.Text.Contains(CommandLabels.AddModel, StringComparison.Ordinal));
    }

    [Fact(DisplayName = "选择会话点名一个会话后交给会话端口")]
    public void SelectingASessionDelegatesTheChoice()
    {
        StubAssistantSessions assistant = new();
        assistant.Sessions.Add(StubAssistantSessions.Session("第一次对话"));
        assistant.Sessions.Add(StubAssistantSessions.Session("第二次对话"));
        ScriptedInteraction interaction = new(1);
        RecordingOutput output = new();
        TaskCommandRouter router = Router(interaction, output, assistant: assistant);

        router.Execute(PageCommandKind.SelectSession, new PageCommandContext { Page = AssistantPage.Append(PageNames.SessionList) });

        Assert.Contains("select", assistant.Calls);
        Assert.Contains(output.Lines, line => line.Tone == Tone.Success && line.Text.Contains("第二次对话", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "会话行给出对象主体时直接选择该会话，不再点名")]
    public void SelectingASessionWithASubjectSkipsThePicker()
    {
        StubAssistantSessions assistant = new();
        assistant.Sessions.Add(StubAssistantSessions.Session("第一次对话") with { Id = new TaskId(1) });
        assistant.Sessions.Add(StubAssistantSessions.Session("第二次对话") with { Id = new TaskId(2) });
        ScriptedInteraction interaction = new();
        RecordingOutput output = new();
        TaskCommandRouter router = Router(interaction, output, assistant: assistant);

        router.Execute(
            PageCommandKind.SelectSession,
            new PageCommandContext
            {
                Page = AssistantPage.Append(PageNames.SessionList),
                Subject = assistant.Sessions[1].Id.Value,
            });

        Assert.Empty(interaction.Asked);
        Assert.Contains("select", assistant.Calls);
        Assert.Equal("第二次对话", assistant.CurrentSession?.Title);
        Assert.Contains(output.Lines, line => line.Tone == Tone.Success && line.Text.Contains("第二次对话", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "提供商表单的必填字段为空时不调用目录端口并给警告")]
    public void BlankProviderFieldsAreNotSubmitted()
    {
        StubCatalogPort catalog = new();
        ScriptedInteraction interaction = new();
        RecordingOutput output = new();
        TaskCommandRouter router = Router(interaction, output, catalog: catalog);

        PageCommandOutcome outcome = router.Execute(
            PageCommandKind.SubmitProvider,
            new PageCommandContext
            {
                Page = CatalogPage.Append(PageKeys.AddProvider),
                Values = ["", "https://example.test", "secret-key"],
            });

        Assert.Equal(PageCommandDisposition.Stay, outcome.Disposition);
        Assert.Empty(catalog.Calls);
        Assert.Equal((CatalogLines.MissingProviderFields, Tone.Warning), Assert.Single(output.Lines));
    }

    [Fact(DisplayName = "导入流程读入文件路径后交给流程库，成功写一行结果与逐条说明")]
    public void ImportingFlowsDelegatesThePath()
    {
        StubFlowLibrary library = new() { Target = "流程目标", Notes = ["新增流程 默认"] };
        ScriptedInteraction interaction = new([], ["flows.flow.json"]);
        RecordingOutput output = new();
        TaskCommandRouter router = Router(interaction, output, library: library);

        router.Execute(PageCommandKind.ImportFlow, new PageCommandContext { Page = FlowsPage });

        Assert.Equal("flows.flow.json", library.ImportedFile);
        Assert.Equal((CommandLabels.ImportFlowTitle, false), Assert.Single(interaction.FileAsks));
        Assert.Equal(
            [
                (FlowResults.Imported("流程目标", 1, 1), Tone.Success),
                ("新增流程 默认", Tone.Hint),
            ],
            output.Lines);
    }

    [Fact(DisplayName = "导入流程失败写错误行与指引，不写成功结果")]
    public void ImportFailureWritesTheErrorAndTheGuide()
    {
        StubFlowLibrary library = new();
        library.ImportResults.Enqueue([Error.Validation(FlowErrorCodes.FlowInvalidPath, "路径非法。")]);
        RecordingOutput output = new();
        TaskCommandRouter router = Router(new ScriptedInteraction([], ["坏路径"]), output, library: library);

        router.Execute(PageCommandKind.ImportFlow, new PageCommandContext { Page = FlowsPage });

        Assert.Equal(2, output.Lines.Count);
        Assert.Equal(Tone.Error, output.Lines[0].Tone);
        Assert.Equal(Tone.Hint, output.Lines[1].Tone);
        Assert.Contains(PageNames.Flows, output.Lines[1].Text, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "添加提供商命令进入表单页，不读入任何内容")]
    public void AddingAProviderOpensTheFormPage()
    {
        StubCatalogPort catalog = new();
        ScriptedInteraction interaction = new();
        RecordingOutput output = new();
        TaskCommandRouter router = Router(interaction, output, catalog: catalog);

        PageCommandOutcome outcome = router.Execute(PageCommandKind.AddProvider, new PageCommandContext { Page = CatalogPage });

        Assert.Equal(PageCommandDisposition.Enter, outcome.Disposition);
        Assert.Equal(PageKeys.AddProvider, outcome.Target!.Key);
        Assert.Equal(PageNames.AddProvider, outcome.Target.Name);
        Assert.Empty(catalog.Calls);
        Assert.Empty(interaction.Forms);
        Assert.Empty(output.Lines);
    }

    [Fact(DisplayName = "提交添加提供商表单后写入目录并回到目录页")]
    public void SubmittingTheProviderFormWritesAndReturns()
    {
        StubCatalogPort catalog = new();
        ScriptedInteraction interaction = new();
        RecordingOutput output = new();
        TaskCommandRouter router = Router(interaction, output, catalog: catalog);

        PageCommandOutcome outcome = router.Execute(
            PageCommandKind.SubmitProvider,
            new PageCommandContext
            {
                Page = CatalogPage.Append(PageKeys.AddProvider),
                Values = ["示例提供商", "https://example.test", "secret-key"],
            });

        Assert.Contains("addProvider", catalog.Calls);
        Assert.Equal(PageCommandDisposition.Back, outcome.Disposition);
        Assert.Equal(1, outcome.Levels);
        Assert.Empty(interaction.Forms);
        Assert.Equal((CatalogResults.ProviderAdded("示例提供商"), Tone.Success), Assert.Single(output.Lines));
    }

    [Fact(DisplayName = "更换凭据缺少提供商主体时不读入凭据")]
    public void ChangingAKeyWithoutAProviderDoesNothing()
    {
        StubCatalogPort catalog = Catalog();
        ScriptedInteraction interaction = new();
        RecordingOutput output = new();
        TaskCommandRouter router = Router(interaction, output, catalog: catalog);

        router.Execute(PageCommandKind.SetProviderKey, new PageCommandContext { Page = CatalogPage });

        Assert.Empty(catalog.Calls);
        Assert.Empty(interaction.SecretAsks);
        Assert.Contains(output.Lines, line => line.Tone == Tone.Error);
    }

    [Fact(DisplayName = "导出目录取消读入即不调用端口，失败时写错误行与指引")]
    public void ExportingTheCatalogCoversCancelAndFailure()
    {
        StubCatalogPort canceled = Catalog();
        RecordingOutput none = new();
        TaskCommandRouter canceling = Router(new ScriptedInteraction(), none, catalog: canceled);

        canceling.Execute(PageCommandKind.ExportCatalog, new PageCommandContext { Page = CatalogPage });

        Assert.DoesNotContain("export", canceled.Calls);
        Assert.Empty(none.Lines);

        StubCatalogPort failing = Catalog();
        failing.Results.Enqueue([Error.Validation(StubCatalogExportFailure, "目标不可写。")]);
        RecordingOutput failed = new();
        TaskCommandRouter router = Router(new ScriptedInteraction([], ["坏目标"]), failed, catalog: failing);

        router.Execute(PageCommandKind.ExportCatalog, new PageCommandContext { Page = CatalogPage });

        Assert.Contains("export", failing.Calls);
        Assert.Equal(Tone.Error, failed.Lines[0].Tone);
        Assert.DoesNotContain(failed.Lines, line => line.Tone == Tone.Success);
    }

    [Fact(DisplayName = "导入目录取消读入即不调用端口，失败时写错误行与指引")]
    public void ImportingTheCatalogCoversCancelAndFailure()
    {
        StubCatalogPort canceled = Catalog();
        RecordingOutput none = new();
        TaskCommandRouter canceling = Router(new ScriptedInteraction(), none, catalog: canceled);

        canceling.Execute(PageCommandKind.ImportCatalog, new PageCommandContext { Page = CatalogPage });

        Assert.DoesNotContain("import", canceled.Calls);
        Assert.Empty(none.Lines);

        StubCatalogPort failing = Catalog();
        failing.Results.Enqueue([Error.Validation(StubCatalogImportFailure, "来源不可读。")]);
        RecordingOutput failed = new();
        TaskCommandRouter router = Router(new ScriptedInteraction([], ["坏来源"]), failed, catalog: failing);

        router.Execute(PageCommandKind.ImportCatalog, new PageCommandContext { Page = CatalogPage });

        Assert.Contains("import", failing.Calls);
        Assert.Equal(Tone.Error, failed.Lines[0].Tone);
        Assert.DoesNotContain(failed.Lines, line => line.Tone == Tone.Success);
    }

    [Fact(DisplayName = "切换模式与重命名会话取消即不调用会话端口")]
    public void SwitchingModeAndRenamingCancelWithoutCallingThePort()
    {
        StubAssistantSessions assistant = new() { CurrentSession = StubAssistantSessions.Session("第一次对话") };
        RecordingOutput output = new();
        TaskCommandRouter router = Router(new ScriptedInteraction(), output, assistant: assistant);

        router.Execute(PageCommandKind.SwitchMode, new PageCommandContext { Page = AssistantPage });
        router.Execute(PageCommandKind.RenameSession, new PageCommandContext { Page = AssistantPage });

        Assert.DoesNotContain("selectMode", assistant.Calls);
        Assert.DoesNotContain("rename", assistant.Calls);
        Assert.Empty(output.Lines);
    }

    [Fact(DisplayName = "会话列表没有会话时选择会话什么都不做")]
    public void SelectingWithoutSessionsDoesNothing()
    {
        StubAssistantSessions assistant = new();
        ScriptedInteraction interaction = new();
        RecordingOutput output = new();
        TaskCommandRouter router = Router(interaction, output, assistant: assistant);

        router.Execute(PageCommandKind.SelectSession, new PageCommandContext { Page = AssistantPage.Append(PageNames.SessionList) });

        Assert.Empty(interaction.Asked);
        Assert.DoesNotContain("select", assistant.Calls);
        Assert.Empty(output.Lines);
    }

    [Fact(DisplayName = "设置写入取消读入即不调用设置端口")]
    public void WritingASettingCancelsWithoutCallingThePort()
    {
        StubSettingsPort settings = new();
        RecordingOutput output = new();
        TaskCommandRouter router = Router(new ScriptedInteraction(), output, settings: settings);

        router.Execute(PageCommandKind.SetSetting, new PageCommandContext { Page = SettingPage });

        Assert.Empty(settings.Calls);
        Assert.Empty(output.Lines);
    }

    [Fact(DisplayName = "导入流程取消读入即不调用流程库")]
    public void ImportingFlowsCancelsWithoutCallingTheLibrary()
    {
        StubFlowLibrary library = new();
        RecordingOutput output = new();
        TaskCommandRouter router = Router(new ScriptedInteraction(), output, library: library);

        router.Execute(PageCommandKind.ImportFlow, new PageCommandContext { Page = FlowsPage });

        Assert.Empty(library.Calls);
        Assert.Empty(output.Lines);
    }

    [Fact(DisplayName = "提供商详情指定主体时更换凭据不再点名提供商")]
    public void ChangingAProviderKeyWithASubjectSkipsThePicker()
    {
        StubCatalogPort catalog = Catalog();
        ScriptedInteraction interaction = new([], ["new-key"]);
        RecordingOutput output = new();
        TaskCommandRouter router = Router(interaction, output, catalog: catalog);

        router.Execute(PageCommandKind.SetProviderKey, new PageCommandContext { Page = CatalogPage, Subject = "示例提供商" });

        Assert.Contains("setProviderKey", catalog.Calls);
        Assert.Equal([CommandLabels.NewProviderKeyTitle], interaction.Asked);
        Assert.Equal((CatalogResults.KeyChanged("示例提供商"), Tone.Success), Assert.Single(output.Lines));
    }

    [Fact(DisplayName = "删除提供商再确认，默认停在保留现状项")]
    public void RemovingAProviderAsksFirst()
    {
        StubCatalogPort catalog = Catalog();
        RecordingOutput declined = new();
        TaskCommandRouter refusing = Router(new ScriptedInteraction([], [], [false]), declined, catalog: catalog);

        refusing.Execute(PageCommandKind.RemoveProvider, new PageCommandContext { Page = CatalogPage, Subject = "示例提供商" });

        Assert.DoesNotContain("removeProvider", catalog.Calls);
        Assert.Empty(declined.Lines);

        ScriptedInteraction accepted = new([], [], [true]);
        RecordingOutput output = new();
        TaskCommandRouter router = Router(accepted, output, catalog: catalog);

        router.Execute(PageCommandKind.RemoveProvider, new PageCommandContext { Page = CatalogPage, Subject = "示例提供商" });

        Assert.Contains("removeProvider", catalog.Calls);
        Assert.Equal((CatalogResults.ProviderRemoved("示例提供商"), Tone.Success), Assert.Single(output.Lines));
    }

    [Fact(DisplayName = "注册模型在一张表单读入两个模型名，留空时以空串交出")]
    public void RegisteringAModelReadsBothNames()
    {
        StubCatalogPort catalog = Catalog();
        ScriptedInteraction interaction = new([], ["本地模型", ""]);
        RecordingOutput output = new();
        TaskCommandRouter router = Router(interaction, output, catalog: catalog);

        router.Execute(PageCommandKind.AddModel, new PageCommandContext { Page = CatalogPage, Subject = "示例提供商" });

        Assert.Contains("addModel", catalog.Calls);
        Assert.Equal([CommandLabels.AddModel], interaction.Asked);
        (string _, IReadOnlyList<FormField> Fields) = Assert.Single(interaction.Forms);
        Assert.Equal(
            [CommandLabels.ModelNameTitle, CommandLabels.ProviderModelNameTitle],
            Fields.Select(field => field.Label));
        Assert.True(Fields[1].Optional);
        Assert.Equal((CatalogResults.ModelAdded("本地模型"), Tone.Success), Assert.Single(output.Lines));
    }

    [Fact(DisplayName = "注册模型在提供商模型名处取消即放弃整张表")]
    public void CancelingTheProviderModelNameAbandonsRegistration()
    {
        StubCatalogPort catalog = Catalog();
        ScriptedInteraction interaction = new([], ["本地模型"]);
        RecordingOutput output = new();
        TaskCommandRouter router = Router(interaction, output, catalog: catalog);

        router.Execute(PageCommandKind.AddModel, new PageCommandContext { Page = CatalogPage, Subject = "示例提供商" });

        Assert.DoesNotContain("addModel", catalog.Calls);
        Assert.Empty(output.Lines);
        Assert.Single(interaction.Forms);
    }

    [Fact(DisplayName = "提供商详情指定主体时注册模型不再点名提供商")]
    public void RegisteringAModelWithASubjectSkipsThePicker()
    {
        StubCatalogPort catalog = Catalog();
        ScriptedInteraction interaction = new([], ["本地模型", ""]);
        RecordingOutput output = new();
        TaskCommandRouter router = Router(interaction, output, catalog: catalog);

        router.Execute(PageCommandKind.AddModel, new PageCommandContext { Page = CatalogPage, Subject = "示例提供商" });

        Assert.Contains("addModel", catalog.Calls);
        Assert.Equal([CommandLabels.AddModel], interaction.Asked);
        Assert.Equal((CatalogResults.ModelAdded("本地模型"), Tone.Success), Assert.Single(output.Lines));
    }

    [Fact(DisplayName = "选择模型成功写一行结果，未注册时给错误行与注册指引")]
    public void SelectingAModelReportsTheOutcome()
    {
        StubCatalogPort catalog = Catalog();
        RecordingOutput output = new();
        TaskCommandRouter router = Router(new ScriptedInteraction(0), output, catalog: catalog);

        router.Execute(PageCommandKind.SelectModel, new PageCommandContext { Page = CatalogPage });

        Assert.Contains("selectModel", catalog.Calls);
        Assert.Equal((CatalogResults.ModelSelected("示例模型"), Tone.Success), Assert.Single(output.Lines));

        StubCatalogPort rejecting = Catalog();
        rejecting.Results.Enqueue([Error.Validation("Catalog.ModelNotFound", "没有这个模型。")]);
        RecordingOutput failed = new();
        TaskCommandRouter refusing = Router(new ScriptedInteraction(0), failed, catalog: rejecting);

        refusing.Execute(PageCommandKind.SelectModel, new PageCommandContext { Page = CatalogPage });

        Assert.Contains(failed.Lines, line => line.Tone == Tone.Error);
        Assert.Contains(
            failed.Lines,
            line => line.Tone == Tone.Hint && line.Text.Contains(CommandLabels.AddModel, StringComparison.Ordinal));
    }

    [Fact(DisplayName = "取消选择模型写一行结果，本来就未选择时只交代现状")]
    public void UnselectingAModelReportsTheCurrentState()
    {
        StubCatalogPort catalog = Catalog();
        ScriptedInteraction interaction = new(1);
        RecordingOutput output = new();
        TaskCommandRouter router = Router(interaction, output, catalog: catalog);

        router.Execute(PageCommandKind.SelectModel, new PageCommandContext { Page = CatalogPage });

        Assert.Contains("unselectModel", catalog.Calls);
        Assert.Equal((CatalogResults.ModelUnselected, Tone.Success), Assert.Single(output.Lines));

        StubCatalogPort unchanged = Catalog();
        unchanged.SelectionChanged = false;
        RecordingOutput state = new();
        TaskCommandRouter keeping = Router(new ScriptedInteraction(1), state, catalog: unchanged);

        keeping.Execute(PageCommandKind.SelectModel, new PageCommandContext { Page = CatalogPage });

        Assert.Equal(
            (CatalogResults.ModelAlreadyNone("示例模型"), Tone.Success),
            Assert.Single(state.Lines));
    }

    [Fact(DisplayName = "模型行给出对象主体时直接选择该模型，不再点名")]
    public void SelectingAModelWithASubjectSkipsThePicker()
    {
        StubCatalogPort catalog = Catalog();
        RecordingOutput output = new();
        ScriptedInteraction interaction = new();
        TaskCommandRouter router = Router(interaction, output, catalog: catalog);

        router.Execute(PageCommandKind.SelectModel, new PageCommandContext { Page = CatalogPage, Subject = "示例模型" });

        Assert.Empty(interaction.Asked);
        Assert.Contains("selectModel", catalog.Calls);
        Assert.Equal((CatalogResults.ModelSelected("示例模型"), Tone.Success), Assert.Single(output.Lines));
    }

    [Fact(DisplayName = "注销模型再确认，注销的是当前模型时选择一并取消")]
    public void RemovingTheCurrentModelAlsoUnselectsIt()
    {
        StubCatalogPort catalog = Catalog();
        RecordingOutput declined = new();
        TaskCommandRouter refusing = Router(new ScriptedInteraction([0], [], [false]), declined, catalog: catalog);

        refusing.Execute(PageCommandKind.RemoveModel, new PageCommandContext { Page = CatalogPage });

        Assert.DoesNotContain("removeModel", catalog.Calls);
        Assert.Empty(declined.Lines);

        ScriptedInteraction accepted = new([0], [], [true]);
        RecordingOutput output = new();
        TaskCommandRouter router = Router(accepted, output, catalog: catalog);

        router.Execute(PageCommandKind.RemoveModel, new PageCommandContext { Page = CatalogPage });

        Assert.Contains("removeModel", catalog.Calls);
        Assert.Equal(
            (CatalogResults.CurrentModelRemoved("示例模型"), Tone.Success),
            Assert.Single(output.Lines));
    }

    [Fact(DisplayName = "注销当前模型而取消选择未生效时交代未生效并逐条报错")]
    public void AFailedUnselectAfterRemovalIsReported()
    {
        StubCatalogPort catalog = Catalog();
        catalog.RemovalFailures = [Error.Failure("Settings.Write", "写入失败。")];
        RecordingOutput output = new();
        TaskCommandRouter router = Router(new ScriptedInteraction([0], [], [true]), output, catalog: catalog);

        router.Execute(PageCommandKind.RemoveModel, new PageCommandContext { Page = CatalogPage });

        Assert.Equal(
            (CatalogResults.CurrentModelKept("示例模型"), Tone.Warning),
            output.Lines[0]);
        Assert.Equal(Tone.Error, output.Lines[1].Tone);
    }

    [Fact(DisplayName = "注销不是当前模型的模型只写一行结果")]
    public void RemovingAnotherModelWritesOneLine()
    {
        StubCatalogPort catalog = new()
        {
            Snapshot = new CatalogView(
                [],
                [new ModelEntry("另一个模型", "示例提供商", "provider-model", false)],
                "示例模型"),
        };
        RecordingOutput output = new();
        TaskCommandRouter router = Router(new ScriptedInteraction([0], [], [true]), output, catalog: catalog);

        router.Execute(PageCommandKind.RemoveModel, new PageCommandContext { Page = CatalogPage });

        Assert.Equal((CatalogResults.ModelRemoved("另一个模型"), Tone.Success), Assert.Single(output.Lines));
    }

    [Fact(DisplayName = "注销模型带提供商主体时只列出该提供商的模型")]
    public void RemovingAModelWithAProviderSubjectFiltersThePicker()
    {
        StubCatalogPort catalog = new()
        {
            Snapshot = new CatalogView(
                [],
                [
                    new ModelEntry("甲模型", "提供商甲", "provider-a", false),
                    new ModelEntry("乙模型", "提供商乙", "provider-b", true),
                ],
                "乙模型"),
        };
        ScriptedInteraction interaction = new([0], [], [true]);
        RecordingOutput output = new();
        TaskCommandRouter router = Router(interaction, output, catalog: catalog);

        router.Execute(PageCommandKind.RemoveModel, new PageCommandContext { Page = CatalogPage, Subject = "提供商乙" });

        Assert.Equal("乙模型", catalog.RemovedModel);
        Assert.Equal((CatalogResults.CurrentModelRemoved("乙模型"), Tone.Success), Assert.Single(output.Lines));
    }

    [Fact(DisplayName = "导出目录写一行结果，凭据已替换为占位符")]
    public void ExportingTheCatalogStatesTheTarget()
    {
        StubCatalogPort catalog = Catalog();
        ScriptedInteraction interaction = new([], ["catalog.json"]);
        RecordingOutput output = new();
        TaskCommandRouter router = Router(interaction, output, catalog: catalog);

        router.Execute(PageCommandKind.ExportCatalog, new PageCommandContext { Page = CatalogPage });

        Assert.Equal("catalog.json", catalog.ExportedTarget);
        Assert.Equal((CommandLabels.ExportTitle, true), Assert.Single(interaction.FileAsks));
        Assert.Equal((CatalogResults.Exported("导出文件"), Tone.Success), Assert.Single(output.Lines));
    }

    [Fact(DisplayName = "导入目录给出逐条说明与占位符凭据的更换指引")]
    public void ImportingTheCatalogNotesThePlaceholders()
    {
        StubCatalogPort catalog = Catalog();
        catalog.Notes = ["提供商 示例提供商 未导入：已存在。"];
        catalog.Placeholders = ["占位提供商"];
        ScriptedInteraction interaction = new([], ["import.json"]);
        RecordingOutput output = new();
        TaskCommandRouter router = Router(interaction, output, catalog: catalog);

        router.Execute(PageCommandKind.ImportCatalog, new PageCommandContext { Page = CatalogPage });

        Assert.Equal("import.json", catalog.ImportedSource);
        Assert.Equal((CommandLabels.ImportCatalogTitle, false), Assert.Single(interaction.FileAsks));
        Assert.Equal(
            [
                (CatalogResults.Imported("import.json"), Tone.Success),
                ("提供商 示例提供商 未导入：已存在。", Tone.Hint),
                (CatalogResults.ReplacePlaceholders(["占位提供商"]), Tone.Hint),
            ],
            output.Lines);
    }

    [Fact(DisplayName = "设置写入按库给出的影响给重启后生效或已保存并生效")]
    public void WritingASettingUsesTheEffectWording()
    {
        StubSettingsPort settings = new() { Effect = ChangeEffectView.None };
        ScriptedInteraction interaction = new([], ["en-US"]);
        RecordingOutput output = new();
        TaskCommandRouter router = Router(interaction, output, settings: settings);

        router.Execute(PageCommandKind.SetSetting, new PageCommandContext { Page = SettingPage });

        Assert.Equal("en-US", settings.Written);
        Assert.Equal((SettingLines.Applied, Tone.Success), Assert.Single(output.Lines));

        StubSettingsPort restarting = new()
        {
            Effect = new ChangeEffectView(true, true, true),
        };
        RecordingOutput restarted = new();
        TaskCommandRouter router2 = Router(new ScriptedInteraction([], ["Debug"]), restarted, settings: restarting);

        router2.Execute(PageCommandKind.SetSetting, new PageCommandContext { Page = SettingPage });

        Assert.Equal(
            [
                (SettingLines.Restart, Tone.Success),
                (SettingLines.HistoryInvalidated, Tone.Hint),
                (SettingLines.NewSessions, Tone.Hint),
            ],
            restarted.Lines);
    }

    [Fact(DisplayName = "设置表单提交直接使用字段取值，不再读入")]
    public void WritingASettingFromAFormUsesTheValues()
    {
        StubSettingsPort settings = new() { Effect = ChangeEffectView.None };
        ScriptedInteraction interaction = new();
        RecordingOutput output = new();
        TaskCommandRouter router = Router(interaction, output, settings: settings);

        router.Execute(PageCommandKind.SetSetting, new PageCommandContext { Page = SettingPage, Values = ["en-US"] });

        Assert.Empty(interaction.Asked);
        Assert.Equal("en-US", settings.Written);
        Assert.Equal((SettingLines.Applied, Tone.Success), Assert.Single(output.Lines));
    }

    [Fact(DisplayName = "设置表单提交空值不调用设置端口并给警告")]
    public void WritingAnEmptySettingFromAFormWarns()
    {
        StubSettingsPort settings = new();
        ScriptedInteraction interaction = new();
        RecordingOutput output = new();
        TaskCommandRouter router = Router(interaction, output, settings: settings);

        router.Execute(PageCommandKind.SetSetting, new PageCommandContext { Page = SettingPage, Values = [""] });

        Assert.Empty(interaction.Asked);
        Assert.Empty(settings.Calls);
        Assert.Equal((SettingLines.EmptyValue, Tone.Warning), Assert.Single(output.Lines));
    }

    [Fact(DisplayName = "设置写入失败写错误行与指引，不写成功结果")]
    public void SettingWriteFailureWritesTheError()
    {
        StubSettingsPort settings = new();
        settings.Results.Enqueue([Error.Validation("Settings.Path", "不是已定义的设置项。")]);
        RecordingOutput output = new();
        TaskCommandRouter router = Router(new ScriptedInteraction([], ["值"]), output, settings: settings);

        router.Execute(PageCommandKind.SetSetting, new PageCommandContext { Page = SettingPage });

        Assert.Equal(Tone.Error, output.Lines[0].Tone);
        Assert.DoesNotContain(output.Lines, line => line.Tone == Tone.Success);
    }

    [Fact(DisplayName = "删除用户层设置再确认，默认停在保留现状项")]
    public void ClearingASettingAsksFirst()
    {
        StubSettingsPort settings = Settings();
        RecordingOutput declined = new();
        TaskCommandRouter refusing = Router(
            new ScriptedInteraction([], [], [false]),
            declined,
            settings: settings);

        refusing.Execute(PageCommandKind.ClearSetting, new PageCommandContext { Page = SettingPage });

        Assert.DoesNotContain("clear", settings.Calls);
        Assert.Empty(declined.Lines);

        RecordingOutput output = new();
        TaskCommandRouter router = Router(new ScriptedInteraction([], [], [true]), output, settings: settings);

        router.Execute(PageCommandKind.ClearSetting, new PageCommandContext { Page = SettingPage });

        Assert.Contains("clear", settings.Calls);
        Assert.Equal((SettingLines.Applied, Tone.Success), Assert.Single(output.Lines));
    }

    [Fact(DisplayName = "该路径未在用户层设置时不询问也不删除")]
    public void ClearingAnUnsetEntryDoesNothing()
    {
        StubSettingsPort settings = new();
        ScriptedInteraction interaction = new();
        RecordingOutput output = new();
        TaskCommandRouter router = Router(interaction, output, settings: settings);

        router.Execute(PageCommandKind.ClearSetting, new PageCommandContext { Page = SettingPage });

        Assert.Empty(interaction.Asked);
        Assert.Empty(settings.Calls);
        Assert.Equal((SettingLines.NotSet("Assistant:Language"), Tone.Hint), Assert.Single(output.Lines));
    }

    [Fact(DisplayName = "切换模型从已注册模型里选一个，说明只影响新建会话")]
    public void SwitchingTheModelSelectsGlobally()
    {
        StubCatalogPort catalog = Catalog();
        ScriptedInteraction interaction = new(0);
        RecordingOutput output = new();
        TaskCommandRouter router = Router(interaction, output, catalog: catalog);

        router.Execute(PageCommandKind.SwitchModel, new PageCommandContext { Page = AssistantPage });

        Assert.Contains("selectModel", catalog.Calls);
        Assert.Equal(
            [
                (CatalogResults.ModelSelected("示例模型"), Tone.Success),
                (CatalogResults.NewSessionsOnly, Tone.Hint),
            ],
            output.Lines);
    }

    [Fact(DisplayName = "没有已注册模型时切换模型只给注册指引")]
    public void SwitchingWithoutModelsPointsAtRegistration()
    {
        ScriptedInteraction interaction = new();
        RecordingOutput output = new();
        TaskCommandRouter router = Router(interaction, output);

        router.Execute(PageCommandKind.SwitchModel, new PageCommandContext { Page = AssistantPage });

        Assert.Empty(interaction.Asked);
        Assert.Equal((CatalogResults.RegisterModel(), Tone.Hint), Assert.Single(output.Lines));
    }

    /// <summary>一个含两个提供商与一个当前模型的目录。</summary>
    private static StubCatalogPort Catalog() => new()
    {
        Snapshot = new CatalogView(
            [
                new ProviderEntry("示例提供商", "https://example.test", false),
                new ProviderEntry("占位提供商", "https://placeholder.test", true),
            ],
            [new ModelEntry("示例模型", "示例提供商", "provider-model", true)],
            "示例模型"),
    };

    /// <summary>一项已在用户层设置的设置。</summary>
    private static StubSettingsPort Settings()
    {
        StubSettingsPort settings = new();
        settings.UserLayerPaths.Add("Assistant:Language");

        return settings;
    }

    /// <summary>装配一个路由，集中诊断出口写进给定上屏端口。</summary>
    private static TaskCommandRouter Router(
        ScriptedInteraction interaction,
        RecordingOutput output,
        StubFlowLibrary? library = null,
        StubAssistantSessions? assistant = null,
        StubToolCatalog? tools = null,
        StubCatalogPort? catalog = null,
        StubSettingsPort? settings = null) =>
        new(
            TestClient.Of(
                new StubPendingDelivery(),
                new StubTaskActions(),
                new StubFlowTemplates(),
                library ?? new StubFlowLibrary(),
                assistant ?? new StubAssistantSessions(),
                tools,
                catalog ?? new StubCatalogPort(),
                settings ?? new StubSettingsPort()),
            interaction,
            new DiagnosticsReport(output));
}
