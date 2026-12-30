using ErrorOr;

using Kuroe.EventGateway.Hosting;
using Kuroe.EventGateway.Inbox;
namespace Kuroe.EventGateway.Processing;

/// <summary>后台工作器：扫描待处理回执并逐条处理，收到新事件信号时立即唤醒，停止时收口。</summary>
internal sealed class EventWorker(
    EventInbox inbox,
    EventProcessor processor,
    TimeSpan interval,
    ILogger logger) : IDisposable
{
    private CancellationTokenSource? _cancellation;
    private Task? _loop;
    private TaskCompletionSource _signal = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>启动后台循环；已有循环时直接返回。</summary>
    public void Start()
    {
        if (_loop is not null)
        {
            return;
        }

        _cancellation = new CancellationTokenSource();
        _loop = Task.Run(() => RunAsync(_cancellation.Token));
    }

    /// <summary>停止后台循环并等待当前一轮处理结束。</summary>
    public async Task StopAsync()
    {
        if (_cancellation is null || _loop is null)
        {
            return;
        }

        await _cancellation.CancelAsync().ConfigureAwait(false);
        await _loop.ConfigureAwait(false);
        _cancellation.Dispose();
        _cancellation = null;
        _loop = null;
    }

    /// <summary>通知有新事件写入收件箱，唤醒等待中的循环。</summary>
    public void Signal()
    {
        TaskCompletionSource signal = Interlocked.Exchange(
            ref _signal,
            new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));
        signal.TrySetResult();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _cancellation?.Dispose();
        _cancellation = null;
    }

    /// <summary>处理当前全部待处理回执，供入口启动与测试直接驱动确定性处理。</summary>
    public async Task DrainOnceAsync(CancellationToken cancellationToken = default)
    {
        ErrorOr<IReadOnlyList<EventReceipt>> pending = inbox.Pending();
        if (pending.IsError)
        {
            GatewayLog.InboxReadFailed(logger, pending.ErrorsOrEmptyList[0].Description);

            return;
        }

        foreach (EventReceipt receipt in pending.Value)
        {
            ErrorOr<Success> processed = await processor.ProcessAsync(receipt, cancellationToken).ConfigureAwait(false);
            if (processed.IsError)
            {
                GatewayLog.ProcessedFailed(
                    logger,
                    receipt.Source,
                    receipt.DeliveryId,
                    processed.ErrorsOrEmptyList[0].Description);
            }
        }
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await DrainOnceAsync(cancellationToken).ConfigureAwait(false);
                TaskCompletionSource signal = Volatile.Read(ref _signal);
                _ = await Task.WhenAny(signal.Task, Task.Delay(interval, cancellationToken)).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                GatewayLog.LoopFailed(logger, ex);
            }
        }
    }
}
