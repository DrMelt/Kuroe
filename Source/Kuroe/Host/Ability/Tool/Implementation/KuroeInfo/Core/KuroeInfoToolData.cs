using System.ComponentModel;
using System.Text.Json.Serialization;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Kernel.Execution.Contract.Record;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.Kernel.TaskModel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Host.Ability.Tool.Implementation.KuroeInfo;

/// <summary>模型目录。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CatalogData(
    IReadOnlyList<CatalogProviderData> Providers,
    IReadOnlyList<CatalogModelData> Models,
    [property: JsonRequired] string? CurrentModel) : IToolData;

/// <summary>目录中的提供商。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CatalogProviderData(string Name, string Endpoint, bool CredentialSet);

/// <summary>目录中的模型。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CatalogModelData(string Name, string Provider, string ProviderModelName);

/// <summary>流程列表。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FlowsData(IReadOnlyList<FlowListItemData> Flows) : IToolData;

/// <summary>流程列表项。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FlowListItemData(
    string Name,
    [property: JsonRequired] string? Engine,
    [property: JsonRequired] string? Description,
    IReadOnlyList<string> Steps);

/// <summary>生效配置。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SettingsData(
    string UserSettingsFile,
    IReadOnlyList<SettingsSectionData> Sections) : IToolData;

/// <summary>配置节。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SettingsSectionData(string Name, IReadOnlyList<SettingsEntryData> Entries);

/// <summary>配置项。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SettingsEntryData(string Name, string Path, string Value, bool FromUserLayer);

/// <summary>工具面。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ToolboxData(
    IReadOnlyList<DialogueGroupData> DialogueGroups,
    IReadOnlyList<ConfiguredToolData> ConfiguredTools) : IToolData;

/// <summary>对话工具组。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DialogueGroupData(string Name, IReadOnlyList<string> Tools);

/// <summary>配置工具。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ConfiguredToolData(
    string CallName,
    string Path,
    string Description,
    string Configuration,
    IReadOnlyList<string> Parameters);

/// <summary>流程详情。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FlowData(IReadOnlyList<FlowDetailData> Flows) : IToolData;

/// <summary>流程详情项。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FlowDetailData(
    string Name,
    [property: JsonRequired] string? Engine,
    [property: JsonRequired] string? Description,
    IReadOnlyList<string> StartPorts,
    IReadOnlyList<FlowGroupData> Groups,
    IReadOnlyList<FlowStepData> Steps);

/// <summary>流程分组。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FlowGroupData(
    string Path,
    string Label,
    string? TypeName,
    string? ParentGroupPath,
    IReadOnlyList<string> Inputs,
    IReadOnlyList<string> Outputs);

/// <summary>流程步骤。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FlowStepData(
    string Path,
    string Label,
    string Kind,
    string? Model,
    string? GroupPath,
    IReadOnlyList<FlowAttributeData> Attributes,
    IReadOnlyList<string> SourceBindings,
    IReadOnlyList<string> Inputs,
    IReadOnlyList<string> Outputs);

/// <summary>流程步骤属性。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FlowAttributeData(string Name, string Value);

/// <summary>任务列表。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TasksData(
    [property: Description("最近的任务列表，按创建时间排列，超过上限时取最近的。")] IReadOnlyList<TaskListItemData> Tasks,
    [property: Description("截断前的任务总数。")] int TotalTasks,
    [property: Description("任务列表是否被截断。")] bool Truncated) : IToolData;

/// <summary>任务列表项。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TaskListItemData(
    string Id,
    string Title,
    TaskState State,
    int ProgressSteps,
    int TotalSteps,
    int LiveExecutions,
    int Executions,
    string LastActivityAt);
/// <summary>任务详情。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TaskDetailData(
    string Id,
    string Title,
    TaskState State,
    TaskFlowData Flow,
    IReadOnlyList<TaskInputData> Inputs,
    IReadOnlyList<TaskPendingData> Pending,
    IReadOnlyList<TaskExecutionData> Executions,
    [property: Description("截断前的执行总数。")] int TotalExecutions,
    [property: Description("执行列表是否被截断。")] bool ExecutionsTruncated) : IToolData;

/// <summary>任务关联的流程。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TaskFlowData(string Name, string Kind, int TotalSteps);

/// <summary>任务启动输入。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TaskInputData(
    string Port,
    [property: Description("开始输入的文本，超过上限时截断。")] string Text,
    [property: Description("开始输入文本是否被截断。")] bool Truncated);

/// <summary>等待外部输入的步骤。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TaskPendingData(
    string Path,
    PendingStepKind Kind,
    [property: Description("待处理步骤的提问，超过上限时截断。")] string? Question,
    [property: Description("提问是否被截断。")] bool QuestionTruncated);

/// <summary>任务下的执行概况。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TaskExecutionData(
    int Id,
    int Round,
    ExecutionState State,
    string Progress,
    ExecutionUsageData Usage,
    double ElapsedSeconds);

/// <summary>执行用量。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ExecutionUsageData(
    int RequestCount,
    int RequestsWithoutUsage,
    long? InputTokens,
    long? OutputTokens,
    long? TotalTokens,
    long? CachedInputTokens,
    long? ReasoningTokens,
    long? ContextTokens);

/// <summary>执行详情。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ExecutionDetailData(
    int ExecutionId,
    string TaskId,
    string Step,
    ExecutionState State,
    string Progress,
    [property: JsonRequired] string? StartedAt,
    [property: JsonRequired] string? FinishedAt,
    double ElapsedSeconds,
    ExecutionUsageData Usage,
    IReadOnlyList<ExecutionInputData> Inputs,
    ExecutionProcessData Process,
    [property: Description("失败说明，超过上限时截断，没有失败时为空。")]
    [property: JsonRequired]
    string? Failure,
    [property: Description("失败说明是否被截断。")] bool FailureTruncated) : IToolData;

/// <summary>执行输入。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ExecutionInputData(
    string Port,
    string? Source,
    [property: Description("压成一行后的输入文本，超过上限时截断。")] string Text,
    [property: Description("输入文本是否被截断。")] bool Truncated);

/// <summary>执行过程记录。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ExecutionProcessData(
    [property: Description("未返回的较早条目数。")] int Dropped,
    [property: Description("最近的过程记录条目。")] IReadOnlyList<ExecutionProcessRecordData> Entries);

/// <summary>执行过程条目。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ExecutionProcessRecordData(
    string At,
    ProcessRecordLevel Level,
    [property: Description("记录格式。")] string Format,
    string Label,
    [property: Description("记录文本，超过上限时截断。")] string Text,
    [property: Description("记录文本是否被截断。")] bool Truncated,
    [property: Description("结构化载荷，超过上限时截断。")] string Payload,
    [property: Description("载荷是否被截断。")] bool PayloadTruncated);

/// <summary>KuroeInfo 工具 data 的 JSON 类型元数据。</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(CatalogData))]
[JsonSerializable(typeof(FlowsData))]
[JsonSerializable(typeof(SettingsData))]
[JsonSerializable(typeof(ToolboxData))]
[JsonSerializable(typeof(FlowData))]
[JsonSerializable(typeof(TasksData))]
[JsonSerializable(typeof(TaskDetailData))]
[JsonSerializable(typeof(ExecutionDetailData))]
[JsonSerializable(typeof(GetFlowInput))]
[JsonSerializable(typeof(GetTaskInput))]
[JsonSerializable(typeof(GetExecutionInput))]
internal sealed partial class KuroeInfoToolJson : JsonSerializerContext;
