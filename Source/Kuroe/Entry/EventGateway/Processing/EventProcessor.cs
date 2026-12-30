using ErrorOr;
using Kuroe.Application.Model;
using Kuroe.EventGateway.Configuration;
using Kuroe.EventGateway.Inbox;
using Kuroe.EventGateway.Webhook;
namespace Kuroe.EventGateway.Processing;

/// <summary>事件处理：按收件箱回执匹配规则、选择流程实现、提交任务并回写状态。</summary>
internal sealed class EventProcessor(
    GatewayConfig config,
    EventInbox inbox,
    GatewayClient client)
{
    /// <summary>处理一条待处理回执：匹配成功则提交任务，无匹配规则则记为忽略。</summary>
    public async Task<ErrorOr<Success>> ProcessAsync(EventReceipt receipt, CancellationToken cancellationToken)
    {
        SourceConfig? source = config.FindSource(receipt.Source);
        if (source is null)
        {
            return Inbox(receipt, "ignored", "没有配置来源。", null);
        }

        NormalizedEvent normalized = new(
            receipt.Source,
            receipt.DeliveryId,
            receipt.EventType,
            receipt.Action,
            receipt.Repository,
            receipt.ReceivedAt,
            receipt.RawPayload);
        TriggerRule? rule = RuleMatcher.Match(source, normalized);
        if (rule is null)
        {
            return Inbox(receipt, "ignored", "没有匹配的规则。", null);
        }

        ErrorOr<IReadOnlyDictionary<string, string>> inputs = RuleMatcher.Render(rule, normalized);
        if (inputs.IsError)
        {
            return Inbox(receipt, "failed", inputs.ErrorsOrEmptyList[0].Description, null);
        }

        ErrorOr<FlowTemplateView> flow = await client.ResolveFlowAsync(
            rule.Flow,
            rule.Implementation,
            rule.Name,
            cancellationToken).ConfigureAwait(false);
        if (flow.IsError)
        {
            return FailedOrRetry(receipt, flow.ErrorsOrEmptyList);
        }

        ErrorOr<string> submitted = await client.SubmitAsync(
            flow.Value,
            inputs.Value,
            cancellationToken).ConfigureAwait(false);
        if (submitted.IsError)
        {
            return FailedOrRetry(receipt, submitted.ErrorsOrEmptyList);
        }

        return Inbox(receipt, "processed", null, submitted.Value);
    }

    private ErrorOr<Success> FailedOrRetry(EventReceipt receipt, List<Error> errors)
    {
        if (errors.Any(error => error.Type is ErrorType.Failure or ErrorType.Unexpected))
        {
            return Inbox(receipt, "pending", $"等待重试：{errors[0].Description}", null);
        }

        return Inbox(receipt, "failed", errors[0].Description, null);
    }

    private ErrorOr<Success> Inbox(EventReceipt receipt, string status, string? detail, string? taskId) =>
        inbox.Update(receipt.Source, receipt.DeliveryId, status, detail, taskId);
}
