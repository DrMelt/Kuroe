using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.State;

namespace Kuroe.Kernel.Presentation.Contract;

/// <summary>展示侧把执行数据交给本执行器的格式定义方读取：核对快照上的执行器身份，再由执行器项目从数据取出自己的载荷并解码。
/// 身份不符与格式定义方报出的不可读都按格式错误报出，不给出空的解码结果。</summary>
public static class ExecutionReportPayload
{
    /// <summary>核对执行器身份后，把快照的执行数据交给执行器项目的读取实现取出并解码本格式的载荷。</summary>
    /// <param name="snapshot">执行快照，执行数据取自其中。</param>
    /// <param name="executor">读取方负责的执行器身份。</param>
    /// <param name="read">拥有该格式的执行器项目提供的读取与解码。</param>
    public static ErrorOr<TPayload> ReadPayload<TPayload>(
        ExecutionSnapshot snapshot,
        ExecutorIdentity executor,
        Func<ExecutionData, TPayload> read)
    {
        ArgumentNullException.ThrowIfNull(read);

        if (snapshot.Request.Executor != executor)
        {
            return NotReadable(executor, $"快照的执行器 {snapshot.Request.Executor} 与 {executor} 不一致。");
        }

        try
        {
            return read(snapshot.Data);
        }
        catch (FormatException exception)
        {
            return NotReadable(executor, exception.Message);
        }
    }

    private static Error NotReadable(ExecutorIdentity executor, string reason) =>
        Error.Failure(PresentationErrorCodes.Report, $"执行器 {executor} 的表现段无法给出：{reason}");
}
