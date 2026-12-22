using ErrorOr;
using Kuroe.Kernel.Execution.Record.Contract;
using Kuroe.Kernel.TaskModel.Record.Contract;
using RecordExecutionId = Kuroe.Kernel.Execution.Contract.Identity.ExecutionId;
using RecordExecutionPortName = Kuroe.Kernel.Execution.Contract.PortContract.ExecutionPortName;
using RecordExecutionOutputValue = Kuroe.Kernel.Execution.Contract.PortContract.ExecutionOutputValue;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.Kernel.Execution.Contract;
using Kuroe.Kernel.Execution.Contract.ErrorModel;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Record;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Report;

namespace Kuroe.Kernel.TaskModel.Persistence.Serialization.Contract;

/// <summary>任务存档与通用存档文档之间的映射与校验。流程定义与状态交给按身份注册的编解码器。</summary>
public sealed class TaskRecordSerializationMapper(IReadOnlyList<IFlowRecordCodec> codecs)
{
    private readonly IReadOnlyList<IFlowRecordCodec> _codecs = codecs;

    /// <summary>把任务存档写成通用文档，写入当前版本。</summary>
    public ErrorOr<TaskRecordDocument> ToDocument(TaskRecord record)
    {
        ErrorOr<FlowData> flow;
        try
        {
            flow = ToData(record.Flow);
        }
        catch (NotSupportedException ex)
        {
            return [Error.Failure(FlowErrorCodes.RecordWrite, $"写出存档失败：{ex.Message}")];
        }

        if (flow.IsError)
        {
            return flow.ErrorsOrEmptyList;
        }

        return new TaskRecordDocument(
            TaskRecordSerializationVersion.Current,
            new TaskRecordData(
                new TaskIdentityData(
                    record.Identity.Id.Value,
                    record.Identity.Title,
                    record.Identity.CreatedAt,
                    record.Identity.LastActivityAt),
                record.SavedAt,
                record.Lifecycle,
                record.Completed,
                [.. record.RecordEntries.Select(ToData)],
                flow.Value,
                [.. record.Executions.Select(ToData)]));
    }

    private ErrorOr<FlowData> ToData(FlowRecord flow)
    {
        IFlowRecordCodec? codec = Find(flow.Identity, writing: true);
        if (codec is null)
        {
            return [Error.Failure(
                FlowErrorCodes.RecordWrite,
                $"没有流程记录编解码处理 {flow.Identity.Kind}/{flow.Identity.Implementation}。")];
        }

        ErrorOr<FlowRecordData> data = codec.Write(flow.Definition, flow.State);
        if (data.IsError)
        {
            return data.ErrorsOrEmptyList;
        }

        return new FlowData(
            flow.Identity.Name.Value,
            flow.Identity.Kind,
            flow.Identity.Implementation,
            data.Value.Definition,
            data.Value.State);
    }

    /// <summary>把通用文档还原为任务存档，版本不符或字段不合法时返回错误。</summary>
    public ErrorOr<TaskRecord> FromDocument(TaskRecordDocument? document)
    {
        if (document is null)
        {
            return [Error.Failure(FlowErrorCodes.RecordFormat, "存档为空。")];
        }

        if (!TaskRecordSerializationVersion.IsReadable(document.Version))
        {
            return [Error.Failure(FlowErrorCodes.RecordVersion, $"不支持的存档版本 {document.Version}。")];
        }

        try
        {
            return ReadTask(document.Task);
        }
        catch (FormatException ex)
        {
            return [Error.Failure(FlowErrorCodes.RecordFormat, ex.Message)];
        }
        catch (ArgumentException ex)
        {
            return [Error.Failure(FlowErrorCodes.RecordFormat, ex.Message)];
        }
    }

    private static ProcessRecordEntryData ToData(ProcessRecordEntry entry) =>
        new(entry.At, entry.Level, entry.Format, entry.Label, entry.Text, entry.Payload, entry.Execution?.Value);

    private static ExecutionData ToData(ExecutionRecord execution) =>
        new(
            execution.Id.Value,
            execution.Step.Value,
            execution.Executor.Value,
            execution.State,
            execution.CreatedAt,
            execution.StartedAt,
            execution.FinishedAt,
            [.. execution.Failures.Select(ToData)],
            ToData(execution.Usage),
            [.. execution.Inputs.Select(ToData)],
            ToData(execution.RestoreData),
            ToData(execution.Outputs),
            ToData(execution.Report),
            execution.ContinuedFrom?.Value);

    private static ExecutionReportData ToData(ExecutionReport report) =>
        new(report.Format, report.Payload);

    private static ExecutionFailureData ToData(ExecutionFailure failure) =>
        new(
            failure.Code,
            failure.Message,
            failure.Metadata is { Count: > 0 } metadata
                ? metadata.ToDictionary(pair => pair.Key, pair => pair.Value)
                : null);

    private static ExecutionInputData ToData(ExecutionInputRecord input) =>
        new(input.Port.Value, input.Source, input.Text);

