using ErrorOr;
using Kuroe.Host.Ability.Runner.Llm.SessionState;
using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Restore;
using Kuroe.Kernel.Execution.Contract.Runtime;

namespace Kuroe.Host.Ability.Runner.Llm.Execution;

/// <summary>为 Llm 执行节点建立单次执行的运行器，并校验与建立恢复执行。</summary>
public sealed class LlmExecutionRunnerFactory(
    SessionFactory sessions) : IExecutionRunnerFactory, IExecutionRestorer
{
    /// <summary>为一次普通执行建立运行器。</summary>
    public IExecutionRunner Create(
        IExecutionParameters parameters,
        IExecutionRequestEntry requests) =>
        parameters is LlmExecutionParameters llm
            ? new LlmExecutionRunner(sessions, requests, llm)
            : throw new InvalidOperationException("Llm 执行节点的参数类型不匹配。");

    /// <summary>从执行数据取出 Llm 会话恢复载荷，没有时为空。</summary>
    public ExecutionPayload? RestorePayload(ExecutionData data) => data.Find(AgentSessionCodec.Format);

    /// <summary>校验恢复负载的格式与模型并装配一次恢复。已上报无法完成的执行不允许恢复。</summary>
    public ErrorOr<IExecutionRestoreData> Prepare(ExecutionRestoreContext context)
    {
        try
        {
            if (context.Contract.CannotComplete is { } report)
            {
                return Error.Failure(LlmErrorCodes.Restore, $"执行已上报无法完成：{report.Reason}");
            }

            LlmAgentSessionPayload restored = AgentSessionCodec.Decode(context.Payload);
            string? model = (context.Invocation.Parameters as LlmExecutionParameters)?.Model;
            if (restored.Model != model)
            {
                return Error.Failure(
                    LlmErrorCodes.Restore,
                    $"恢复载荷属于模型 {restored.Model}，当前执行使用 {model ?? "未声明模型"}。");
            }

            return restored;
        }
        catch (Exception ex)
        {
            return Error.Failure(LlmErrorCodes.Restore, $"恢复载荷不可读：{ex.Message}");
        }
    }

    /// <summary>按恢复结果建立运行器。</summary>
    public IExecutionRunner CreateRestored(
        ExecutionRestoreContext context,
        IExecutionRestoreData data,
        IExecutionRequestEntry requests) =>
        data is LlmAgentSessionPayload state && context.Invocation.Parameters is LlmExecutionParameters parameters
            ? new LlmExecutionRunner(sessions, requests, parameters, state)
            : throw new InvalidOperationException("Llm 恢复载荷类型不匹配。");
}