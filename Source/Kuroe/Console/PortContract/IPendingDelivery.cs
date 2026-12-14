using ErrorOr;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Console.PortContract;

/// <summary>等待型节点的交付端口：只表达两种交付，回答某个待输入节点与一次批准全部待批准节点。
/// 返回空集合即交付成立，否则带回交付错误；界面容器只经它交付，交付语义与领域规则都不在这一层。</summary>
internal interface IPendingDelivery
{
    /// <summary>回答一个待输入节点，回答内容原样交出。</summary>
    /// <param name="task">任务号。</param>
    /// <param name="nodePath">被回答的节点路径。</param>
    /// <param name="answer">回答内容，原样交出。</param>
    IReadOnlyList<Error> Answer(TaskId task, string nodePath, string answer);

    /// <summary>一次批准全部待批准节点，不点名任何节点。</summary>
    /// <param name="task">任务号。</param>
    IReadOnlyList<Error> Approve(TaskId task);
}