    private static RestorePayloadData? ToData(ExecutionRestoreRecord? data) =>
        data is null
            ? null
            : new RestorePayloadData(data.Format, data.Payload);

    private static ExecutionOutputStateData? ToData(ExecutionOutputStateRecord? outputs)
    {
        if (outputs is null)
        {
            return null;
        }

        CannotCompleteData? report = outputs.CannotComplete is { } reason
            ? new CannotCompleteData(reason.Reason)
            : null;

        return new ExecutionOutputStateData(
            ToData(outputs.ContractOutputs),
            ToData(outputs.ExecutorOutputs),
            report);
    }

    /// <summary>端口表原样写出，读取后按端口表还原，端口顺序不承载语义。</summary>
    private static List<PortValueData>? ToData(
        IReadOnlyDictionary<RecordExecutionPortName, RecordExecutionOutputValue>? section) =>
        section is not { Count: > 0 }
            ? null
            : [.. section.Values.Select(ToData)];

    private static PortValueData ToData(RecordExecutionOutputValue value) =>
        new(value.Port.Value, value.Text, value.Fires)
        {
            Parts = ToData(value.Parts),
        };

    private static List<PortPartData>? ToData(IReadOnlyList<ExecutionValuePart> parts) =>
        parts.Count == 0
            ? null
            : [.. parts.Select(part => new PortPartData(part.Text, part.Source, part.SourceKey))];

    private static ExecutionUsageData ToData(ExecutionUsageRecord usage) =>
        new(usage.RequestCount, usage.RequestsWithoutUsage, ToData(usage.Tokens), usage.ContextTokens);

    private static TokenUsageData ToData(TokenUsageRecord tokens) =>
        new(tokens.Input, tokens.Output, tokens.Total, tokens.CachedInput, tokens.Reasoning);
    private ErrorOr<TaskRecord> ReadTask(TaskRecordData? dto)
    {
        if (dto is null)
        {
            return [Error.Failure(FlowErrorCodes.RecordFormat, "存档缺少任务。")];
        }

        TaskIdentityData identity = dto.Identity
            ?? throw new FormatException("存档缺少任务身份。");
        FlowData flow = dto.Flow ?? throw new FormatException("存档缺少流程记录。");
        List<ProcessRecordEntryData> entries = dto.RecordEntries
            ?? throw new FormatException("存档缺少任务记录条目。");
        DateTimeOffset savedAt = dto.SavedAt ?? identity.LastActivityAt;

        ErrorOr<FlowRecord> flowRecord = ReadFlow(flow);
        if (flowRecord.IsError)
        {
            return flowRecord.ErrorsOrEmptyList;
        }

        return new TaskRecord(
            new TaskIdentity(
                ReadId(identity.Id),
                RequiredText(identity.Title, "任务标题"),
                identity.CreatedAt,
                identity.LastActivityAt),
            savedAt,
            dto.Lifecycle,
            dto.Completed,
            ReadRecords(entries),
            flowRecord.Value,
            [.. (dto.Executions ?? []).Select(ReadExecution)]);
    }

    private ErrorOr<FlowRecord> ReadFlow(FlowData dto)
    {
        string kind = RequiredText(dto.Kind, "流程种类");
        FlowIdentity identity = new(
            new FlowName(RequiredText(dto.Name, "流程名")),
            kind,
            RequiredText(dto.Implementation, "实现标识"));
        IFlowRecordCodec? codec = Find(identity, writing: false);
        if (codec is null)
        {
            return [Error.Failure(
                FlowErrorCodes.RecordFormat,
                $"没有流程记录编解码处理 {kind}/{identity.Implementation}。")];
        }

        FlowRecordData data = new(
            dto.Definition ?? throw new FormatException("存档缺少流程定义。"),
            dto.State ?? throw new FormatException("存档缺少流程状态。"));

        ErrorOr<IFlowDefinitionRecord> definition = codec.ReadDefinition(data);
        if (definition.IsError)
        {
            return definition.ErrorsOrEmptyList;
        }

        ErrorOr<IFlowStateRecord> state = codec.ReadState(data);

        return state.IsError
            ? state.ErrorsOrEmptyList
            : new FlowRecord(identity, definition.Value, state.Value);
    }

    private static ExecutionRecord ReadExecution(ExecutionData dto)
    {
        ExecutorIdentity executor = new(RequiredText(dto.Executor, "执行器身份"));

        return new ExecutionRecord(
            new RecordExecutionId(dto.Id),
            new ExecutionStepId(RequiredText(dto.Step, "执行步骤")),
            executor,
            dto.State,
            dto.CreatedAt,
            dto.StartedAt,
            dto.FinishedAt,
            [.. (dto.Failures ?? []).Select(ReadFailure)],
            ReadUsage(dto.Usage),
            [.. (dto.Inputs ?? []).Select(ReadExecutionInput)],
            ReadRestoreData(dto.RestoreData),
            ReadOutputs(dto.Outputs),
            ReadReport(dto.Report, executor),
            dto.ContinuedFrom is { } continuedFrom ? new RecordExecutionId(continuedFrom) : null);
    }

