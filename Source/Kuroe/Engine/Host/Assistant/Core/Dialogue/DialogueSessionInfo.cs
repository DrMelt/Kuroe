using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Host.Assistant.Dialogue;

/// <summary>一个内置助手会话的只读摘要。模型与语言在会话建立时固定，模式与工具清单可按会话修改。</summary>
public sealed record DialogueSessionInfo(
    TaskId Id,
    string Title,
    string Model,
    string Language,
    DialogueMode Mode,
    IReadOnlyList<ToolPath> Tools,
    TaskState State,
    bool Busy,
    int Rounds,
    DateTimeOffset CreatedAt,
    DateTimeOffset LastActivityAt);