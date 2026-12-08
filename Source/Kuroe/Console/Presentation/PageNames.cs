namespace Kuroe.Console.Presentation;

/// <summary>页面名与菜单名的唯一来源：导航标题、可选页面与诊断指引都取这里的文案。</summary>
internal static class PageNames
{
    /// <summary>主菜单页。</summary>
    public const string Root = "主菜单";

    /// <summary>助手页。</summary>
    public const string Assistant = "Kuroe 助手";

    /// <summary>任务页。</summary>
    public const string Tasks = "任务";

    /// <summary>提交任务页。</summary>
    public const string SubmitTask = "提交任务";

    /// <summary>流程页。</summary>
    public const string Flows = "流程";

    /// <summary>工具页。</summary>
    public const string Tools = "工具";

    /// <summary>模型与提供商页。</summary>
    public const string Catalog = "模型与提供商";

    /// <summary>添加提供商页。</summary>
    public const string AddProvider = "添加提供商";

    /// <summary>设置页。</summary>
    public const string Settings = "设置";

    /// <summary>会话列表页。</summary>
    public const string SessionList = "会话列表";

    /// <summary>节点树只读页。</summary>
    public const string NodeTree = "节点树";

    /// <summary>过程记录只读页。</summary>
    public const string Journal = "过程记录";

    /// <summary>退出项。</summary>
    public const string Exit = "退出程序";

    /// <summary>退出前的确认标题。</summary>
    public const string ConfirmExit = "退出程序？未完成的任务会保存为暂停";

    /// <summary>退出确认项。</summary>
    public const string ConfirmExitYes = "确认退出";

    /// <summary>退出保留现状项，即回到主菜单。</summary>
    public const string ConfirmExitNo = "返回主菜单";

    /// <summary>刷新项。</summary>
    public const string Refresh = "刷新";

    /// <summary>返回项。</summary>
    public const string Back = "← 返回上一级";

    /// <summary>菜单的选择标题。</summary>
    public const string Select = "选择操作";

    /// <summary>页面内容尚未接入时的提示。</summary>
    public const string Missing = "页面内容在后续拆分项接入。";
}