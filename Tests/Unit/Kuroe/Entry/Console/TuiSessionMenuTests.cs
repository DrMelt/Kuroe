using Kuroe.Presentation.Contract;
using Kuroe.Transport.Client.Contract;
using Xunit;

namespace Kuroe.Console.Tests;

/// <summary>本地会话管理菜单：列出一项会话并在选中后选择切换或关闭，关闭需再次确认，取消返回空。</summary>
public sealed class TuiSessionMenuTests
{
    [Fact(DisplayName = "选中会话与切换操作返回切换请求")]
    public void SwitchingASessionReturnsASwitchAction()
    {
        SessionsStub sessions = new(
            new TuiSessionInfo("第一个目录", ClientConnectionState.Serverless, true),
            new TuiSessionInfo("第二个目录", ClientConnectionState.Serverless, false));
        InteractionStub interaction = new(picked: [1, 0]);

        TuiSessionMenuAction? action = TuiSessionMenu.Choose(sessions, interaction);

        TuiSessionMenuAction.Switch switched = Assert.IsType<TuiSessionMenuAction.Switch>(action);
        Assert.Equal("第二个目录", switched.WorkingDirectory);
        Assert.Equal([TuiSessionMenu.Title, TuiSessionMenu.ActionTitle], interaction.Asked);
    }

    [Fact(DisplayName = "关闭会话需确认，确认后返回关闭请求并标记是否当前会话")]
    public void ClosingASessionRequiresConfirmation()
    {
        SessionsStub sessions = new(
            new TuiSessionInfo("第一个目录", ClientConnectionState.Serverless, true));
        InteractionStub accepted = new(picked: [0, 1], confirmations: [true]);
        InteractionStub declined = new(picked: [0, 1], confirmations: [false]);

        TuiSessionMenuAction? closed = TuiSessionMenu.Choose(sessions, accepted);
        TuiSessionMenuAction? canceled = TuiSessionMenu.Choose(sessions, declined);

        TuiSessionMenuAction.Close close = Assert.IsType<TuiSessionMenuAction.Close>(closed);
        Assert.Equal("第一个目录", close.WorkingDirectory);
        Assert.True(close.Current);
        Assert.Null(canceled);
        Assert.Contains(TuiSessionMenu.ConfirmCloseTitle, accepted.Asked);
    }

    [Fact(DisplayName = "取消选择或没有本地会话时返回空")]
    public void CancelingOrAnEmptyListReturnsNothing()
    {
        InteractionStub canceled = new();
        InteractionStub noChoice = new(picked: [0]);

        Assert.Null(TuiSessionMenu.Choose(
            new SessionsStub(new TuiSessionInfo("目录", ClientConnectionState.Serverless, true)),
            canceled));
        Assert.Null(TuiSessionMenu.Choose(new SessionsStub(), noChoice));
    }

    [Fact(DisplayName = "会话展示文案标出当前会话、工作目录与服务器状态")]
    public void LabelsShowCurrentMarkerAndServerStatus()
    {
        Assert.Equal(
            "● 工作目录 · 服务器：无",
            TuiSessionMenu.Label(new TuiSessionInfo("工作目录", ClientConnectionState.Serverless, true)));
        Assert.Equal(
            "  远端目录 · 服务器：已连接",
            TuiSessionMenu.Label(new TuiSessionInfo("远端目录", ClientConnectionState.Connected, false)));
    }

    /// <summary>会话管理端口替身：按用例给出的本地会话列表返回。</summary>
    private sealed class SessionsStub(params TuiSessionInfo[] sessions) : ITuiSessionManagement
    {
        public IReadOnlyList<TuiSessionInfo> LocalSessions { get; } = sessions;

        public Task<bool> CloseLocalAsync(string workingDirectory) => Task.FromResult(false);
    }

    /// <summary>交互端口替身：按序列给出点中项与确认结果，记录问过的文案。</summary>
    private sealed class InteractionStub(int[]? picked = null, bool[]? confirmations = null) : IInteractionPort
    {
        private readonly Queue<int> _picked = new(picked ?? []);

        private readonly Queue<bool> _confirmations = new(confirmations ?? []);

        public List<string> Asked { get; } = [];

        public string? Ask(string label) => null;

        public string? AskOptional(string label) => null;

        public string? AskSecret(string label) => null;

        public string? AskMultiline(string label, string? initial = null) => null;

        public IReadOnlyList<string>? AskFields(string title, IReadOnlyList<FormField> fields) => null;

        public IReadOnlyList<string>? AskChecked(string title, string hint, CheckTree tree) => null;

        public string? AskOpenFile(string title) => null;

        public string? AskSaveFile(string title) => null;

        public string? AskOpenDirectory(string title) => null;

        public MenuChoice<T> Choose<T>(string title, IReadOnlyList<T> choices, Func<T, string> label, T cancel)
            where T : notnull
        {
            Asked.Add(title);
            if (!_picked.TryDequeue(out int index))
            {
                return new MenuChoice<T>(cancel, Canceled: true);
            }

            return new MenuChoice<T>(choices[index], Canceled: false);
        }

        public bool Confirm(string title, string confirmLabel, string keepLabel)
        {
            Asked.Add(title);

            return _confirmations.TryDequeue(out bool accepted) && accepted;
        }
    }
}
