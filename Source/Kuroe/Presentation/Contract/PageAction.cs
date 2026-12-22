namespace Kuroe.Presentation.Contract;

/// <summary>菜单项触发的动作。容器只认这几种，不认业务域。</summary>
public enum PageAction
{
    /// <summary>进入下级页面。</summary>
    Open,

    /// <summary>重读并重绘当前页面。</summary>
    Refresh,

    /// <summary>执行页面给出的一条命令。</summary>
    Command,

    /// <summary>回到上级页面。</summary>
    Back,

    /// <summary>退出界面。</summary>
    Exit,
}
