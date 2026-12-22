using Kuroe.Kernel.Control.Contract;
using Kuroe.Maf.Definition;
using Kuroe.Maf.Record.Contract;
using Kuroe.Kernel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.Kernel.Execution.Contract.State;

namespace Kuroe.Maf.Control;

/// <summary>MAF 流程的视图：步骤来自定义，状态与执行来自任务。</summary>
public sealed class MafFlowPresentation : IFlowPresentation
{
    /// <inheritdoc/>
    public IFlowView CaptureView(ITaskFlowView task) => View(task);

    private static FlowView View(ITaskFlowView task)
    {
        MafFlowState state = MafFlowAccess.State(task);
        List<FlowStepView> steps = [.. state.Definition.Steps.Select(step => Step(step, task))];
        Dictionary<string, FlowItemState> stepStates = steps.ToDictionary(step => step.Path, step => step.State);
        IReadOnlyList<MafGrouping.Group> groups = MafGrouping.Build(state.Definition);
        IReadOnlyList<FlowGroupView> views = MafGrouping.Views(groups, stepStates, state.ContainerPublications);

        return new FlowView(
            state.Definition.Name.Value,
            MafFlowKind.Value,
            state.Definition.Description,
            [.. state.Definition.StartPorts.Select(port =>
                MafPortView.Start(port, state.StartTexts.Text(port.Name)))],
            steps,
            views,
            new FlowImplementation(MafFlowIdentity.Implementation))
        {
            Attributes = state.Checkpoint is { } checkpoint
                ?
                [
                    new FlowAttributeView("checkpoint", checkpoint.Id),
                    new FlowAttributeView("session", checkpoint.Session),
                ]
                : [],
        };
    }

    private static FlowStepView Step(MafStep step, ITaskFlowView task)
    {
        IReadOnlyList<FlowExecutionView> executions =
        [
            .. task.Executions
                .Where(execution => execution.Request.Step == step.ExecutionStepId)
                .Select((execution, index) => Execution(execution, index + 1)),
        ];
        FlowExecutionView? last = executions.LastOrDefault(
            execution => execution.State is ExecutionState.Failed or ExecutionState.Interrupted);

        return new FlowStepView(
            step.Path.Value,
            step.Label,
            step.Kind ?? "Maf",
            StepState(task, executions),
            [.. step.InputPorts.Select(MafPortView.Input)],
            [.. step.OutputPorts().Select(MafPortView.Output)],
            executions,
            step.MaxExecutions,
            step.InvocationFactory.Executor)
        {
            GroupPath = step.GroupPath,
            ExecutionCount = executions.Count,
            Block = last is { Failures.Count: > 0 } ? last.Failures[0].Message : null,
            Model = step.ModelSource,
            Attributes = [.. step.Attributes.Select(attribute => new FlowAttributeView(attribute.Name, attribute.Value))],
            SourceBindings =
            [
                .. step.InputPorts
                    .Where(input => input.Source is { Length: > 0 })
                    .Select(input => FlowSourceBinding.From(input.Name.Value, input.Source!)),
            ],
        };
    }

    private static FlowExecutionView Execution(IExecution execution, int round)
    {
        ExecutionSnapshot snapshot = execution.Snapshot();

        return new FlowExecutionView(
            snapshot.Id.Value,
            snapshot.State,
            snapshot.Progress,
            FlowExecutionOutputs.Of(snapshot.Output))
        {
            Round = round,
            CreatedAt = snapshot.CreatedAt,
            StartedAt = snapshot.StartedAt,
            FinishedAt = snapshot.FinishedAt,
            Failures = snapshot.Failures,
            HasRestoreData = snapshot.RestoreData is not null,
            ContinuedFrom = snapshot.ContinuedFrom?.Value,
        };
    }

    private static FlowItemState StepState(ITaskFlowView task, IReadOnlyList<FlowExecutionView> executions)
    {
        if (task.State == TaskState.Terminated)
        {
            return FlowItemState.Canceled;
        }

        FlowExecutionView? last = executions.OrderBy(execution => execution.Round).LastOrDefault();

        return last?.State switch
        {
            ExecutionState.Queued or ExecutionState.Running => FlowItemState.Running,
            ExecutionState.Succeeded => FlowItemState.Done,
            ExecutionState.Failed or ExecutionState.Interrupted => FlowItemState.Blocked,
            _ => FlowItemState.Pending,
        };
    }
}