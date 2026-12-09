using System.Text.Json;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;

namespace Kuroe.Host.Ability.Tool.Implementation.KuroeInfo;

/// <summary>KuroeInfo 工具的返回 schema，由 data 类型生成。</summary>
static class KuroeInfoToolSchemas
{
    /// <summary>模型目录。</summary>
    public static JsonElement Catalog { get; } =
        Result(ToolDataJson.Schema(KuroeInfoToolJson.Default.CatalogData));

    /// <summary>流程列表。</summary>
    public static JsonElement Flows { get; } =
        Result(ToolDataJson.Schema(KuroeInfoToolJson.Default.FlowsData));

    /// <summary>生效配置。</summary>
    public static JsonElement Config { get; } =
        Result(ToolDataJson.Schema(KuroeInfoToolJson.Default.SettingsData));

    /// <summary>工具面。</summary>
    public static JsonElement Tools { get; } =
        Result(ToolDataJson.Schema(KuroeInfoToolJson.Default.ToolboxData));

    /// <summary>流程详情。</summary>
    public static JsonElement Flow { get; } =
        Result(ToolDataJson.Schema(KuroeInfoToolJson.Default.FlowData));

    /// <summary>任务列表。</summary>
    public static JsonElement Tasks { get; } =
        Result(ToolDataJson.Schema(KuroeInfoToolJson.Default.TasksData));

    /// <summary>任务详情。</summary>
    public static JsonElement Task { get; } =
        Result(ToolDataJson.Schema(KuroeInfoToolJson.Default.TaskDetailData));

    /// <summary>执行详情。</summary>
    public static JsonElement Execution { get; } =
        Result(ToolDataJson.Schema(KuroeInfoToolJson.Default.ExecutionDetailData));

    /// <summary>把 data schema 包成完整返回 schema。</summary>
    private static JsonElement Result(JsonElement data) => ToolReturnSchema.Of(data);
}
