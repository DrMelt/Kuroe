namespace Kuroe.ConsoleTui.Presentation;

/// <summary>页面名与菜单名的唯一来源：导航标题、可选页面与诊断指引都取这里的文案。</summary>
internal static class PageNames
{
    /// <summary>主菜单页。</summary>
    public const string Root = "主菜单";

    /// <summary>助手页。</summary>
    public const string Assistant = "Kuroe 助手";

    /// <summary>任务页。</summary>
    public const string Tasks = "任务";

    /// <summary>流程页。</summary>
    public const string Flows = "流程";

    /// <summary>工具页。</summary>
    public const string Tools = "工具";

    /// <summary>模型与提供商页。</summary>
    public const string Catalog = "模型与提供商";

    /// <summary>设置页。</summary>
    public const string Settings = "设置";

    /// <summary>退出项。</summary>
    public const string Exit = "退出程序";

    /// <summary>刷新项。</summary>
    public const string Refresh = "刷新";

    /// <summary>返回项。</summary>
    public const string Back = "← 返回上一级";

    /// <summary>菜单的选择标题。</summary>
    public const string Select = "选择操作";

    /// <summary>页面内容尚未接入时的提示。</summary>
    public const string Missing = "页面内容在后续拆分项接入。";
}