using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Identity;

namespace Kuroe.Kernel.Execution.Contract.Runtime;

/// <summary>执行器给出本次执行的完整执行数据，数据包含哪些格式由执行实现决定。
/// 来源的执行器身份必须与执行请求一致。</summary>
public interface IExecutionDataSource
{
    /// <summary>数据来源的执行器身份。</summary>
    ExecutorIdentity Executor { get; }

    /// <summary>本次执行当前的执行数据，任何时刻都可读。</summary>
    ExecutionData Data { get; }

    /// <summary>执行数据更新后触发。</summary>
    event Action? DataChanged;
}
