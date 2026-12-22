using ErrorOr;
using Kuroe.Kernel.TaskModel.Persistence.FileSystem.Contract;
using Kuroe.Kernel.TaskModel.Persistence.Saving.Contract;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Kernel.TaskModel.Persistence.Saving;

/// <summary>存档写盘协调：记录变化先合并，延迟写盘，后台逐任务捕获并写入，刷新时等待全部或指定任务落盘。</summary>
public sealed class TaskRecordCoordinator : ITaskRecordCoordinator, IDisposable
{
    private static readonly TimeSpan DefaultDelay = TimeSpan.FromSeconds(1);

    private readonly Lock _gate = new();
    private readonly SemaphoreSlim _write = new(1, 1);
    private readonly HashSet<TaskId> _dirty = [];
    private readonly HashSet<TaskId> _removed = [];
    private readonly ITaskRecordSource _source;
    private readonly ITaskRecordStore _store;
    private readonly TimeSpan _delay;
    private readonly Timer _timer;
    private bool _running;
    private bool _disposed;

    /// <summary>按捕获源与存储建立协调器，任务状态变化在此接上存档写盘。</summary>
    /// <param name="source">存档捕获源。</param>
    /// <param name="store">存档存储。</param>
    /// <param name="delay">合并延迟，未给出时为一秒。</param>
    public TaskRecordCoordinator(
        ITaskRecordSource source,
        ITaskRecordStore store,
        TimeSpan? delay = null)
    {
        _source = source;
        _store = store;
        _delay = delay ?? DefaultDelay;
        _timer = new Timer(OnTimer, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        source.Changed += MarkDirty;
    }

    /// <inheritdoc/>
    public void MarkDirty(TaskId id)
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _dirty.Add(id);
            if (!_running)
            {
                _timer.Change(_delay, Timeout.InfiniteTimeSpan);
            }
        }
    }

    /// <inheritdoc/>
    public async Task FlushAsync()
    {
        if (_disposed)
        {
            return;
        }

        await _write.WaitAsync().ConfigureAwait(false);
        try
        {
            StopSchedule();
            Drain();
        }
        catch
        {
            Halt();
            throw;
        }
        finally
        {
            _write.Release();
            ResumeSchedule();
        }
    }

    /// <inheritdoc/>
    public async Task FlushAsync(TaskId id)
    {
        if (_disposed)
        {
            return;
        }

        MarkDirty(id);

        await _write.WaitAsync().ConfigureAwait(false);
        try
        {
            StopSchedule();
            bool pending;
            lock (_gate)
            {
                pending = _dirty.Remove(id);
            }

            if (pending && !Write(id))
            {
                throw new InvalidOperationException($"任务 {id} 的存档写入失败。");
            }
        }
        catch
        {
            Halt();
            throw;
        }
        finally
        {
            _write.Release();
            ResumeSchedule();
        }
    }

    /// <inheritdoc/>
    public ErrorOr<Success> Remove(TaskId id)
    {
        _write.Wait();
        try
        {
            lock (_gate)
            {
                _dirty.Remove(id);
                _removed.Add(id);
            }

            return _store.Delete(id);
        }
        finally
        {
            _write.Release();
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _dirty.Clear();
        }

        _timer.Dispose();
    }

    private void OnTimer(object? state)
    {
        lock (_gate)
        {
            if (_disposed || _running)
            {
                return;
            }
        }

        _ = FlushInBackgroundAsync();
    }

    /// <summary>写盘全部待写任务；写入期间的新变化留到下一轮。</summary>
    private void Drain()
    {
        while (true)
        {
            TaskId[] batch;
            lock (_gate)
            {
                _running = true;
                if (_dirty.Count == 0)
                {
                    _running = false;
                    return;
                }

                batch = [.. _dirty];
                _dirty.Clear();
            }

            foreach (TaskId id in batch)
            {
                if (IsRemoved(id))
                {
                    continue;
                }

                if (!Write(id))
                {
                    return;
                }
            }

            lock (_gate)
            {
                if (_dirty.Count == 0)
                {
                    _running = false;
                    return;
                }

                _running = false;
            }

            Schedule();
        }
    }

    /// <summary>写一个任务；写失败时保留待写标记并结束本轮，返回 false。</summary>
    private bool Write(TaskId id)
    {
        TaskRecordCaptureResult captured;
        try
        {
            captured = _source.Capture(id);
        }
        catch
        {
            Retry(id);
            throw;
        }

        if (!captured.Found)
        {
            return true;
        }

        if (captured.Record.IsError)
        {
            Retry(id);
            Halt();
            return false;
        }

        ErrorOr<Success> written;
        try
        {
            written = _store.Write(captured.Record.Value);
        }
        catch
        {
            Retry(id);
            throw;
        }

        if (written.IsError)
        {
            Retry(id);
            Halt();
            return false;
        }

        return true;
    }

    private async Task FlushInBackgroundAsync()
    {
        try
        {
            await FlushAsync().ConfigureAwait(false);
        }
        catch (Exception)
        {
            Halt();
        }
    }

    private void StopSchedule()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        }
    }

    private void ResumeSchedule()
    {
        lock (_gate)
        {
            if (_disposed || _running || _dirty.Count == 0)
            {
                return;
            }

            _timer.Change(_delay, Timeout.InfiniteTimeSpan);
        }
    }

    private void Schedule()
    {
        lock (_gate)
        {
            if (_disposed || _running || _dirty.Count == 0)
            {
                return;
            }

            _timer.Change(_delay, Timeout.InfiniteTimeSpan);
        }
    }

    private void Halt()
    {
        lock (_gate)
        {
            _running = false;
        }
    }

    private bool IsRemoved(TaskId id)
    {
        lock (_gate)
        {
            return _removed.Contains(id);
        }
    }

    /// <summary>写盘失败时保留待写标记，等待下一次变化或刷新重试。</summary>
    private void Retry(TaskId id)
    {
        lock (_gate)
        {
            if (!_removed.Contains(id))
            {
                _dirty.Add(id);
            }
        }
    }
}
