using ErrorOr;

namespace Kuroe.ConsoleTui;

/// <summary>一次全屏终端的装配结果。告警逐条写出但不阻断；被拒时写出错误并退出，不进入界面也不释放未构建的会话。</summary>
internal abstract record TuiStartup
{
    /// <summary>装配完成，交给界面。</summary>
    internal sealed record Started(IReadOnlyList<Error> Warnings, ITuiSession Session) : TuiStartup;

    /// <summary>流程不可用或装配失败，后续步骤不再执行。</summary>
    internal sealed record Rejected(IReadOnlyList<Error> Warnings, IReadOnlyList<Error> Errors) : TuiStartup;
}