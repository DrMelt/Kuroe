using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Identity;

namespace Kuroe.Kernel.Execution.Contract.Runtime;

/// <summary>执行数据持有：由执行器按自己的格式写入与移除本次执行的载荷，初始没有数据。
/// 数据读取经锁保护，执行期间与收口后都可读。</summary>
/// <param name="executor">持有数据的执行器身份。</param>
public sealed class ExecutionDataSource(ExecutorIdentity executor) : IExecutionDataSource
{
    private readonly Lock _gate = new();
    private readonly ExecutorIdentity _executor = executor;
    private ExecutionData _data = ExecutionData.Empty;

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

    /// <summary>写入或替换一条执行数据载荷，内容不变时不通知。</summary>
    public void Put(ExecutionPayload payload) => Update(data => data.Put(payload));

    /// <summary>移除给定格式的执行数据载荷，没有该载荷时不通知。</summary>
    public void Remove(string format) => Update(data => data.Remove(format));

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
