using ErrorOr;
using Kuroe.Transport.Client.Contract;
using Kuroe.Application.Model;
using Kuroe.Presentation.Contract;

namespace Kuroe.Presentation;

/// <summary>页命令的路由：按命令标识异步分派到客户端会话的能力端口，成功只写一行结果，失败写错误行与指引，
/// 全部经集中诊断出口写出；读入与再确认在这一层，网络传输与领域规则不在这一层。</summary>
/// <param name="session">面向显示的客户端会话。</param>
/// <param name="interaction">交互端口，用于点名、读入与再确认。</param>
/// <param name="diagnostics">集中诊断出口。</param>
public sealed class TaskCommandRouter(
    IClientSession session,
    IInteractionPort interaction,
    DiagnosticsReport diagnostics) : IPageCommandPort
{
    /// <inheritdoc/>
    public async Task<PageCommandOutcome> ExecuteAsync(
        PageCommandKind command,
        PageCommandContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await ExecuteCoreAsync(command, context, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            diagnostics.Failed([Error.Failure(PresentationErrorCodes.Internal, ex.Message)]);

            return PageCommandOutcome.Stay;
        }
    }

    private async Task<PageCommandOutcome> ExecuteCoreAsync(
        PageCommandKind command,
        PageCommandContext context,
        CancellationToken cancellationToken)
    {
        switch (command)
        {
            case PageCommandKind.SubmitTask:
                return OpenSubmit();

            case PageCommandKind.SubmitDraft:
                return await SubmitAsync(context, cancellationToken).ConfigureAwait(false);

            case PageCommandKind.AddProvider:
                return OpenAddProvider();

            case PageCommandKind.SubmitProvider:
                return await SubmitProviderAsync(context.Values, cancellationToken).ConfigureAwait(false);

            case PageCommandKind.ClearSettled:
                await ClearAsync(cancellationToken).ConfigureAwait(false);

                return PageCommandOutcome.Stay;

            case PageCommandKind.StopExecution:
                if (context.Execution is { } execution)
                {
                    await StopExecutionAsync(execution.Id, cancellationToken).ConfigureAwait(false);
                }

                return PageCommandOutcome.Stay;

            case PageCommandKind.AnswerPending:
                await AnswerAsync(context.Task, cancellationToken).ConfigureAwait(false);

                return PageCommandOutcome.Stay;

            case PageCommandKind.ApprovePending:
                await ApproveAsync(context.Task, cancellationToken).ConfigureAwait(false);

                return PageCommandOutcome.Stay;
        }

        if (await AssistantAsync(command, context.Subject, context.Text, cancellationToken).ConfigureAwait(false)
            is { } outcome)
        {
            return outcome;
        }

        if (await FlowOrCatalogOrSettingAsync(
                command,
                context.Page ?? PagePath.Empty,
                context.Subject,
                context.Values,
                cancellationToken).ConfigureAwait(false))
        {
            return PageCommandOutcome.Stay;
        }

        if (context.Task is { } current)
        {
            await OnTaskAsync(current, command, cancellationToken).ConfigureAwait(false);
        }

        return PageCommandOutcome.Stay;
    }

    private async Task<PageCommandOutcome?> AssistantAsync(
        PageCommandKind command,
        string? subject,
        string? text,
        CancellationToken cancellationToken)
    {
        switch (command)
        {
            case PageCommandKind.SendMessage:
                await SendAsync(subject, text, cancellationToken).ConfigureAwait(false);

                return PageCommandOutcome.Stay;

            case PageCommandKind.SwitchModel:
                await SwitchModelAsync(cancellationToken).ConfigureAwait(false);

                return PageCommandOutcome.Stay;

            case PageCommandKind.SwitchMode:
                await SwitchModeAsync(subject, cancellationToken).ConfigureAwait(false);

                return PageCommandOutcome.Stay;

            case PageCommandKind.ChangeTools:
                await ChangeToolsAsync(subject, cancellationToken).ConfigureAwait(false);

                return PageCommandOutcome.Stay;

            case PageCommandKind.RenameSession:
                await RenameSessionAsync(subject, cancellationToken).ConfigureAwait(false);

                return PageCommandOutcome.Stay;

            case PageCommandKind.DeleteSession:
                return await DeleteSessionAsync(subject, cancellationToken).ConfigureAwait(false);

            case PageCommandKind.NewSession:
                await NewSessionAsync(cancellationToken).ConfigureAwait(false);

                return PageCommandOutcome.Stay;

            case PageCommandKind.SelectSession:
                await SelectSessionAsync(subject, cancellationToken).ConfigureAwait(false);

                return PageCommandOutcome.Stay;

            default:
                return null;
        }
    }

    private async Task<bool> FlowOrCatalogOrSettingAsync(
        PageCommandKind command,
        PagePath page,
        string? subject,
        IReadOnlyList<string>? values,
        CancellationToken cancellationToken)
    {
        switch (command)
        {
            case PageCommandKind.ImportFlow:
                await ImportFlowAsync(cancellationToken).ConfigureAwait(false);

                return true;

            case PageCommandKind.SetProviderKey:
                await SetProviderKeyAsync(subject, cancellationToken).ConfigureAwait(false);

                return true;

            case PageCommandKind.RemoveProvider:
                await RemoveProviderAsync(subject, cancellationToken).ConfigureAwait(false);

                return true;

            case PageCommandKind.AddModel:
                await AddModelAsync(subject, cancellationToken).ConfigureAwait(false);

                return true;

            case PageCommandKind.SelectModel:
                await SelectModelAsync(subject, cancellationToken).ConfigureAwait(false);

                return true;

            case PageCommandKind.RemoveModel:
                await RemoveModelAsync(subject, cancellationToken).ConfigureAwait(false);

                return true;

            case PageCommandKind.ExportCatalog:
                await ExportCatalogAsync(cancellationToken).ConfigureAwait(false);

                return true;

            case PageCommandKind.ImportCatalog:
                await ImportCatalogAsync(cancellationToken).ConfigureAwait(false);

                return true;

            case PageCommandKind.SetSetting:
                await SetSettingAsync(page, values, cancellationToken).ConfigureAwait(false);

                return true;

            case PageCommandKind.ClearSetting:
                await ClearSettingAsync(page, cancellationToken).ConfigureAwait(false);

                return true;

            default:
                return false;
        }
    }

    private async Task OnTaskAsync(TaskSnapshot task, PageCommandKind command, CancellationToken cancellationToken)
    {
        switch (command)
        {
            case PageCommandKind.RenameTask:
                await RenameTaskAsync(task, cancellationToken).ConfigureAwait(false);

                break;

            case PageCommandKind.PauseTask:
                Result(await session.Actions.PauseAsync(task.Id, cancellationToken).ConfigureAwait(false), TaskResults.Paused(task.Id));

                break;

            case PageCommandKind.ResumeTask:
                Result(await session.Actions.ResumeTaskAsync(task.Id, cancellationToken).ConfigureAwait(false), TaskResults.Resumed(task.Id));

                break;

            case PageCommandKind.StopTask:
                await StopTaskAsync(task.Id, cancellationToken).ConfigureAwait(false);

                break;
        }
    }

    private async Task AnswerAsync(TaskSnapshot? task, CancellationToken cancellationToken)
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

        Result(
            await session.Delivery.AnswerAsync(snapshot.Id, node.Path, answer, cancellationToken).ConfigureAwait(false),
            CommandLabels.Delivered(snapshot.Id));
    }

    private async Task ApproveAsync(TaskSnapshot? task, CancellationToken cancellationToken)
    {
        if (task is { } snapshot)
        {
            Result(
                await session.Delivery.ApproveAsync(snapshot.Id, cancellationToken).ConfigureAwait(false),
                CommandLabels.Delivered(snapshot.Id));
        }
    }

    private async Task RenameTaskAsync(TaskSnapshot task, CancellationToken cancellationToken)
    {
        if (interaction.Ask(CommandLabels.RenameTitle) is not { } title)
        {
            return;
        }

        Result(await session.Actions.RenameAsync(task.Id, title, cancellationToken).ConfigureAwait(false), TaskResults.Renamed(task.Id));
    }

    private async Task StopTaskAsync(TaskId task, CancellationToken cancellationToken)
    {
        if (!interaction.Confirm(
            CommandLabels.ConfirmStopTask,
            CommandLabels.ConfirmStopTaskYes,
            CommandLabels.ConfirmStopTaskNo))
        {
            return;
        }

        Result(await session.Actions.StopTaskAsync(task, cancellationToken).ConfigureAwait(false), TaskResults.StoppedTask(task));
    }

    private async Task StopExecutionAsync(ExecutionId execution, CancellationToken cancellationToken) =>
        Result(
            await session.Actions.StopExecutionAsync(execution, cancellationToken).ConfigureAwait(false),
            TaskResults.StoppedExecution(execution.ToString()));

    private async Task ClearAsync(CancellationToken cancellationToken)
    {
        ErrorOr<IReadOnlyList<TaskId>> cleared = await session.Actions.ClearSettledAsync(cancellationToken)
            .ConfigureAwait(false);
        if (cleared.IsError)
        {
            diagnostics.Failed(cleared.ErrorsOrEmptyList);

            return;
        }

        diagnostics.Result(TaskResults.Cleared(cleared.Value.Count));
    }

    private static PageCommandOutcome OpenSubmit() =>
        PageCommandOutcome.Enter(new PageDescriptor(PageKeys.SubmitTask, PageNames.SubmitTask, []));

    private async Task<PageCommandOutcome> SubmitAsync(PageCommandContext context, CancellationToken cancellationToken)
    {
        PagePath page = context.Page ?? PagePath.Empty;
        IReadOnlyList<string>? values = context.Values;
        if (page.Keys.Count < 4 || !PageKeys.TryFlow(page.Keys[^1], out string name, out string implementation))
        {
            diagnostics.Failed([Error.Validation(FlowErrorCodes.TaskInput, "提交页缺少流程标识，返回重新选择。")]);

            return PageCommandOutcome.Stay;
        }

        ErrorOr<IReadOnlyList<FlowTemplateView>> read = await session.Flows.AllAsync(cancellationToken).ConfigureAwait(false);
        if (read.IsError)
        {
            diagnostics.Failed(read.ErrorsOrEmptyList);

            return PageCommandOutcome.Stay;
        }

        FlowTemplateView? flow = read.Value.FirstOrDefault(candidate =>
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

        ErrorOr<TaskSnapshot> submitted = await session.Actions.SubmitAsync(
            flow,
            new StartInputs(
                [.. editable.Select((line, index) => new StartInput(new PortName(line.Port.Name), texts[index]))]),
            cancellationToken).ConfigureAwait(false);
        if (submitted.IsError)
        {
            diagnostics.Failed(submitted.ErrorsOrEmptyList);

            return PageCommandOutcome.Stay;
        }

        diagnostics.Result(TaskResults.Submitted(submitted.Value));

        return PageCommandOutcome.Back(2);
    }

    private async Task SendAsync(string? subject, string? text, CancellationToken cancellationToken)
    {
        ErrorOr<SessionView?> found = await ActiveAsync(subject, cancellationToken).ConfigureAwait(false);
        if (found.IsError)
        {
            diagnostics.Failed(found.ErrorsOrEmptyList);

            return;
        }

        SessionView? active = found.Value;
        if (active is { Busy: true })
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

        if (active is null)
        {
            ErrorOr<SessionView> created = await session.Dialogue.CreateAsync(cancellationToken).ConfigureAwait(false);
            if (created.IsError)
            {
                diagnostics.Failed(created.ErrorsOrEmptyList);

                return;
            }

            active = created.Value;
        }

        ErrorOr<Success> sent = await session.Dialogue.SendAsync(active.Id, input, cancellationToken).ConfigureAwait(false);
        Result(sent, AssistantResults.Sent(active.Id));
    }

    private async Task<ErrorOr<SessionView?>> ActiveAsync(string? subject, CancellationToken cancellationToken)
    {
        if (subject is { Length: > 0 })
        {
            if (!TaskId.TryParse(subject, out TaskId id))
            {
                return [Error.Validation(FlowErrorCodes.TaskNotFound, $"会话标识不合法：{subject}。")];
            }

            ErrorOr<IReadOnlyList<SessionView>> all = await session.Dialogue.AllAsync(cancellationToken).ConfigureAwait(false);
            if (all.IsError)
            {
                return all.ErrorsOrEmptyList;
            }

            SessionView? matched = all.Value.FirstOrDefault(candidate => candidate.Id == id);

            return matched is null
                ? [Error.NotFound(FlowErrorCodes.TaskNotFound, $"没有会话 {id.DisplayKey}。")]
                : matched;
        }

        return await session.Dialogue.ActiveAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task SwitchModelAsync(CancellationToken cancellationToken)
    {
        if (await PickGlobalModelAsync(cancellationToken).ConfigureAwait(false))
        {
            diagnostics.Note(CatalogResults.NewSessionsOnly);
        }
    }

    private async Task SwitchModeAsync(string? subject, CancellationToken cancellationToken)
    {
        ErrorOr<SessionView?> found = await ActiveAsync(subject, cancellationToken).ConfigureAwait(false);
        if (found.IsError)
        {
            diagnostics.Failed(found.ErrorsOrEmptyList);

            return;
        }

        if (found.Value is not { } active)
        {
            return;
        }

        ErrorOr<IReadOnlyList<SessionModeView>> modesRead = await session.Dialogue.ModesAsync(cancellationToken)
            .ConfigureAwait(false);
        if (modesRead.IsError)
        {
            diagnostics.Failed(modesRead.ErrorsOrEmptyList);

            return;
        }

        if (modesRead.Value.Count == 0)
        {
            return;
        }

        IReadOnlyList<SessionModeView> modes = modesRead.Value;
        SessionModeView current = modes.FirstOrDefault(mode => mode.Key == active.ModeKey) ?? modes[0];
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
            await session.Dialogue.ChangeModeAsync(active.Id, picked.Value.Key, cancellationToken).ConfigureAwait(false),
            AssistantResults.ModeSwitched(picked.Value.Label));
    }

    private async Task ChangeToolsAsync(string? subject, CancellationToken cancellationToken)
    {
        ErrorOr<SessionView?> found = await ActiveAsync(subject, cancellationToken).ConfigureAwait(false);
        if (found.IsError)
        {
            diagnostics.Failed(found.ErrorsOrEmptyList);

            return;
        }

        if (found.Value is not { } active)
        {
            return;
        }

        ErrorOr<IReadOnlyList<ToolCatalogEntry>> read = await session.Tools.AllAsync(cancellationToken)
            .ConfigureAwait(false);
        if (read.IsError)
        {
            diagnostics.Failed(read.ErrorsOrEmptyList);

            return;
        }

        ErrorOr<IReadOnlyList<string>> prefixes = await session.Tools.PrefixesAsync(cancellationToken)
            .ConfigureAwait(false);
        if (prefixes.IsError)
        {
            diagnostics.Failed(prefixes.ErrorsOrEmptyList);

            return;
        }

        CheckTree tree = ToolChoices.Build(read.Value, active.Tools, prefixes.Value);
        string hint = tree.Roots.Count == 0
            ? CommandLabels.ChangeToolsEmptyHint
            : CommandLabels.ChangeToolsHint;
        if (interaction.AskChecked(CommandLabels.ChangeTools, hint, tree) is not { } selected)
        {
            return;
        }

        string text = ToolChoices.Format(active.Tools, selected);
        ErrorOr<Success> changed = await session.Dialogue.ChangeToolsAsync(active.Id, text, cancellationToken)
            .ConfigureAwait(false);
        if (changed.IsError)
        {
            diagnostics.Failed(changed.ErrorsOrEmptyList);

            return;
        }

        diagnostics.Result(AssistantResults.ToolsChanged(SessionView.CountTools(text)));
    }

    private async Task RenameSessionAsync(string? subject, CancellationToken cancellationToken)
    {
        ErrorOr<SessionView?> found = await ActiveAsync(subject, cancellationToken).ConfigureAwait(false);
        if (found.IsError)
        {
            diagnostics.Failed(found.ErrorsOrEmptyList);

            return;
        }

        if (found.Value is not { } active)
        {
            return;
        }

        if (interaction.Ask(CommandLabels.RenameSessionTitle) is not { } title)
        {
            return;
        }

        Result(
            await session.Dialogue.RenameAsync(active.Id, title, cancellationToken).ConfigureAwait(false),
            AssistantResults.Renamed);
    }

    private async Task<PageCommandOutcome> DeleteSessionAsync(string? subject, CancellationToken cancellationToken)
    {
        ErrorOr<SessionView?> found = await ActiveAsync(subject, cancellationToken).ConfigureAwait(false);
        if (found.IsError)
        {
            diagnostics.Failed(found.ErrorsOrEmptyList);

            return PageCommandOutcome.Stay;
        }

        if (found.Value is not { } active)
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

        ErrorOr<Success> deleted = await session.Dialogue.DeleteAsync(active.Id, cancellationToken).ConfigureAwait(false);
        if (deleted.IsError)
        {
            diagnostics.Failed(deleted.ErrorsOrEmptyList);

            return PageCommandOutcome.Stay;
        }

        diagnostics.Result(AssistantResults.Deleted);

        return PageCommandOutcome.Back();
    }

    private async Task NewSessionAsync(CancellationToken cancellationToken)
    {
        ErrorOr<SessionView> created = await session.Dialogue.CreateAsync(cancellationToken).ConfigureAwait(false);
        if (created.IsError)
        {
            diagnostics.Failed(created.ErrorsOrEmptyList);
            diagnostics.Note(CatalogResults.RegisterModel());

            return;
        }

        diagnostics.Result(AssistantResults.Created(created.Value));
    }

    private async Task SelectSessionAsync(string? subject, CancellationToken cancellationToken)
    {
        ErrorOr<IReadOnlyList<SessionView>> all = await session.Dialogue.AllAsync(cancellationToken).ConfigureAwait(false);
        if (all.IsError)
        {
            diagnostics.Failed(all.ErrorsOrEmptyList);

            return;
        }

        if (all.Value.Count == 0)
        {
            return;
        }

        IReadOnlyList<SessionView> sessions = all.Value;
        SessionView? selected = subject is { Length: > 0 } && TaskId.TryParse(subject, out TaskId id)
            ? sessions.FirstOrDefault(candidate => candidate.Id == id)
            : null;
        if (selected is null)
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

            selected = picked.Value;
        }

        Result(
            await session.Dialogue.SwitchSessionAsync(selected.Id, cancellationToken).ConfigureAwait(false),
            AssistantResults.Selected(selected));
    }

    private async Task ImportFlowAsync(CancellationToken cancellationToken)
    {
        if (interaction.AskOpenFile(CommandLabels.ImportFlowTitle) is not { } file)
        {
            return;
        }

        ErrorOr<FlowImportView> imported = await session.Flows.ImportAsync(file, cancellationToken).ConfigureAwait(false);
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

    private static PageCommandOutcome OpenAddProvider() =>
        PageCommandOutcome.Enter(new PageDescriptor(PageKeys.AddProvider, PageNames.AddProvider, []));

    /// <summary>命令缺少必需的对象主体时的错误。</summary>
    private static Error RequireSubject(string command) =>
        Error.Validation(FlowErrorCodes.RequestInvalid, $"「{command}」需要指定对象主体。");

    private async Task<PageCommandOutcome> SubmitProviderAsync(
        IReadOnlyList<string>? values,
        CancellationToken cancellationToken)
    {
        if (values is not { Count: 3 } || values.Any(string.IsNullOrWhiteSpace))
        {
            diagnostics.Warn(CatalogLines.MissingProviderFields);

            return PageCommandOutcome.Stay;
        }

        ErrorOr<Success> added = await session.Catalog.AddProviderAsync(
            values[0],
            values[1],
            values[2],
            cancellationToken).ConfigureAwait(false);
        if (added.IsError)
        {
            diagnostics.Failed(added.ErrorsOrEmptyList);

            return PageCommandOutcome.Stay;
        }

        diagnostics.Result(CatalogResults.ProviderAdded(values[0]));

        return PageCommandOutcome.Back(1);
    }

    private async Task SetProviderKeyAsync(string? subject, CancellationToken cancellationToken)
    {
        if (subject is not { Length: > 0 } provider)
        {
            diagnostics.Failed([RequireSubject(CommandLabels.SetProviderKey)]);

            return;
        }

        if (interaction.AskSecret(CommandLabels.NewProviderKeyTitle) is not { } credential)
        {
            return;
        }

        Result(
            await session.Catalog.SetProviderKeyAsync(provider, credential, cancellationToken).ConfigureAwait(false),
            CatalogResults.KeyChanged(provider));
    }

    private async Task RemoveProviderAsync(string? subject, CancellationToken cancellationToken)
    {
        if (subject is not { Length: > 0 } provider)
        {
            diagnostics.Failed([RequireSubject(CommandLabels.RemoveProvider)]);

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
            await session.Catalog.RemoveProviderAsync(provider, cancellationToken).ConfigureAwait(false),
            CatalogResults.ProviderRemoved(provider));
    }

    private async Task AddModelAsync(string? subject, CancellationToken cancellationToken)
    {
        if (subject is not { Length: > 0 } provider)
        {
            diagnostics.Failed([RequireSubject(CommandLabels.AddModel)]);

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
            await session.Catalog.AddModelAsync(values[0], provider, values[1], cancellationToken).ConfigureAwait(false),
            CatalogResults.ModelAdded(values[0]));
    }

    private async Task SelectModelAsync(string? subject, CancellationToken cancellationToken)
    {
        if (subject is { Length: > 0 })
        {
            await ApplySelectionAsync(subject, cancellationToken).ConfigureAwait(false);

            return;
        }

        await PickGlobalModelAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<bool> PickGlobalModelAsync(CancellationToken cancellationToken)
    {
        ErrorOr<CatalogView> read = await session.Catalog.ReadAsync(cancellationToken).ConfigureAwait(false);
        if (read.IsError)
        {
            diagnostics.Failed(read.ErrorsOrEmptyList);

            return false;
        }

        IReadOnlyList<ModelEntry> models = read.Value.Models;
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
            await ApplyUnselectAsync(cancellationToken).ConfigureAwait(false);

            return true;
        }

        await ApplySelectionAsync(picked.Value, cancellationToken).ConfigureAwait(false);

        return true;
    }

    private async Task RemoveModelAsync(string? subject, CancellationToken cancellationToken)
    {
        ErrorOr<CatalogView> read = await session.Catalog.ReadAsync(cancellationToken).ConfigureAwait(false);
        if (read.IsError)
        {
            diagnostics.Failed(read.ErrorsOrEmptyList);

            return;
        }

        IReadOnlyList<ModelEntry> models = read.Value.Models;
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

        ErrorOr<ModelRemovalView> removed = await session.Catalog.RemoveModelAsync(picked.Value.Name, cancellationToken)
            .ConfigureAwait(false);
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

    private async Task ExportCatalogAsync(CancellationToken cancellationToken)
    {
        if (interaction.AskSaveFile(CommandLabels.ExportTitle) is not { } file)
        {
            return;
        }

        ErrorOr<string> exported = await session.Catalog.ExportAsync(file, cancellationToken).ConfigureAwait(false);
        if (exported.IsError)
        {
            diagnostics.Failed(exported.ErrorsOrEmptyList);

            return;
        }

        diagnostics.Result(CatalogResults.Exported(exported.Value));
    }

    private async Task ImportCatalogAsync(CancellationToken cancellationToken)
    {
        if (interaction.AskOpenFile(CommandLabels.ImportCatalogTitle) is not { } file)
        {
            return;
        }

        ErrorOr<CatalogImportView> imported = await session.Catalog.ImportAsync(file, cancellationToken).ConfigureAwait(false);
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

    private async Task SetSettingAsync(PagePath page, IReadOnlyList<string>? values, CancellationToken cancellationToken)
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

        ErrorOr<ChangeEffectView> written = await session.Settings.ChangeAsync(path, value, cancellationToken)
            .ConfigureAwait(false);
        if (written.IsError)
        {
            diagnostics.Failed(written.ErrorsOrEmptyList);

            return;
        }

        Applied(written.Value);
    }

    private async Task ClearSettingAsync(PagePath page, CancellationToken cancellationToken)
    {
        if (Path(page) is not { } path)
        {
            return;
        }

        ErrorOr<bool> userLayer = await session.Settings.FromUserLayerAsync(path, cancellationToken)
            .ConfigureAwait(false);
        if (userLayer.IsError)
        {
            diagnostics.Failed(userLayer.ErrorsOrEmptyList);

            return;
        }

        if (!userLayer.Value)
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

        ErrorOr<ChangeEffectView> cleared = await session.Settings.ClearAsync(path, cancellationToken).ConfigureAwait(false);
        if (cleared.IsError)
        {
            diagnostics.Failed(cleared.ErrorsOrEmptyList);

            return;
        }

        Applied(cleared.Value);
    }

    private static string? Path(PagePath page) =>
        page.Keys.Count > 0 ? PageKeys.RestOf(page.Keys[^1], PageKeys.SettingPrefix) : null;

    private async Task ApplySelectionAsync(string model, CancellationToken cancellationToken)
    {
        ErrorOr<ModelSelectionView> selected = await session.Catalog.SelectModelAsync(model, cancellationToken)
            .ConfigureAwait(false);
        if (selected.IsError)
        {
            diagnostics.Failed(selected.ErrorsOrEmptyList);
            diagnostics.Note(CatalogResults.RegisterModel());

            return;
        }

        diagnostics.Result(CatalogResults.ModelSelected(model));
        Report(selected.Value.Effect);
    }

    private async Task ApplyUnselectAsync(CancellationToken cancellationToken)
    {
        ErrorOr<ModelSelectionView> unselected = await session.Catalog.UnselectModelAsync(cancellationToken)
            .ConfigureAwait(false);
        if (unselected.IsError)
        {
            diagnostics.Failed(unselected.ErrorsOrEmptyList);

            return;
        }

        if (!unselected.Value.Changed)
        {
            ErrorOr<CatalogView> read = await session.Catalog.ReadAsync(cancellationToken).ConfigureAwait(false);
            if (read.IsError)
            {
                diagnostics.Failed(read.ErrorsOrEmptyList);

                return;
            }

            diagnostics.Result(CatalogResults.ModelAlreadyNone(read.Value.CurrentModel ?? CatalogLines.NoModel));

            return;
        }

        diagnostics.Result(CatalogResults.ModelUnselected);
        Report(unselected.Value.Effect);
    }

    private void Applied(ChangeEffectView effect)
    {
        (string result, IReadOnlyList<string> notes) = SettingLines.Effect(effect);
        diagnostics.Result(result);
        Notes(notes);
    }

    private void Report(ChangeEffectView effect)
    {
        (_, IReadOnlyList<string> notes) = SettingLines.Effect(effect);
        Notes(notes);
    }

    private void Notes(IReadOnlyList<string> notes)
    {
        foreach (string note in notes)
        {
            diagnostics.Note(note);
        }
    }

    private void Result(ErrorOr<Success> result, string success)
    {
        if (result.IsError)
        {
            diagnostics.Failed(result.ErrorsOrEmptyList);

            return;
        }

        diagnostics.Result(success);
    }
}

/// <summary>提交任务的两条提前收场提示，文案只在这里出现。</summary>
public static class SubmitGuides
{
    /// <summary>流程库为空。</summary>
    public const string NoFlow = "流程库为空，先在「流程」菜单导入流程。";
}
