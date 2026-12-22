using ErrorOr;
using Kuroe.Application.Contract;
using Kuroe.Presentation.Contract;

namespace Kuroe.Presentation;

/// <summary>页命令的路由：按命令标识分派，回答与批准交给交付端口，任务类命令交给任务动作端口，
/// 助手、流程、目录与设置类命令交给对应端口。成功只写一行结果，失败写错误行与按错误码给出的指引，
/// 全部经集中诊断出口写出；读入与再确认在这一层，领域规则不在这一层。</summary>
/// <param name="delivery">等待型节点的交付端口。</param>
/// <param name="actions">任务动作端口。</param>
/// <param name="flows">流程模板目录的只读入口。</param>
/// <param name="library">流程库的维护入口。</param>
/// <param name="interaction">交互端口，用于点名、读入与再确认。</param>
/// <param name="diagnostics">集中诊断出口。</param>
/// <param name="assistant">内置助手会话的端口。</param>
/// <param name="catalog">模型与提供商目录的端口。</param>
/// <param name="settings">生效配置的端口。</param>
public sealed class TaskCommandRouter(
    IPendingDelivery delivery,
    ITaskActionPort actions,
    IFlowTemplates flows,
    IFlowLibraryPort library,
    IInteractionPort interaction,
    DiagnosticsReport diagnostics,
    IAssistantSessions assistant,
    ICatalogPort catalog,
    ISettingsPort settings) : IPageCommandPort
{
    /// <inheritdoc/>
    public PageCommandOutcome Execute(PageCommandKind command, PageCommandContext context)
    {
        try
        {
            if (command == PageCommandKind.DeleteSession)
            {
                return DeleteSessionAsync().GetAwaiter().GetResult();
            }

            return ExecuteCore(command, context);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            diagnostics.Failed([Error.Failure(PresentationErrorCodes.Internal, ex.Message)]);

            return PageCommandOutcome.Stay;
        }
    }

    /// <inheritdoc/>
    public async Task<PageCommandOutcome> ExecuteAsync(PageCommandKind command, PageCommandContext context)
    {
        try
        {
            if (command == PageCommandKind.DeleteSession)
            {
                return await DeleteSessionAsync().ConfigureAwait(false);
            }

            return ExecuteCore(command, context);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            diagnostics.Failed([Error.Failure(PresentationErrorCodes.Internal, ex.Message)]);

            return PageCommandOutcome.Stay;
        }
    }

    /// <summary>按命令标识分派，异常由入口统一折算为诊断行。命令上下文里的任务与执行快照只在这里取用。</summary>
    private PageCommandOutcome ExecuteCore(PageCommandKind command, PageCommandContext context)
    {
        switch (command)
        {
            case PageCommandKind.SubmitTask:
                return OpenSubmit();

            case PageCommandKind.SubmitDraft:
                return Submit(context);

            case PageCommandKind.AddProvider:
                return OpenAddProvider();

            case PageCommandKind.SubmitProvider:
                return SubmitProvider(context.Values);

            case PageCommandKind.ClearSettled:
                Clear();

                return PageCommandOutcome.Stay;

            case PageCommandKind.StopExecution:
                if (context.Execution is { } snapshot)
                {
                    StopExecution(snapshot.Id);
                }

                return PageCommandOutcome.Stay;

            case PageCommandKind.AnswerPending:
                Answer(context.Task);

                return PageCommandOutcome.Stay;

            case PageCommandKind.ApprovePending:
                Approve(context.Task);

                return PageCommandOutcome.Stay;
        }

        if (command == PageCommandKind.SendMessage)
        {
            Assistant(command, context.Subject, context.Text);
            return PageCommandOutcome.Keep;
        }

        if (Assistant(command, context.Subject, context.Text))
        {
            return PageCommandOutcome.Stay;
        }

        if (FlowOrCatalogOrSetting(command, context.Page ?? PagePath.Empty, context.Subject, context.Values))
        {
            return PageCommandOutcome.Stay;
        }

        if (context.Task is { } current)
        {
            OnTask(current, command);
        }

        return PageCommandOutcome.Stay;
    }

    /// <summary>助手类命令：发送、切换模型、切换模式、改名、删除、新建与选择会话。</summary>
    private bool Assistant(PageCommandKind command, string? subject, string? text)
    {
        switch (command)
        {
            case PageCommandKind.SendMessage:
                Send(text);

                return true;

            case PageCommandKind.SwitchModel:
                SwitchModel();

                return true;

            case PageCommandKind.SwitchMode:
                SwitchMode();

                return true;

            case PageCommandKind.RenameSession:
                RenameSession();

                return true;


            case PageCommandKind.NewSession:
                NewSession();

                return true;

            case PageCommandKind.SelectSession:
                SelectSession(subject);

                return true;

            default:
                return false;
        }
    }

    /// <summary>流程、目录与设置类命令：导入流程分派给流程库，目录维护分派给目录端口，设置分派给设置端口。</summary>
    private bool FlowOrCatalogOrSetting(
        PageCommandKind command,
        PagePath page,
        string? subject,
        IReadOnlyList<string>? values)
    {
        switch (command)
        {
            case PageCommandKind.ImportFlow:
                ImportFlow();

                return true;

            case PageCommandKind.SetProviderKey:
                SetProviderKey(subject);

                return true;

            case PageCommandKind.RemoveProvider:
                RemoveProvider(subject);

                return true;

            case PageCommandKind.AddModel:
                AddModel(subject);

                return true;

            case PageCommandKind.SelectModel:
                SelectModel(subject);

                return true;

            case PageCommandKind.RemoveModel:
                RemoveModel(subject);

                return true;

            case PageCommandKind.ExportCatalog:
                ExportCatalog();

                return true;

            case PageCommandKind.ImportCatalog:
                ImportCatalog();

                return true;

            case PageCommandKind.SetSetting:
                SetSetting(page, values);

                return true;

            case PageCommandKind.ClearSetting:
                ClearSetting(page);

                return true;

            default:
                return false;
        }
    }

    /// <summary>任务动作：改标题、暂停、恢复与终止。</summary>
    private void OnTask(TaskSnapshot task, PageCommandKind command)
    {
        switch (command)
        {
            case PageCommandKind.RenameTask:
                Rename(task);
                break;

            case PageCommandKind.PauseTask:
                Result(actions.Pause(task.Id), TaskResults.Paused(task.Id));
                break;

            case PageCommandKind.ResumeTask:
                Result(actions.ResumeTask(task.Id), TaskResults.Resumed(task.Id));
                break;

            case PageCommandKind.StopTask:
                StopTask(task.Id);
                break;
        }
    }

    /// <summary>回答：只有一个待输入节点时直接读入，多于一个时先点名；任一步取消即直接返回，不调用端口。</summary>
    private void Answer(TaskSnapshot? task)
    {
        if (task is not { } snapshot)
        {
            return;
        }

        PendingStepView[] waiting = [.. snapshot.Pending.Where(step => step.Kind == PendingStepKind.Input)];
        if (waiting.Length == 0)
        {
            return;
        }

        PendingStepView node = waiting[0];
        if (waiting.Length > 1)
        {
            MenuChoice<PendingStepView> picked = interaction.Choose(
                CommandLabels.Pick,
                waiting,
                step => CommandLabels.PickItem(step.Path, step.Question),
                waiting[0]);
            if (picked.Canceled)
            {
                return;
            }

            node = picked.Value;
        }

        if (interaction.AskMultiline(CommandLabels.AnswerTitle) is not { } answer)
        {
            return;
        }

        Result(delivery.Answer(snapshot.Id, node.Path, answer), CommandLabels.Delivered(snapshot.Id));
    }

    /// <summary>批准：一次放行全部待批准节点，不点名任何节点。</summary>
    private void Approve(TaskSnapshot? task)
    {
        if (task is { } snapshot)
        {
            Result(delivery.Approve(snapshot.Id), CommandLabels.Delivered(snapshot.Id));
        }
    }

    /// <summary>改任务标题：读入新标题后交给动作端口。</summary>
    private void Rename(TaskSnapshot task)
    {
        if (interaction.Ask(CommandLabels.RenameTitle) is not { } title)
        {
            return;
        }

        Result(actions.Rename(task.Id, title), TaskResults.Renamed(task.Id));
    }

    /// <summary>终止整个任务不可恢复，选择后再次确认，默认停在保留任务的选项。</summary>
    private void StopTask(TaskId task)
    {
        if (!interaction.Confirm(
            CommandLabels.ConfirmStopTask,
            CommandLabels.ConfirmStopTaskYes,
            CommandLabels.ConfirmStopTaskNo))
        {
            return;
        }

        Result(actions.StopTask(task), TaskResults.StoppedTask(task));
    }

    /// <summary>停止单个执行，成功时写出一行结果。</summary>
    private void StopExecution(ExecutionId execution) =>
        Result(actions.StopExecution(execution), TaskResults.StoppedExecution(execution.ToString()));

    /// <summary>清理已完成与已终止的任务。</summary>
    private void Clear()
    {
        ErrorOr<IReadOnlyList<TaskId>> cleared = actions.ClearSettled();
        if (cleared.IsError)
        {
            diagnostics.Failed(cleared.ErrorsOrEmptyList);

            return;
        }

        diagnostics.Result(TaskResults.Cleared(cleared.Value.Count));
    }

    /// <summary>提交任务：进入流程选择页，不读入任何内容。</summary>
    private static PageCommandOutcome OpenSubmit() =>
        PageCommandOutcome.Enter(new PageDescriptor(PageKeys.SubmitTask, PageNames.SubmitTask, []));

    /// <summary>按页面路径末级的流程标识与表单值提交任务。流程不存在、没有实现或输入不完整时停留并给错误，
    /// 提交成功后回到任务列表。</summary>
    /// <param name="context">命令上下文，含所在页面路径与表单取值。</param>
    private PageCommandOutcome Submit(PageCommandContext context)
    {
        PagePath page = context.Page ?? PagePath.Empty;
        IReadOnlyList<string>? values = context.Values;
        if (page.Keys.Count < 4 || !PageKeys.TryFlow(page.Keys[^1], out string name, out string implementation))
        {
            diagnostics.Failed([Error.Validation(FlowErrorCodes.TaskInput, "提交页缺少流程标识，返回重新选择。")]);

            return PageCommandOutcome.Stay;
        }

        FlowTemplateView? flow = flows.All().FirstOrDefault(candidate =>
            string.Equals(candidate.Name, name, StringComparison.Ordinal)
            && string.Equals(candidate.Implementation.Value, implementation, StringComparison.Ordinal));
        if (flow is null)
        {
            diagnostics.Failed([Error.Validation(FlowErrorCodes.FlowNotFound, $"流程 {name} 不存在，返回重新选择。")]);

            return PageCommandOutcome.Stay;
        }

        IReadOnlyList<StartPortLine> editable = StartPorts.Editable(flow);
        IReadOnlyList<string> texts = values ?? [];
        if (texts.Count != editable.Count)
        {
            diagnostics.Failed([Error.Validation(FlowErrorCodes.TaskInput, "开始输入与开始端口不一致，请重新填写。")]);

            return PageCommandOutcome.Stay;
        }

        for (int index = 0; index < editable.Count; index++)
        {
            if (texts[index].Length == 0)
            {
                diagnostics.Failed([Error.Validation(
                    FlowErrorCodes.TaskInput,
                    $"开始端口「{editable[index].Port.Name}」需要填写内容。")]);

                return PageCommandOutcome.Stay;
            }
        }

        ErrorOr<TaskSnapshot> submitted = actions.Submit(
            flow,
            new StartInputs(
                [.. editable.Select((line, index) => new StartInput(new PortName(line.Port.Name), texts[index]))]));
        if (submitted.IsError)
        {
            diagnostics.Failed(submitted.ErrorsOrEmptyList);

            return PageCommandOutcome.Stay;
        }

        diagnostics.Result(TaskResults.Submitted(submitted.Value));

        return PageCommandOutcome.Back(2);
    }

    /// <summary>发送消息：会话忙碌时拒绝并给一行警告；没有当前会话时新建会话；给出内联输入时直接使用，否则读入内容后交给后端轮次并立即返回。</summary>
    /// <param name="text">内联输入，没有时打开多行输入对话框。</param>
    private void Send(string? text)
    {
        SessionView? session = assistant.Active;
        if (session is { Busy: true })
        {
            diagnostics.Warn(AssistantLines.BusyRefused);

            return;
        }

        string? input = text is null
            ? interaction.AskMultiline(CommandLabels.SendTitle)
            : MultilineText.Submitted(text);
        if (input is null || string.IsNullOrWhiteSpace(input))
        {
            return;
        }

        if (session is null)
        {
            ErrorOr<SessionView> created = assistant.Create();
            if (created.IsError)
            {
                diagnostics.Failed(created.ErrorsOrEmptyList);

                return;
            }

            session = created.Value;
        }

        // 轮次在后台继续，界面立即回到会话页；失败与异常经通知通道在界面空闲时给出一行
        _ = ReportOutcome(assistant.Send(session.Id, input));
        diagnostics.Result(AssistantResults.Sent(session.Id));
    }

    /// <summary>等后台轮次收口，失败与异常各写一行诊断；成功结果由轮次结束的通知给出。</summary>
    /// <param name="sending">后台轮次的任务。</param>
    private async Task ReportOutcome(Task<ErrorOr<Success>> sending)
    {
        try
        {
            ErrorOr<Success> outcome = await sending.ConfigureAwait(false);
            if (outcome.IsError)
            {
                diagnostics.Failed(outcome.ErrorsOrEmptyList);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            diagnostics.Failed([Error.Failure(PresentationErrorCodes.Internal, ex.Message)]);
        }
    }

    /// <summary>切换模型：进入全局模型选择，只影响新建会话，已有会话保持原配置。取消时不写任何行。</summary>
    private void SwitchModel()
    {
        if (PickGlobalModel())
        {
            diagnostics.Note(CatalogResults.NewSessionsOnly);
        }
    }

    /// <summary>切换模式：只作用于当前会话，下一轮生效，保留历史。</summary>
    private void SwitchMode()
    {
        if (assistant.Active is not { } session)
        {
            return;
        }

        IReadOnlyList<SessionModeView> modes = assistant.Modes;
        if (modes.Count == 0)
        {
            return;
        }

        SessionModeView current = modes.FirstOrDefault(mode => mode.Key == session.ModeKey) ?? modes[0];
        MenuChoice<SessionModeView> picked = interaction.Choose(
            CommandLabels.PickMode,
            modes,
            mode => mode.Label,
            current);
        if (picked.Canceled)
        {
            return;
        }

        Result(
            assistant.ChangeMode(session.Id, picked.Value.Key),
            AssistantResults.ModeSwitched(picked.Value.Label));
    }

    /// <summary>重命名会话：读入新标题后交给会话端口。</summary>
    private void RenameSession()
    {
        if (assistant.Active is not { } session)
        {
            return;
        }

        if (interaction.Ask(CommandLabels.RenameSessionTitle) is not { } title)
        {
            return;
        }

        Result(assistant.Rename(session.Id, title), AssistantResults.Renamed);
    }

    /// <summary>删除会话：再确认且默认停在保留现状项，删除不影响其它会话。</summary>
    private async Task<PageCommandOutcome> DeleteSessionAsync()
    {
        if (assistant.Active is not { } session)
        {
            return PageCommandOutcome.Stay;
        }

        if (!interaction.Confirm(
            CommandLabels.ConfirmDeleteSession,
            CommandLabels.ConfirmDeleteSessionYes,
            CommandLabels.ConfirmDeleteSessionNo))
        {
            return PageCommandOutcome.Stay;
        }

        ErrorOr<Success> deleted = await assistant.DeleteAsync(session.Id).ConfigureAwait(false);
        Result(deleted, AssistantResults.Deleted);

        return PageCommandOutcome.Back();
    }

    /// <summary>新建会话：使用当前全局模型与回复语言。模型未选择或未注册时由宿主拒绝，此处补注册指引。</summary>
    private void NewSession()
    {
        ErrorOr<SessionView> created = assistant.Create();
        if (created.IsError)
        {
            diagnostics.Failed(created.ErrorsOrEmptyList);
            diagnostics.Note(CatalogResults.RegisterModel());

            return;
        }

        diagnostics.Result(AssistantResults.Created(created.Value));
    }

    /// <summary>选择会话：行给出对象主体时直接选择该会话，否则点名一个会话后设为当前会话。</summary>
    private void SelectSession(string? subject)
    {
        IReadOnlyList<SessionView> sessions = assistant.All();
        if (sessions.Count == 0)
        {
            return;
        }

        SessionView? session = subject is { Length: > 0 } && TaskId.TryParse(subject, out TaskId id)
            ? sessions.FirstOrDefault(candidate => candidate.Id == id)
            : null;
        if (session is null)
        {
            MenuChoice<SessionView> picked = interaction.Choose(
                CommandLabels.PickSession,
                sessions,
                SessionListLines.PickItem,
                sessions[0]);
            if (picked.Canceled)
            {
                return;
            }

            session = picked.Value;
        }

        Result(assistant.SwitchSession(session.Id), AssistantResults.Selected(session));
    }

    /// <summary>导入流程：选择已有文件后交给流程库，成功写一行结果与逐条说明。</summary>
    private void ImportFlow()
    {
        if (interaction.AskOpenFile(CommandLabels.ImportFlowTitle) is not { } file)
        {
            return;
        }

        ErrorOr<FlowImportView> imported = library.Import(file);
        if (imported.IsError)
        {
            diagnostics.Failed(imported.ErrorsOrEmptyList);

            return;
        }

        diagnostics.Result(FlowResults.Imported(
            imported.Value.Target,
            imported.Value.Flows,
            imported.Value.Nodes));
        foreach (string note in imported.Value.Notes)
        {
            diagnostics.Note(note);
        }
    }

    /// <summary>进入添加提供商表单页，不读入任何内容。</summary>
    private static PageCommandOutcome OpenAddProvider() =>
        PageCommandOutcome.Enter(new PageDescriptor(PageKeys.AddProvider, PageNames.AddProvider, []));

    /// <summary>提交添加提供商表单：三项都必须填写，成功后回到目录页，失败停留并保留已填内容。</summary>
    /// <param name="values">名称、端点与凭据，按表单字段顺序。</param>
    private PageCommandOutcome SubmitProvider(IReadOnlyList<string>? values)
    {
        if (values is not { Count: 3 } || values.Any(string.IsNullOrWhiteSpace))
        {
            diagnostics.Warn(CatalogLines.MissingProviderFields);

            return PageCommandOutcome.Stay;
        }

        ErrorOr<Success> added = catalog.AddProvider(values[0], values[1], values[2]);
        if (added.IsError)
        {
            diagnostics.Failed(added.ErrorsOrEmptyList);

            return PageCommandOutcome.Stay;
        }

        diagnostics.Result(CatalogResults.ProviderAdded(values[0]));

        return PageCommandOutcome.Back(1);
    }

    /// <summary>更换提供商凭据：命令携带提供商名称，读入新凭据后交给目录端口。</summary>
    private void SetProviderKey(string? subject)
    {
        if (subject is not { Length: > 0 } provider)
        {
            return;
        }

        if (interaction.AskSecret(CommandLabels.NewProviderKeyTitle) is not { } credential)
        {
            return;
        }

        Result(
            catalog.SetProviderKey(provider, credential),
            CatalogResults.KeyChanged(provider));
    }

    /// <summary>删除提供商：命令携带提供商名称，再确认且默认停在保留现状项，仍被模型引用时由目录拒绝。</summary>
    private void RemoveProvider(string? subject)
    {
        if (subject is not { Length: > 0 } provider)
        {
            return;
        }

        if (!interaction.Confirm(
            CommandLabels.ConfirmRemoveProvider,
            CommandLabels.ConfirmRemoveProviderYes,
            CommandLabels.ConfirmRemoveProviderNo))
        {
            return;
        }

        Result(
            catalog.RemoveProvider(provider),
            CatalogResults.ProviderRemoved(provider));
    }

    /// <summary>注册模型：命令携带提供商名称，在一张表单里读入本地模型名与提供商模型名，后者可留空。</summary>
    private void AddModel(string? subject)
    {
        if (subject is not { Length: > 0 } provider)
        {
            return;
        }

        IReadOnlyList<string>? values = interaction.AskFields(
            CommandLabels.AddModel,
            [
                new FormField(CommandLabels.ModelNameTitle),
                new FormField(CommandLabels.ProviderModelNameTitle, Optional: true),
            ]);
        if (values is not { Count: 2 } || string.IsNullOrWhiteSpace(values[0]))
        {
            return;
        }

        Result(
            catalog.AddModel(values[0], provider, values[1]),
            CatalogResults.ModelAdded(values[0]));
    }

    /// <summary>选择模型：行给出模型名时直接选择该模型，否则从已注册模型里选一个，也可以取消选择。</summary>
    private void SelectModel(string? subject)
    {
        if (subject is { Length: > 0 })
        {
            ApplySelection(subject);

            return;
        }

        PickGlobalModel();
    }

    /// <summary>全局模型的选择与取消选择，助手页与目录页共用这一入口。返回是否处理了一次选择，
    /// 没有已注册模型或点名取消时返回假，调用方据此决定是否再写说明。</summary>
    private bool PickGlobalModel()
    {
        IReadOnlyList<ModelEntry> models = catalog.Read().Models;
        if (models.Count == 0)
        {
            diagnostics.Note(CatalogResults.RegisterModel());

            return false;
        }

        MenuChoice<string> picked = interaction.Choose(
            CommandLabels.PickModel,
            [.. models.Select(model => model.Name), CommandLabels.PickModelNone],
            name => name,
            CommandLabels.PickModelNone);
        if (picked.Canceled)
        {
            return false;
        }

        if (picked.Value == CommandLabels.PickModelNone)
        {
            ApplyUnselect();

            return true;
        }

        ApplySelection(picked.Value);

        return true;
    }

    /// <summary>注销模型：命令携带提供商名称时只列出该提供商的模型，选择模型后再次确认，注销的是当前模型时选择一并取消。</summary>
    private void RemoveModel(string? subject)
    {
        IReadOnlyList<ModelEntry> models = catalog.Read().Models;
        if (subject is { Length: > 0 } provider)
        {
            models = [.. models.Where(model => string.Equals(model.Provider, provider, StringComparison.Ordinal))];
        }

        if (models.Count == 0)
        {
            return;
        }

        MenuChoice<ModelEntry> picked = interaction.Choose(
            CommandLabels.PickRemoveModel,
            models,
            CatalogLines.PickModel,
            models[0]);
        if (picked.Canceled)
        {
            return;
        }

        if (!interaction.Confirm(
            CommandLabels.ConfirmRemoveModel,
            CommandLabels.ConfirmRemoveModelYes,
            CommandLabels.ConfirmRemoveModelNo))
        {
            return;
        }

        ErrorOr<ModelRemovalView> removed = catalog.RemoveModel(picked.Value.Name);
        if (removed.IsError)
        {
            diagnostics.Failed(removed.ErrorsOrEmptyList);

            return;
        }

        if (!picked.Value.Selected)
        {
            diagnostics.Result(CatalogResults.ModelRemoved(picked.Value.Name));

            return;
        }

        if (removed.Value.Failures.Count > 0)
        {
            diagnostics.Warn(CatalogResults.CurrentModelKept(picked.Value.Name));
            diagnostics.Errors(removed.Value.Failures);

            return;
        }

        diagnostics.Result(CatalogResults.CurrentModelRemoved(picked.Value.Name));
        Report(removed.Value.Effect);
    }

    /// <summary>导出目录：选择保存目标，导出时凭据替换为占位符。</summary>
    private void ExportCatalog()
    {
        if (interaction.AskSaveFile(CommandLabels.ExportTitle) is not { } file)
        {
            return;
        }

        ErrorOr<string> exported = catalog.Export(file);
        if (exported.IsError)
        {
            diagnostics.Failed(exported.ErrorsOrEmptyList);

            return;
        }

        diagnostics.Result(CatalogResults.Exported(exported.Value));
    }

    /// <summary>导入目录：选择已有文件后合并导入，逐条说明跳过的条目；导入后仍是占位符的凭据给出更换指引。</summary>
    private void ImportCatalog()
    {
        if (interaction.AskOpenFile(CommandLabels.ImportCatalogTitle) is not { } file)
        {
            return;
        }

        ErrorOr<CatalogImportView> imported = catalog.Import(file);
        if (imported.IsError)
        {
            diagnostics.Failed(imported.ErrorsOrEmptyList);

            return;
        }

        diagnostics.Result(CatalogResults.Imported(imported.Value.Source));
        foreach (string note in imported.Value.Notes)
        {
            diagnostics.Note(note);
        }

        if (imported.Value.PlaceholderProviders.Count > 0)
        {
            diagnostics.Note(CatalogResults.ReplacePlaceholders(imported.Value.PlaceholderProviders));
        }
    }

    /// <summary>写入设置项新值：优先取页面表单的取值，没有表单取值时读入，空值不调用设置端口；按库给出的影响给措辞。</summary>
    private void SetSetting(PagePath page, IReadOnlyList<string>? values)
    {
        if (Path(page) is not { } path)
        {
            return;
        }

        string value;
        if (values is { Count: > 0 })
        {
            value = values[0];
            if (value.Length == 0)
            {
                diagnostics.Warn(SettingLines.EmptyValue);

                return;
            }
        }
        else if (interaction.Ask(CommandLabels.SetSettingTitle) is { } asked)
        {
            value = asked;
        }
        else
        {
            return;
        }

        ErrorOr<ChangeEffectView> written = settings.Change(path, value);
        if (written.IsError)
        {
            diagnostics.Failed(written.ErrorsOrEmptyList);

            return;
        }

        Applied(written.Value);
    }

    /// <summary>删除用户层设置：再确认且默认停在保留现状项，成功按库给出的影响给措辞。</summary>
    private void ClearSetting(PagePath page)
    {
        if (Path(page) is not { } path)
        {
            return;
        }

        if (!settings.FromUserLayer(path))
        {
            diagnostics.Note(SettingLines.NotSet(path));

            return;
        }

        if (!interaction.Confirm(
            CommandLabels.ConfirmClearSetting,
            CommandLabels.ConfirmClearSettingYes,
            CommandLabels.ConfirmClearSettingNo))
        {
            return;
        }

        ErrorOr<ChangeEffectView> cleared = settings.Clear(path);
        if (cleared.IsError)
        {
            diagnostics.Failed(cleared.ErrorsOrEmptyList);

            return;
        }

        Applied(cleared.Value);
    }

    /// <summary>设置页末级携带的设置项路径，不在设置项页时为空。</summary>
    private static string? Path(PagePath page) =>
        page.Keys.Count > 0 ? PageKeys.RestOf(page.Keys[^1], PageKeys.SettingPrefix) : null;

    /// <summary>选择一个模型并写出结果，模型未注册时再给注册指引。</summary>
    private void ApplySelection(string model)
    {
        ErrorOr<ModelSelectionView> selected = catalog.SelectModel(model);
        if (selected.IsError)
        {
            diagnostics.Failed(selected.ErrorsOrEmptyList);
            diagnostics.Note(CatalogResults.RegisterModel());

            return;
        }

        diagnostics.Result(CatalogResults.ModelSelected(model));
        Report(selected.Value.Effect);
    }

    /// <summary>取消选择模型并写出结果，本来就未选择时只交代现状。</summary>
    private void ApplyUnselect()
    {
        ErrorOr<ModelSelectionView> unselected = catalog.UnselectModel();
        if (unselected.IsError)
        {
            diagnostics.Failed(unselected.ErrorsOrEmptyList);

            return;
        }

        if (!unselected.Value.Changed)
        {
            diagnostics.Result(CatalogResults.ModelAlreadyNone(
                catalog.Read().CurrentModel ?? CatalogLines.NoModel));

            return;
        }

        diagnostics.Result(CatalogResults.ModelUnselected);
        Report(unselected.Value.Effect);
    }

    /// <summary>设置改动成立：一行结果按库给出的影响取「重启后生效」或「已保存并生效」，随后给说明。</summary>
    private void Applied(ChangeEffectView effect)
    {
        (string result, IReadOnlyList<string> notes) = SettingLines.Effect(effect);
        diagnostics.Result(result);
        Notes(notes);
    }

    /// <summary>按库给出的影响给出随后的说明，措辞都在展示层文案表里。</summary>
    private void Report(ChangeEffectView effect)
    {
        (_, IReadOnlyList<string> notes) = SettingLines.Effect(effect);
        Notes(notes);
    }

    /// <summary>逐条写出说明。</summary>
    private void Notes(IReadOnlyList<string> notes)
    {
        foreach (string note in notes)
        {
            diagnostics.Note(note);
        }
    }

    /// <summary>动作结果：成立写出一行结果，失败写出错误行与指引。</summary>
    private void Result(ErrorOr<Success> result, string success)
    {
        if (result.IsError)
        {
            diagnostics.Failed(result.ErrorsOrEmptyList);

            return;
        }

        diagnostics.Result(success);
    }

    /// <summary>交付结果：返回的错误集合为空即成立。</summary>
    private void Result(IReadOnlyList<Error> errors, string success)
    {
        if (errors.Count == 0)
        {
            diagnostics.Result(success);

            return;
        }

        diagnostics.Failed(errors);
    }
}

/// <summary>提交任务的两条提前收场提示，文案只在这里出现。</summary>
public static class SubmitGuides
{
    /// <summary>流程库为空。</summary>
    public const string NoFlow = "流程库为空，先在「流程」菜单导入流程。";
}