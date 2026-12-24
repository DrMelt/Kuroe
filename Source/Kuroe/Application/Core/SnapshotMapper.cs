using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Output;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Record;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Contract;
using App = Kuroe.Application.Contract;
using CoreFlowView = Kuroe.Kernel.Presentation.Contract.IFlowView;
using CoreTaskSnapshot = Kuroe.Kernel.TaskModel.Presentation.Contract.TaskSnapshot;
using CoreTaskSummary = Kuroe.Kernel.TaskModel.Presentation.Contract.TaskSummary;

namespace Kuroe.Application;

/// <summary>核心只读快照到代码接口视图的映射。快照离开核心时解出执行器报告的中性数据。</summary>
internal sealed class SnapshotMapper(ExecutionReportDecoderCatalog decoders)
{
    /// <summary>核心列表概要转代码接口列表概要。</summary>
    public static App.TaskSummary Summary(CoreTaskSummary task) =>
        new(
            TaskId(task.Id),
            task.Title,
            task.FlowName,
            ViewStates.Of(task.State),
            task.LiveExecutions,
            task.ProgressSteps,
            task.TotalSteps,
            task.PendingCount,
            task.CreatedAt,
            task.LastActivityAt);

    /// <summary>任务快照转视图。</summary>
    public App.TaskSnapshot Task(CoreTaskSnapshot task) =>
        new(
            TaskId(task.Id),
            task.Title,
            Inputs(task.Inputs),
            View(task.View),
            ViewStates.Of(task.State),
            task.LiveExecutions,
            [.. task.RecordEntries.Select(Record)],
            task.CreatedAt,
            task.LastActivityAt)
        {
            Executions = [.. task.Executions.Select(Execution)],
            Pending = [.. task.Pending.Select(pending => new App.PendingStepView(
                pending.Path,
                ViewStates.Of(pending.Kind),
                pending.Question))],
            StartTexts = task.StartTexts is { } texts ? Texts(texts) : null,
        };

    /// <summary>执行快照转视图。</summary>
    public App.ExecutionSnapshot Execution(Kernel.Execution.Contract.State.ExecutionSnapshot execution)
    {
        ErrorOr<ExecutionReportData> decoded = decoders.Decode(execution);

        return new App.ExecutionSnapshot(
            new App.ExecutionId(execution.Id.Value),
            Request(execution.Request),
            ViewStates.Of(execution.State),
            execution.Progress,
            execution.CreatedAt,
            execution.StartedAt,
            execution.FinishedAt,
            [.. execution.Failures.Select(Failure)],
            Usage(decoded),
            new App.ExecutionOutputState(Outputs(execution.Outputs.Outputs)),
            decoded.IsError ? App.ExecutionReportView.Failed(decoded.ErrorsOrEmptyList) : App.ExecutionReportView.Of(Data(decoded.Value)),
            execution.ContinuedFrom is { } from ? new App.ExecutionId(from.Value) : null);
    }

    /// <summary>流程视图转视图。</summary>
    public static App.FlowView View(CoreFlowView view) =>
        new(
            view.Name,
            view.Kind,
            view.Description,
            [.. view.StartPorts.Select(Port)],
            [.. view.Steps.Select(Step)],
            [.. view.Groups.Select(Group)],
            new App.FlowImplementation(view.Implementation.Value))
        {
            Attributes = [.. view.Attributes.Select(Attribute)],
        };

    /// <summary>流程模板转视图。</summary>
    public static App.FlowTemplateView Template(FlowTemplateView template) =>
        new(
            template.Name,
            template.Description,
            [.. template.StartPorts.Select(StartPort)],
            [.. template.Steps.Select(Step)],
            [.. template.Groups.Select(Group)],
            new App.FlowImplementation(template.Implementation.Value))
        {
            Kind = template.Kind,
            Engine = template.Engine,
            Attributes = [.. template.Attributes.Select(Attribute)],
        };

    /// <summary>任务号转代码接口任务号。</summary>
    public static App.TaskId TaskId(TaskId id) => new(id.Value);

    /// <summary>执行号转代码接口执行号。</summary>
    public static App.ExecutionId ExecutionId(ExecutionId id) => new(id.Value);

