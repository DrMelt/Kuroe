using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Identity;

namespace Kuroe.Kernel.Execution.Contract.Runtime;

/// <summary>执行数据持有：由执行器维护本次执行的自定义数据、恢复数据与报告，初始只带未记录报告。
/// 数据读取经锁保护，执行期间与收口后都可读。</summary>
/// <param name="executor">持有数据的执行器身份。</param>
public sealed class ExecutionDataSource(ExecutorIdentity executor) : IExecutionDataSource
{
    private readonly Lock _gate = new();
    private readonly ExecutorIdentity _executor = executor;
    private ExecutionData _data = ExecutionData.Initial;

    /// <inheritdoc/>
    public ExecutorIdentity Executor => _executor;

    /// <inheritdoc/>
    public ExecutionData Data
    {
        get
        {
            lock (_gate)
            {
                return _data;
            }
        }
    }

    /// <inheritdoc/>
    public event Action? DataChanged;

    /// <summary>发布当前报告，内容不变时不通知。</summary>
    public void PublishReport(ExecutionPayload report) => Update(data => data with { Report = report });

    /// <summary>记下当前的执行器自定义数据，没有时传空。</summary>
    public void SetCustom(ExecutionPayload? custom) => Update(data => data with { Custom = custom });

    /// <summary>记下当前的恢复数据，没有时传空。</summary>
    public void SetRestore(ExecutionPayload? restore) => Update(data => data with { Restore = restore });

    /// <summary>整体替换当前执行数据，内容不变时不通知。</summary>
    public void Set(ExecutionData data) => Update(_ => data);

    private void Update(Func<ExecutionData, ExecutionData> change)
    {
        bool changed;
        lock (_gate)
        {
            ExecutionData next = change(_data);
            changed = !Equals(next, _data);
            if (changed)
            {
                _data = next;
            }
        }

        if (changed)
        {
            DataChanged?.Invoke();
        }
    }
}
