using Terminal.Gui.App;
using Terminal.Gui.Views;
using Kuroe.Console.ViewComponent;
using Kuroe.Presentation.Contract;

namespace Kuroe.Console;

/// <summary>启动选择页：未给出工作目录与远程地址时先让用户选择工作目录或连接服务器，取消即不启动。</summary>
internal static class TuiStartupSelector
{
    /// <summary>选择工作目录的选项文案。</summary>
    public const string WorkDirectoryChoice = "选择工作目录";

    /// <summary>连接服务器的选项文案。</summary>
    public const string ServerChoice = "连接服务器";

    /// <summary>选择页标题。</summary>
    public const string Title = "Kuroe：选择工作目录或连接服务器";

    /// <summary>选择工作目录的对话框标题。</summary>
    public const string WorkDirectoryTitle = "选择工作目录";

    /// <summary>连接服务器的输入标题。</summary>
    public const string ServerTitle = "连接服务器：输入服务端地址";

    /// <summary>地址不合法时的提示标题。</summary>
    public const string InvalidServerTitle = "地址不合法";

    /// <summary>提示框的确认按钮。</summary>
    public const string Confirm = "确定";

    /// <summary>显示启动选择页，返回选中的会话目标；取消或退出时为空。</summary>
    public static TuiSessionTarget? Choose()
    {
        TuiTheme.Apply(TuiPreferences.FromEnvironment().Theme);
        using IApplication application = Terminal.Gui.App.Application.Create().Init();
        TuiInteractionPort interaction = new(application);
        MenuChoice<string> picked = interaction.Choose(
            Title,
            [WorkDirectoryChoice, ServerChoice],
            choice => choice,
            cancel: string.Empty);
        if (picked.Canceled)
        {
            return null;
        }

        return string.Equals(picked.Value, WorkDirectoryChoice, StringComparison.Ordinal)
            ? ChooseDirectory(interaction)
            : ChooseServer(application, interaction);
    }

    /// <summary>用目录选择对话框选择工作目录，取消时为空。</summary>
    /// <param name="interaction">交互端口。</param>
    internal static TuiSessionTarget? ChooseDirectory(IInteractionPort interaction) =>
        interaction.AskOpenDirectory(WorkDirectoryTitle) is { } directory
            ? new TuiSessionTarget.LocalWorkspace(directory)
            : null;

    /// <summary>读入并校验服务端地址，直到合法或取消；取消时为空。</summary>
    /// <param name="application">界面应用实例，用于给出地址不合法提示。</param>
    /// <param name="interaction">交互端口。</param>
    internal static TuiSessionTarget? ChooseServer(IApplication application, IInteractionPort interaction) =>
        ChooseServer(
            interaction,
            address => MessageBox.Query(
                application,
                InvalidServerTitle,
                TuiRemoteAddress.InvalidDescription(address),
                Confirm));

    /// <summary>读入并校验服务端地址，地址不合法时交给提示回调后继续读入；取消时为空。</summary>
    /// <param name="interaction">交互端口。</param>
    /// <param name="reportInvalid">地址不合法时的提示出口。</param>
    internal static TuiSessionTarget? ChooseServer(IInteractionPort interaction, Action<string> reportInvalid)
    {
        while (true)
        {
            string? address = interaction.Ask(ServerTitle);
            if (address is null)
            {
                return null;
            }

            if (TuiRemoteAddress.Parse(address) is not null)
            {
                return new TuiSessionTarget.Server(address);
            }

            reportInvalid(address);
        }
    }
}
