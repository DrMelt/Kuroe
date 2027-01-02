using Kuroe.Application.Model;
using ErrorOr;

namespace Kuroe.Application.Contract;

/// <summary>内置助手会话的代码接口。</summary>
public interface IAssistantSessions
{
    /// <summary>当前会话视图，没有当前会话时为空。</summary>
    SessionView? Active { get; }

    /// <summary>全部会话，按最近活动排序。</summary>
    IReadOnlyList<SessionView> All();

    /// <summary>可切换的模式，按声明顺序。</summary>
    IReadOnlyList<SessionModeView> Modes { get; }

    /// <summary>按当前全局配置新建会话。</summary>
    ErrorOr<SessionView> Create();

    /// <summary>选择当前会话。</summary>
    ErrorOr<Success> SwitchSession(TaskId id);

    /// <summary>切换指定会话的模式，并把工具清单重置为该模式的默认白名单，下一轮生效。</summary>
    ErrorOr<Success> ChangeMode(TaskId id, string modeKey);

    /// <summary>修改指定会话的工具清单，下一轮生效；非法路径返回错误。</summary>
    ErrorOr<Success> ChangeTools(TaskId id, string tools);

    /// <summary>改会话标题。</summary>
    ErrorOr<Success> Rename(TaskId id, string title);

    /// <summary>异步读取会话历史。</summary>
    Task<ErrorOr<DialogueHistoryView>> HistoryAsync(TaskId id);

    /// <summary>向会话发送一轮输入，立即返回；轮次在后台继续，结束经通知通道给出。</summary>
    Task<ErrorOr<Success>> Send(TaskId id, string input);

    /// <summary>异步删除会话。</summary>
    Task<ErrorOr<Success>> DeleteAsync(TaskId id);

    /// <summary>会话流式更新。可能在后台线程触发。</summary>
    event Action<DialogueStreamUpdate>? StreamChanged;
}
