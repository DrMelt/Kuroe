using System.Text.Json;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;

namespace Kuroe.Host.Ability.Tool.Implementation.ContractTools;

/// <summary>契约工具的返回 schema，由 data 类型生成。</summary>
static class ContractToolSchemas
{
    /// <summary>端口交回结果。</summary>
    public static JsonElement Port { get; } =
        Result(ToolDataJson.Schema(ContractToolJson.Default.ContractSubmitData));

    /// <summary>契约状态。</summary>
    public static JsonElement Status { get; } =
        Result(ToolDataJson.Schema(ContractToolJson.Default.ContractStatusData));

    /// <summary>无法完成上报结果。</summary>
    public static JsonElement CannotComplete { get; } =
        Result(ToolDataJson.Schema(ContractToolJson.Default.ContractReportData));

    /// <summary>撤回无法完成上报结果。</summary>
    public static JsonElement Withdraw { get; } =
        Result(ToolDataJson.Schema(ContractToolJson.Default.ContractReportData));

    /// <summary>把 data schema 包成完整返回 schema。</summary>
    private static JsonElement Result(JsonElement data) => ToolReturnSchema.Of(data);
}
