using Kuroe.Kernel.TaskModel.Contract;
using System.Text.Json;
using Kuroe.Kernel.Execution.Contract.Record;
using Kuroe.Kernel.Execution.Contract.State;

namespace Kuroe.Kernel.TaskModel.Persistence.Serialization.Contract;

/// <summary>存档文档：版本与任务形状。</summary>
public sealed record TaskRecordDocument(int Version, TaskRecordData? Task);

/// <summary>任务存档的通用形状。</summary>
public sealed record TaskRecordData(
    TaskIdentityData? Identity,
    DateTimeOffset? SavedAt,
    TaskLifecycle Lifecycle,
    bool Completed,
    List<ProcessRecordEntryData>? RecordEntries,
    FlowData? Flow,
    List<ExecutionRecordData>? Executions);

/// <summary>任务身份的形状。</summary>
public sealed record TaskIdentityData(
    string? Id,
    string? Title,
    DateTimeOffset CreatedAt,
    DateTimeOffset LastActivityAt);

/// <summary>一条记录条目的形状。</summary>
public sealed record ProcessRecordEntryData(
    DateTimeOffset At,
    ProcessRecordLevel Level,
    string? Format,
    string? Label,
    string? Text,
    string? Payload,
    int? Execution);

/// <summary>流程记录的形状。定义与状态由流程实现自己的编解码器解释。</summary>
public sealed record FlowData(
    string? Name,
    string? Kind,
    string? Implementation,
    JsonElement? Definition,
    JsonElement? State);

/// <summary>一次执行的形状。</summary>
public sealed record ExecutionRecordData(
    int Id,
    string? Step,
    string? Executor,
    ExecutionState State,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt,
    List<ExecutionFailureData>? Failures,
    ExecutionPayloadsData? Data,
    List<ExecutionInputData>? Inputs,
    ExecutionOutputStateData? Outputs,
    int? ContinuedFrom);

/// <summary>一次执行失败原因的形状：错误码、说明与结构化元数据。</summary>
public sealed record ExecutionFailureData(
    string? Code,
    string? Message,
    Dictionary<string, string>? Metadata = null);

/// <summary>一次执行进入某个输入端口的取值与来源标识。</summary>
public sealed record ExecutionInputData(string? Port, string? Source, string? Text);

/// <summary>一次执行附带的三部分数据：执行器自定义数据、恢复数据与报告。</summary>
public sealed record ExecutionPayloadsData(
    ExecutionPayloadData? Custom,
    ExecutionPayloadData? Restore,
    ExecutionPayloadData? Report);

/// <summary>一份格式名与负载文本。</summary>
public sealed record ExecutionPayloadData(string? Format, string? Payload);

/// <summary>一次执行的输出状态：契约段与执行器段各自一张端口表，以及本轮的无法完成上报。</summary>
public sealed record ExecutionOutputStateData(
    List<PortValueData>? ContractOutputs,
    List<PortValueData>? ExecutorOutputs,
    CannotCompleteData? CannotComplete);

/// <summary>一次执行的无法完成上报。</summary>
public sealed record CannotCompleteData(string? Reason);

/// <summary>一个交回端口的值。</summary>
public sealed record PortValueData(string? Port, string? Text, bool? Trigger)
{
    /// <summary>端口的多段内容。</summary>
    public List<PortPartData>? Parts { get; init; }
}

/// <summary>端口内容段：文本与来源。</summary>
public sealed record PortPartData(string? Text, string? Source, string? SourceKey);