    private static App.StartInputs Inputs(StartInputs inputs) =>
        new([.. inputs.Values.Select(input => new App.StartInput(new App.PortName(input.Port.Value), input.Text))]);

    private static App.FlowTexts Texts(FlowTexts texts) =>
        new(texts.Texts.ToDictionary(pair => new App.PortName(pair.Key.Value), pair => pair.Value));

    private static App.ProcessRecordEntry Record(ProcessRecordEntry entry) =>
        new(
            entry.At,
            ViewStates.Of(entry.Level),
            entry.Format,
            entry.Label,
            entry.Text,
            entry.Payload,
            entry.Execution is { } execution ? new App.ExecutionId(execution.Value) : null);

    private static App.ExecutionFailure Failure(Kernel.Execution.Contract.ErrorModel.ExecutionFailure failure) =>
        new(failure.Code, failure.Message, failure.Metadata);

    private static App.ExecutionUsage Usage(ErrorOr<ExecutionReportData> decoded)
    {
        if (decoded.IsError)
        {
            return App.ExecutionUsage.None;
        }

        ExecutionReportField? requestsField = decoded.Value.Fields.FirstOrDefault(
            field => field.Key == App.ExecutionReportFields.Requests);
        ExecutionReportField? tokensField = decoded.Value.Fields.FirstOrDefault(
            field => field.Key == App.ExecutionReportFields.Tokens);
        ExecutionReportField? contextField = decoded.Value.Fields.FirstOrDefault(
            field => field.Key == App.ExecutionReportFields.Context);
        ExecutionReportValue.Requests? requests = requestsField?.Value as ExecutionReportValue.Requests;
        ExecutionReportValue.Tokens? tokens = tokensField?.Value as ExecutionReportValue.Tokens;
        ExecutionReportValue.Context? context = contextField?.Value as ExecutionReportValue.Context;

        return new App.ExecutionUsage(
            requests?.Total ?? 0,
            requests?.WithoutUsage ?? 0,
            new App.TokenUsage(
                tokens?.Input,
                tokens?.Output,
                tokens?.Total,
                tokens?.CachedInput,
                tokens?.Reasoning))
        {
            ContextTokens = context?.Value,
        };
    }

    private static App.ExecutionRequest Request(ExecutionRequest request) =>
        new(
            new App.ExecutionOwnerId(request.Owner.Value),
            new App.ExecutionStepId(request.Step.Value),
            new App.ExecutorIdentity(request.Executor.Value),
            [.. request.InputPorts.Select(port => new App.ExecutionInputPort(
                new App.PortName(port.Name.Value),
                ViewStates.Of(port.Kind),
                port.Required,
                port.DefaultText,
                port.Description))],
            [.. request.Inputs.Select(input => new App.ExecutionInputValue(
                new App.PortName(input.Port.Value),
                input.Text,
                input.Source,
                input.SourceKey)
            {
                Parts = [.. input.Parts.Select(part => new App.ExecutionValuePart(
                    part.Text,
                    part.Source,
                    part.SourceKey))],
            })],
            [.. request.OutputPorts.Select(port => new App.ExecutionOutputPort(
                new App.PortName(port.Name.Value),
                ViewStates.Of(port.Kind),
                port.Required,
                port.CarriesTrigger,
                port.Description)
            {
                Origin = ViewStates.Of(port.Origin),
            })]);

    private static App.ExecutionOutputCache Outputs(ExecutionOutputCache outputs) =>
        new()
        {
            ContractOutputs = outputs.ContractOutputs.ToDictionary(
                pair => new App.PortName(pair.Key.Value),
                pair => OutputValue(pair.Value)),
            ExecutorOutputs = outputs.ExecutorOutputs.ToDictionary(
                pair => new App.PortName(pair.Key.Value),
                pair => OutputValue(pair.Value)),
        };

    private static App.ExecutionOutputValue OutputValue(ExecutionOutputValue value) =>
        new(new App.PortName(value.Port.Value), value.Text, value.Fires)
        {
            Parts = [.. value.Parts.Select(part => new App.ExecutionValuePart(
                part.Text,
                part.Source,
                part.SourceKey))],
        };

