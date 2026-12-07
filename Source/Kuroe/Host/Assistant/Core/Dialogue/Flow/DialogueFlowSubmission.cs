using ErrorOr;
using Kuroe.Host.Composition.Catalogs;
using Kuroe.CodeFlow.Records.Shared;
using Kuroe.Host.Composition.Configuration;
using Kuroe.Host.Composition.Configuration.Files;
using Kuroe.Kernel.Control.Shared;
using Kuroe.Kernel.Execution.Records.Shared;
using Kuroe.Kernel.Tasks.Records.Shared;
using Kuroe.Kernel.Tasks.Shared;
using Kuroe.Kernel.Execution.Shared.Contract;
using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.Request;
using Kuroe.Kernel.Execution.Shared.Restore;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Kernel.Execution.Shared.Usage;

namespace Kuroe.Host.Assistant.Dialogue.Flow;

/// <summary>对话流程的提交与恢复。</summary>
internal sealed class DialogueFlowSubmission(
    ModelService models,
    SettingsProvider settings,
    KuroePaths paths,
    ITaskExecutionGateway executions) : IFlowSubmission
{
    /// <inheritdoc/>
    public ErrorOr<FlowSubmission> Prepare(TaskId id, FlowName name, StartInputs inputs, string? title)
    {
        if (name != DialogueFlow.Name)
        {
            return [Error.Validation("Flow.Name", $"代码流程不处理流程 {name}。")];
        }

        string? model = inputs.Text(DialogueFlow.ModelPort);
        if (string.IsNullOrWhiteSpace(model))
        {
            if (models.Current is not { } current)
            {
                return Ability.Runner.Shared.ModelErrors.ModelNotSelected();
            }

            model = current.Value;
        }

        string language = inputs.Text(DialogueFlow.LanguagePort) is { Length: > 0 } configuredLanguage
            ? configuredLanguage
            : settings.AssistantLanguage;
        DialogueMode mode = DialogueMode.Parse(inputs.Text(DialogueFlow.ModePort));
        DialogueFlowState state = new(inputs, paths.WorkingDirectory, model, language, mode);

        return new FlowSubmission(
            state,
            string.IsNullOrWhiteSpace(title) ? DialogueFlow.Name.Value : title,
            state.StartTexts,
            new CodeFlowDefinitionRecord(DialogueFlow.Implementation, DialogueFlow.DefinitionValues(language)));
    }

    /// <inheritdoc/>
    public ErrorOr<FlowRestore> Restore(TaskRecord record)
    {
        if (record.Flow.Definition is not CodeFlowDefinitionRecord definition
            || definition.Implementation != DialogueFlow.Implementation)
        {
            return [Error.Failure("Flow.Restore", "存档不是对话流程定义。")];
        }

        if (record.Flow.State is not CodeFlowStateRecord saved)
        {
            return [Error.Failure("Flow.Restore", "存档缺少对话流程状态。")];
        }

        string language = saved.Values.GetValueOrDefault(DialogueFlow.LanguageKey) ?? settings.AssistantLanguage;
        string model = saved.Values.GetValueOrDefault(DialogueFlow.ModelKey) ?? models.Current?.Value ?? string.Empty;
        string workspace = saved.Values.GetValueOrDefault(DialogueFlow.WorkspaceKey) ?? paths.WorkingDirectory;
        DialogueFlowState state = DialogueFlowState.From(saved, language, model, workspace);
        List<IExecution> restored = [];
        foreach (ExecutionRecord execution in record.Executions)
        {
            if (execution.Executor != DialogueFlow.Executor)
            {
                return [Error.Failure(
                    FlowErrorCodes.RecordFormat,
                    $"存档执行的执行器 {execution.Executor} 与回话步骤的执行器 {DialogueFlow.Executor} 不一致。")];
            }

            if (execution.Report.Executor != execution.Executor)
            {
                return [Error.Failure(
                    FlowErrorCodes.RecordFormat,
                    $"存档报告的执行器 {execution.Report.Executor} 与执行记录的 {execution.Executor} 不一致。")];
            }

            restored.Add(RestoreExecution(record.Identity.Id, execution));
        }

        return new FlowRestore(
            state,
            new FlowTexts(saved.StartTexts.Texts),
            restored,
            DialogueFlow.ReplySeed);
    }

    private IExecution RestoreExecution(TaskId task, ExecutionRecord record)
    {
        ExecutionRequest request = new(
            new ExecutionOwnerId(task.Value),
            record.Step,
            DialogueFlow.Executor,
            [],
            [.. record.Inputs.Select(input => new ExecutionInputValue(
                input.Port,
                input.Text,
                input.Source,
                input.Source))],
            []);

        return executions.Restore(
            new ExecutionRestorePlan(
                record.Id,
                request,
                record.CreatedAt,
                record.State,
                record.Progress,
                record.StartedAt,
                record.FinishedAt,
                record.Failures,
                new ExecutionUsage(
                    record.Usage.RequestCount,
                    record.Usage.RequestsWithoutUsage,
                    new TokenUsage(
                        record.Usage.Tokens.Input,
                        record.Usage.Tokens.Output,
                        record.Usage.Tokens.Total,
                        record.Usage.Tokens.CachedInput,
                        record.Usage.Tokens.Reasoning))
                {
                    ContextTokens = record.Usage.ContextTokens,
                },
                record.RestoreData is { } restore ? new ExecutionRestoreState(restore.Format, restore.Payload) : null,
                record.Contract is { } contract
                    ? new ExecutionContract(contract.Outputs, contract.CannotComplete)
                    : ExecutionContract.Empty,
                record.Report,
                record.ContinuedFrom,
                record.Output is { } output
                    ? ExecutionOutput.FromPorts(output.Values ?? [])
                    : null));
    }
}