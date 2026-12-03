using ErrorOr;
using Kuroe.ConsoleTui.Ports;
using Kuroe.Host.Composition.Pending;
using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.ConsoleTui;

/// <summary>交付端口的实现：两种交付都委托宿主既有的等待服务，回答走回答、批准不点名任何节点并一次放行全部待批准节点。
/// 只在会话装配处接线，界面容器只经端口使用。</summary>
/// <param name="pendings">宿主的等待型节点功能。</param>
internal sealed class TuiPendingDelivery(PendingService pendings) : IPendingDelivery
{
    /// <inheritdoc/>
    public IReadOnlyList<Error> Answer(TaskId task, string nodePath, string answer) =>
        Errors(pendings.Answer(task, nodePath, answer));

    /// <inheritdoc/>
    public IReadOnlyList<Error> Approve(TaskId task) => Errors(pendings.Approve(task));

    /// <summary>把交付结果折成错误集合，成立时为空。</summary>
    private static IReadOnlyList<Error> Errors(ErrorOr<Success> result) =>
        result.IsError ? result.ErrorsOrEmptyList : [];
}