    private static App.FlowPortView Port(FlowPortView port) =>
        new(port.Name, port.Kind, port.Text, port.Fires)
        {
            Constant = port.Constant,
            Static = port.Static,
        };

    private static App.FlowStartPortView StartPort(FlowStartPortView port) =>
        new(port.Name, port.Kind, port.Description, port.Default, port.Value, ViewStates.Of(port.InputKind), port.HostInput)
        {
            Constant = port.Constant,
        };

    private static App.FlowAttributeView Attribute(FlowAttributeView attribute) =>
        new(attribute.Name, attribute.Value);

    private static App.FlowStepView Step(FlowStepView step) =>
        new(
            step.Path,
            step.Label,
            step.Kind,
            ViewStates.Of(step.State),
            [.. step.Inputs.Select(Port)],
            [.. step.Outputs.Select(Port)],
            [.. step.Executions.Select(FlowExecution)],
            step.MaxExecutions,
            new App.ExecutorIdentity(step.Executor.Value))
        {
            GroupPath = step.GroupPath,
            Instance = step.Instance,
            ExecutionCount = step.ExecutionCount,
            CanRestore = step.CanRestore,
            Block = step.Block,
            Model = step.Model,
            Attributes = [.. step.Attributes.Select(Attribute)],
            SourceBindings = [.. step.SourceBindings.Select(Binding)],
        };

    private static App.FlowGroupView Group(FlowGroupView group) =>
        new(group.Path, group.Label, group.Members)
        {
            ParentGroupPath = group.ParentGroupPath,
            State = ViewStates.Of(group.State),
            TypeName = group.TypeName,
            Inputs = [.. group.Inputs.Select(Port)],
            Outputs = [.. group.Outputs.Select(Port)],
            Instance = group.Instance,
            Instances = group.Instances,
            MaxExecutions = group.MaxExecutions,
            PublicationCount = group.PublicationCount,
        };

    private static App.FlowExecutionView FlowExecution(FlowExecutionView execution) =>
        new(
            execution.Id,
            ViewStates.Of(execution.State),
            execution.Progress,
            [.. execution.Outputs.Select(Port)])
        {
            Round = execution.Round,
            Instance = execution.Instance,
            CreatedAt = execution.CreatedAt,
            StartedAt = execution.StartedAt,
            FinishedAt = execution.FinishedAt,
            Failures = [.. execution.Failures.Select(Failure)],
            ContinuedFrom = execution.ContinuedFrom,
        };

    private static App.FlowSourceBinding Binding(FlowSourceBinding binding) =>
        new([.. binding.Links.Select(link => new App.FlowSourceLink(link.Input, link.Source))]);

    private static App.ExecutionReportData Data(ExecutionReportData data) =>
        new(
            new App.ExecutorIdentity(data.Executor.Value),
            data.Kind,
            ViewStates.Of(data.Phase),
            [.. data.Fields.Select(field => new App.ExecutionReportField(field.Key, Value(field.Value)))],
            data.Detail);

    private static App.ExecutionReportValue Value(ExecutionReportValue value) => value switch
    {
        ExecutionReportValue.Text text => new App.ExecutionReportValue.Text(text.Value),
        ExecutionReportValue.Flag flag => new App.ExecutionReportValue.Flag(flag.Value),
        ExecutionReportValue.Count count => new App.ExecutionReportValue.Count(count.Value),
        ExecutionReportValue.Elapsed elapsed => new App.ExecutionReportValue.Elapsed(elapsed.Value),
        ExecutionReportValue.Requests requests => new App.ExecutionReportValue.Requests(requests.Total, requests.WithoutUsage),
        ExecutionReportValue.Tokens tokens => new App.ExecutionReportValue.Tokens(tokens.Input, tokens.Output, tokens.Total, tokens.CachedInput, tokens.Reasoning),
        ExecutionReportValue.Context context => new App.ExecutionReportValue.Context(context.Value),
        ExecutionReportValue.Texts texts => new App.ExecutionReportValue.Texts(texts.Values),
        _ => throw new ArgumentOutOfRangeException(nameof(value), value.GetType().Name),
    };
}
