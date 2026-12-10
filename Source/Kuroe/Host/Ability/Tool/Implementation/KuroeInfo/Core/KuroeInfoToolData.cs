using System.Text.Json.Serialization;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;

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
public sealed record TasksData(IReadOnlyList<TaskListItemData> Tasks) : IToolData;

/// <summary>任务列表项。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TaskListItemData(
    string Id,
    string Title,
    string State,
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
    string State,
    TaskFlowData Flow,
    IReadOnlyList<TaskInputData> Inputs,
    IReadOnlyList<TaskPendingData> Pending,
    IReadOnlyList<TaskExecutionData> Executions) : IToolData;

/// <summary>任务关联的流程。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TaskFlowData(string Name, string Kind, int TotalSteps);

/// <summary>任务启动输入。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TaskInputData(string Port, string Text);

/// <summary>等待外部输入的步骤。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TaskPendingData(string Path, string Kind, string? Question);

/// <summary>任务下的执行概况。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TaskExecutionData(
    int Id,
    int Round,
    string State,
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
    string State,
    string Progress,
    [property: JsonRequired] string? StartedAt,
    [property: JsonRequired] string? FinishedAt,
    double ElapsedSeconds,
    ExecutionUsageData Usage,
    IReadOnlyList<ExecutionInputData> Inputs,
    ExecutionProcessData Process,
    [property: JsonRequired] string? Failure) : IToolData;

/// <summary>执行输入。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ExecutionInputData(string Port, string? Source, string Text);

/// <summary>执行过程记录。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ExecutionProcessData(int Dropped, IReadOnlyList<ExecutionJournalData> Entries);

/// <summary>执行过程条目。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ExecutionJournalData(string At, string Level, string Label, string Text);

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
internal partial class KuroeInfoToolJson : JsonSerializerContext;
