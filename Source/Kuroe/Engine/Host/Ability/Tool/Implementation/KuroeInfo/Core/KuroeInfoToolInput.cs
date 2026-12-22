using System.ComponentModel;
using System.Text.Json.Serialization;
using Kuroe.Host.Ability.Tool.Surface.Contract.Argument;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;

namespace Kuroe.Host.Ability.Tool.Implementation.KuroeInfo;

/// <summary>查看流程详情的输入。</summary>
internal sealed record GetFlowInput(
    [property: JsonRequired, Description("要查看的流程名")] string FlowName,
    [property: Description("流程实现，如 graph 或 maf；省略时列出全部实现")] string? Engine = null) : IToolInput;

/// <summary>查看任务详情的输入。</summary>
internal sealed record GetTaskInput(
    [property: JsonRequired, Description("要查看的任务键，可用完整键或末尾 8 位")] string TaskId) : IToolInput;

/// <summary>查看执行详情的输入。</summary>
internal sealed record GetExecutionInput(
    [property: JsonRequired, Description("要查看的执行号，正整数")]
    [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    [property: ToolSchema("""{"type":"integer"}""")]
    int ExecutionId) : IToolInput;