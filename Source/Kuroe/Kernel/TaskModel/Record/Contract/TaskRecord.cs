using Kuroe.Kernel.Execution.Record.Contract;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.Kernel.Execution.Contract.Record;

namespace Kuroe.Kernel.TaskModel.Record.Contract;

/// <summary>任务的完整存档：身份、保存时刻、生命周期、完成事实、记录条目、流程记录与执行记录。</summary>
public sealed record TaskRecord(
    TaskIdentity Identity,
    DateTimeOffset SavedAt,
    TaskLifecycle Lifecycle,
    bool Completed,
    IReadOnlyList<ProcessRecordEntry> RecordEntries,
    FlowRecord Flow,
    IReadOnlyList<ExecutionRecord> Executions);

/// <summary>任务的持久身份。</summary>
public sealed record TaskIdentity(
    TaskId Id,
    string Title,
    DateTimeOffset CreatedAt,
    DateTimeOffset LastActivityAt);

/// <summary>任务锁定的流程记录：身份、定义与状态。</summary>
public sealed record FlowRecord(
    FlowIdentity Identity,
    IFlowDefinitionRecord Definition,
    IFlowStateRecord State);

/// <summary>流程定义的持久记录。由具体流程实现。</summary>
public interface IFlowDefinitionRecord;

/// <summary>流程状态的持久记录。由具体流程实现。</summary>
public interface IFlowStateRecord;