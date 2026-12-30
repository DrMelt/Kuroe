using ErrorOr;
using Kuroe.Application.Model;
using Kuroe.Transport.Client.Contract;

using Kuroe.EventGateway.Errors;
namespace Kuroe.EventGateway.Processing;

/// <summary>事件入口经客户端会话提交任务：本地模式直接使用代码接口会话，远程模式经网络客户端访问 Kuroe.Server。</summary>
internal sealed class GatewayClient(IClientSession session)
{
    /// <summary>读取流程模板列表。</summary>
    public Task<ErrorOr<IReadOnlyList<FlowTemplateView>>> FlowsAsync(CancellationToken cancellationToken) =>
        session.Flows.AllAsync(cancellationToken);

    /// <summary>按流程名与可选实现选择流程模板。</summary>
    public async Task<ErrorOr<FlowTemplateView>> ResolveFlowAsync(
        string flowName,
        string? implementation,
        string ruleName,
        CancellationToken cancellationToken)
    {
        ErrorOr<IReadOnlyList<FlowTemplateView>> flows = await FlowsAsync(cancellationToken)
            .ConfigureAwait(false);
        if (flows.IsError)
        {
            return flows.ErrorsOrEmptyList;
        }

        List<FlowTemplateView> byName =
            [.. flows.Value.Where(flow => string.Equals(flow.Name, flowName, StringComparison.Ordinal))];
        if (!string.IsNullOrWhiteSpace(implementation))
        {
            FlowTemplateView? matched = byName.FirstOrDefault(flow =>
                string.Equals(flow.Implementation.Value, implementation, StringComparison.Ordinal));
            return matched is null ? [GatewayErrors.FlowNotFound(flowName)] : matched;
        }

        return byName.Count switch
        {
            0 => [GatewayErrors.FlowNotFound(flowName)],
            1 => byName[0],
            _ => [GatewayErrors.ConfigInvalid(
                $"流程 {flowName} 有多个实现，请在规则 {ruleName} 中指定 Implementation。")],
        };
    }

    /// <summary>按流程模板与开始输入提交任务。</summary>
    public async Task<ErrorOr<string>> SubmitAsync(
        FlowTemplateView flow,
        IReadOnlyDictionary<string, string> inputs,
        CancellationToken cancellationToken)
    {
        StartInputs values = new(
            [.. inputs.Select(pair => new StartInput(new PortName(pair.Key), pair.Value))]);
        ErrorOr<TaskSnapshot> submitted = await session.Actions.SubmitAsync(flow, values, cancellationToken)
            .ConfigureAwait(false);
        return submitted.IsError ? submitted.ErrorsOrEmptyList : submitted.Value.Id.Value;
    }
}
