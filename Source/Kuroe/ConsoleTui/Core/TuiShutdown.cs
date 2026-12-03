namespace Kuroe.ConsoleTui;

/// <summary>收口：任务关停、对话关闭、容器释放三步按固定顺序执行，前一步失败不跳过后续步骤。</summary>
/// <param name="stopTasks">任务关停，其中写存档并保存未完成任务。</param>
/// <param name="closeDialogue">对话关闭，写出会话存档并释放租约。</param>
/// <param name="disposeContainer">容器释放。</param>
internal sealed class TuiShutdown(
    Func<Task> stopTasks,
    Func<Task> closeDialogue,
    Func<ValueTask> disposeContainer) : IAsyncDisposable
{
    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        try
        {
            await stopTasks().ConfigureAwait(false);
        }
        finally
        {
            try
            {
                await closeDialogue().ConfigureAwait(false);
            }
            finally
            {
                await disposeContainer().ConfigureAwait(false);
            }
        }
    }
}