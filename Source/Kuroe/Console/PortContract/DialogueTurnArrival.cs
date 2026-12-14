using ErrorOr;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Console.PortContract;

/// <summary>内置助手一轮后台对话结束的到达事件内容：会话标识与失败原因，失败原因为空即本轮成功。
/// 这个类型只承载到达事件，文案由展示层的助手文案表给出。</summary>
/// <param name="Session">会话标识。</param>
/// <param name="Errors">本轮失败原因，成功时为空。</param>
internal sealed record DialogueTurnArrival(TaskId Session, IReadOnlyList<Error> Errors)
{
    /// <summary>本轮是否成功。</summary>
    public bool Succeeded => Errors.Count == 0;
}