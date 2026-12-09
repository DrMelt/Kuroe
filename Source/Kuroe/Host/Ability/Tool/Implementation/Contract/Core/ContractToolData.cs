using System.ComponentModel;
using System.Text.Json.Serialization;
using Kuroe.Kernel.Execution.Shared.Contract;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.Rules;
using Kuroe.Kernel.Execution.Shared.State;

namespace Kuroe.Host.Ability.Tool.Implementation.Contract;

/// <summary>契约工具 data 的构造与类型定义。</summary>
static class ContractToolData
{
    /// <summary>端口交回后的状态。</summary>
    public static ToolPayload Submit(
        IReadOnlyList<ExecutionOutputValue> recorded,
        ExecutionStatus status) =>
        ToolDataJson.Payload(
            new ContractSubmitData(
                [.. recorded.Select(value => value.Port.Value)],
                Strings(status.OutstandingOutputs),
                Rules(status.RuleEvaluations),
                ContractReceipts.Needs(status))
            {
                Summary = $"已记录 {recorded.Count} 个端口的产出。{ContractReceipts.Needs(status)}",
            },
            ContractToolJson.Default.ContractSubmitData);

    /// <summary>完整契约状态。</summary>
    public static ToolPayload Status(ExecutionStatus status, int attempt, int maxAttempts)
    {
        ContractAttemptLimit limit = maxAttempts == int.MaxValue
            ? ContractAttemptLimit.Unlimited
            : ContractAttemptLimit.Of(maxAttempts);

        return ToolDataJson.Payload(
            new ContractStatusData(
                status.Step.Value,
                attempt,
                limit,
                status.State.ToString(),
                Detail(status.CannotComplete),
                Strings(status.OutstandingOutputs),
                Rules(status.RuleEvaluations),
                ContractReceipts.Needs(status))
            {
                Summary =
                    $"步骤 {status.Step} · 第 {attempt} 轮 · 执行上限 {(maxAttempts == int.MaxValue ? "不限" : maxAttempts.ToString())}\n执行状态：{status.State.Label()}\n{ContractReceipts.Needs(status)}",
            },
            ContractToolJson.Default.ContractStatusData);
    }

    /// <summary>无法完成上报后的状态。</summary>
    public static ToolPayload Report(ExecutionStatus status) =>
        ToolDataJson.Payload(
            ReportData(status) with
            {
                Summary = $"已记录本轮无法完成：{status.CannotComplete?.Reason}。{ContractReceipts.Needs(status)}",
            },
            ContractToolJson.Default.ContractReportData);

    /// <summary>撤回无法完成上报后的状态。</summary>
    public static ToolPayload Withdraw(ExecutionStatus status) =>
        ToolDataJson.Payload(
            ReportData(status) with
            {
                Summary = $"已撤回本轮无法完成。{ContractReceipts.Needs(status)}",
            },
            ContractToolJson.Default.ContractReportData);

    /// <summary>无法完成上报结果的共享形状。</summary>
    private static ContractReportData ReportData(ExecutionStatus status) =>
        new(
            Detail(status.CannotComplete),
            Strings(status.OutstandingOutputs),
            Rules(status.RuleEvaluations),
            ContractReceipts.Needs(status));

    /// <summary>无法完成上报详情。</summary>
    private static ContractReportDetailData? Detail(CannotCompleteReport? report) =>
        report is { } value ? new ContractReportDetailData(value.Reason) : null;

    /// <summary>规则判定结果。</summary>
    private static IReadOnlyList<ContractRuleData> Rules(
        IReadOnlyList<ExecutionRuleEvaluation> evaluations) =>
        [
            .. evaluations.Select(evaluation => new ContractRuleData
            {
                Name = evaluation.Name.Value,
                Outcome = evaluation.Outcome,
                Message = evaluation.Message,
                Expression = ContractExpressionData.From(evaluation.Expression),
                Actual = evaluation.Ports.ToDictionary(port => port.Name.Value, port => port.State.ToString()),
            }),
        ];

    /// <summary>把端口名序列写成字符串列表。</summary>
    private static IReadOnlyList<string> Strings(IEnumerable<ExecutionPortName> values) =>
        [.. values.Select(value => value.Value)];
}

/// <summary>端口交回结果。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ContractSubmitData(
    IReadOnlyList<string> Recorded,
    IReadOnlyList<string> Outstanding,
    IReadOnlyList<ContractRuleData> Rules,
    [property: Description("本轮后续动作提示。")] string Guidance) : ToolData;

/// <summary>契约状态。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ContractStatusData(
    [property: Description("当前步骤。")] string Step,
    [property: Description("当前轮次。")] int Attempt,
    [property: Description("执行上限，没有上限时为不限。")]
    [property: ToolSchema("""{"type":["integer","string"]}""")]
    ContractAttemptLimit MaxAttempts,
    [property: Description("节点状态。")] string State,
    [property: Description("无法完成上报，未上报时为空。")]
    [property: JsonRequired]
    ContractReportDetailData? CannotComplete,
    [property: Description("尚缺的输出端口。")] IReadOnlyList<string> Outstanding,
    [property: Description("规则状态。")] IReadOnlyList<ContractRuleData> Rules,
    [property: Description("本轮后续动作提示。")] string Guidance) : ToolData;

/// <summary>无法完成上报结果。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ContractReportData(
    [property: Description("无法完成上报，未上报时为空。")]
    [property: JsonRequired]
    ContractReportDetailData? CannotComplete,
    [property: Description("尚缺的输出端口。")] IReadOnlyList<string> Outstanding,
    [property: Description("规则状态。")] IReadOnlyList<ContractRuleData> Rules,
    [property: Description("本轮后续动作提示。")] string Guidance) : ToolData;

/// <summary>无法完成上报的详情。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ContractReportDetailData(
    [property: Description("无法完成的原因。")] string Reason);

/// <summary>一条规则的状态。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ContractRuleData
{
    /// <summary>规则名。</summary>
    [Description("规则名。")]
    public required string Name { get; init; }

    /// <summary>判定结果。</summary>
    [Description("判定结果。")]
    public required ExecutionRuleOutcome Outcome { get; init; }

    /// <summary>规则提示文本，未给出时为空。</summary>
    [Description("规则提示文本，未给出时为空。")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Message { get; init; }

    /// <summary>规则表达式。</summary>
    [Description("规则表达式。")]
    [ToolSchema("""{"type":"object"}""")]
    public required ContractExpressionData Expression { get; init; }

    /// <summary>引用端口的当前状态。</summary>
    [Description("引用端口的当前状态。")]
    public required IReadOnlyDictionary<string, string> Actual { get; init; }
}

/// <summary>契约工具 data 的 JSON 类型元数据。</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(ContractSubmitData))]
[JsonSerializable(typeof(ContractStatusData))]
[JsonSerializable(typeof(ContractReportData))]
[JsonSerializable(typeof(ContractExpressionData))]
[JsonSerializable(typeof(ContractAttemptLimit))]
internal partial class ContractToolJson : JsonSerializerContext;