    private static ExecutionFailure ReadFailure(ExecutionFailureData dto) =>
        new(
            RequiredText(dto.Code, "失败错误码"),
            RequiredText(dto.Message, "失败说明"),
            dto.Metadata);

    private static ExecutionInputRecord ReadExecutionInput(ExecutionInputData dto) =>
        new(
            new RecordExecutionPortName(RequiredText(dto.Port, "输入端口")),
            dto.Source ?? string.Empty,
            dto.Text ?? string.Empty);

    private static ExecutionOutputStateRecord? ReadOutputs(ExecutionOutputStateData? dto)
    {
        if (dto is null)
        {
            return null;
        }

        CannotCompleteReport? report = dto.CannotComplete?.Reason is { } reason
            ? new CannotCompleteReport(reason)
            : null;

        return new ExecutionOutputStateRecord(
            ReadSection(dto.ContractOutputs, "契约端口"),
            ReadSection(dto.ExecutorOutputs, "执行器端口"),
            report);
    }

    private static Dictionary<RecordExecutionPortName, RecordExecutionOutputValue>? ReadSection(
        List<PortValueData>? values,
        string portField)
    {
        if (values is not { Count: > 0 })
        {
            return null;
        }

        Dictionary<RecordExecutionPortName, RecordExecutionOutputValue> section = [];
        foreach (PortValueData value in values)
        {
            RecordExecutionOutputValue output = ReadPortValue(value, portField);
            section.Add(output.Port, output);
        }

        return section;
    }

    private static RecordExecutionOutputValue ReadPortValue(PortValueData dto, string portField) =>
        new(
            new RecordExecutionPortName(RequiredText(dto.Port, portField)),
            dto.Text,
            dto.Trigger ?? true)
        {
            Parts = ReadParts(dto.Parts),
        };

    private static IReadOnlyList<ExecutionValuePart> ReadParts(List<PortPartData>? parts) =>
        parts is null
            ? []
            : [.. parts.Select(part => new ExecutionValuePart(
                part.Text ?? string.Empty,
                part.Source,
                part.SourceKey))];

    private static ExecutionRestoreRecord? ReadRestoreData(RestorePayloadData? dto) =>
        dto is null
            ? null
            : new ExecutionRestoreRecord(
                dto.Format ?? throw new FormatException("恢复数据缺少格式。"),
                dto.Payload ?? throw new FormatException("恢复数据缺少负载。"));

    private static ExecutionReport ReadReport(ExecutionReportData? dto, ExecutorIdentity executor)
    {
        if (dto is null)
        {
            throw new FormatException("执行记录缺少执行器报告。");
        }

        return new ExecutionReport(
            executor,
            RequiredText(dto.Format, "执行报告格式"),
            dto.Payload ?? throw new FormatException("执行报告缺少负载。"));
    }

    private static ExecutionUsageRecord ReadUsage(ExecutionUsageData? dto)
    {
        if (dto is null)
        {
            throw new FormatException("执行记录缺少用量。");
        }

        if (dto.Tokens is null)
        {
            throw new FormatException("执行记录缺少 token 用量。");
        }

        return new ExecutionUsageRecord(
            dto.RequestCount,
            dto.RequestsWithoutUsage,
            ReadTokenUsage(dto.Tokens),
            dto.ContextTokens);
    }

    private static TokenUsageRecord ReadTokenUsage(TokenUsageData dto) =>
        new(dto.Input, dto.Output, dto.Total, dto.CachedInput, dto.Reasoning);

    private static IReadOnlyList<ProcessRecordEntry> ReadRecords(List<ProcessRecordEntryData> entries) =>
        [.. entries.Select(entry => new ProcessRecordEntry(
            entry.At,
            entry.Level,
            RequiredText(entry.Format, "记录格式"),
            RequiredText(entry.Label, "记录标签"),
            entry.Text ?? throw new FormatException("存档缺少记录文本。"),
            entry.Payload ?? string.Empty,
            entry.Execution is { } execution ? new RecordExecutionId(execution) : null))];

    private IFlowRecordCodec? Find(FlowIdentity identity, bool writing)
    {
        IFlowRecordCodec[] found = [.. _codecs.Where(codec => codec.Claims(identity))];

        return found.Length switch
        {
            1 => found[0],
            0 => null,
            _ => writing
                ? throw new NotSupportedException($"多个流程记录编解码同时处理 {identity.Kind}/{identity.Implementation}。")
                : throw new FormatException($"多个流程记录编解码同时处理 {identity.Kind}/{identity.Implementation}。"),
        };
    }

    private static TaskId ReadId(string? text) =>
        TaskId.TryParse(text, out TaskId id)
            ? id
            : throw new FormatException($"任务键不合法：{text ?? "空"}。");

    private static string RequiredText(string? text, string field) =>
        string.IsNullOrWhiteSpace(text)
            ? throw new FormatException($"存档缺少{field}。")
            : text;
}