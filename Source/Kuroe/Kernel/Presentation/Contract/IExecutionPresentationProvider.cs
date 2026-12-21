using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.State;

namespace Kuroe.Kernel.Presentation.Contract;

/// <summary>执行表现的提供者：一种执行器身份对应一个提供者，把执行快照解码为表现段。
/// 解码失败返回错误，由调用方报出，不静默退回空表现。</summary>
public interface IExecutionPresentationProvider
{
    /// <summary>本提供者负责的执行器身份，全目录内唯一。</summary>
    ExecutorIdentity Executor { get; }

    /// <summary>把一次执行快照解码为表现段，报告不可解码时返回错误。</summary>
    ErrorOr<FlowPresentationSection> Section(ExecutionSnapshot snapshot);

    /// <summary>把一次执行快照解码为简短摘要，没有摘要时为空。用于命令行等只需概要输出的入口。</summary>
    ErrorOr<FlowPresentationSection?> Summary(ExecutionSnapshot snapshot);
}