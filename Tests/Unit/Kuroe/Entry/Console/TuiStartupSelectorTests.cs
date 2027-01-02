using ErrorOr;
using Kuroe.Presentation.Contract;
using Xunit;

namespace Kuroe.Console.Tests;

/// <summary>启动选择与远程地址校验：选择目录得到本地工作目录目标，连接服务器只接受 http 或 https 的绝对地址，
/// 不合法地址提示后继续读入，取消一律返回空。</summary>
public sealed class TuiStartupSelectorTests
{
    [Fact(DisplayName = "选择目录得到本地工作目录目标，取消返回空")]
    public void ChoosingADirectoryReturnsALocalWorkspaceTarget()
    {
        InteractionStub picked = new();
        picked.Directories.Enqueue(@"C:\工作");
        InteractionStub canceled = new();

        TuiSessionTarget? target = TuiStartupSelector.ChooseDirectory(picked);
        TuiSessionTarget? none = TuiStartupSelector.ChooseDirectory(canceled);

        TuiSessionTarget.LocalWorkspace workspace = Assert.IsType<TuiSessionTarget.LocalWorkspace>(target);
        Assert.Equal(@"C:\工作", workspace.WorkDirectory);
        Assert.Null(none);
        Assert.Equal([TuiStartupSelector.WorkDirectoryTitle], picked.DirectoryTitles);
    }

    [Fact(DisplayName = "连接服务器读入地址，非法地址提示后继续读入，取消返回空")]
    public void ChoosingAServerValidatesTheAddressUntilAcceptedOrCanceled()
    {
        InteractionStub accepted = new();
        accepted.Answers.Enqueue("不是地址");
        accepted.Answers.Enqueue("http://127.0.0.1:9680");
        List<string> reported = [];
        InteractionStub canceled = new();
        canceled.Answers.Enqueue("不是地址");
        List<string> canceledReports = [];

        TuiSessionTarget? target = TuiStartupSelector.ChooseServer(accepted, reported.Add);
        TuiSessionTarget? none = TuiStartupSelector.ChooseServer(canceled, canceledReports.Add);

        TuiSessionTarget.Server server = Assert.IsType<TuiSessionTarget.Server>(target);
        Assert.Equal("http://127.0.0.1:9680", server.RemoteUrl);
        Assert.Equal(["不是地址"], reported);
        Assert.Equal([TuiStartupSelector.ServerTitle, TuiStartupSelector.ServerTitle], accepted.Asked);
        Assert.Null(none);
        Assert.Equal(["不是地址"], canceledReports);
    }

    [Theory(DisplayName = "远程地址只接受 http 或 https 的绝对地址")]
    [InlineData("http://127.0.0.1:9680", true)]
    [InlineData("https://example.test/kuroe", true)]
    [InlineData("ftp://example.test", false)]
    [InlineData("file:///tmp/kuroe", false)]
    [InlineData("不合法地址", false)]
    [InlineData("http://", false)]
    public void RemoteAddressRequiresHttpOrHttpsAbsoluteUri(string address, bool valid)
    {
        Assert.Equal(valid, TuiRemoteAddress.Parse(address) is not null);
    }

    [Fact(DisplayName = "不合法远程地址给出远程地址错误码")]
    public void InvalidRemoteAddressCarriesTheInvalidRemoteCode()
    {
        Error error = TuiRemoteAddress.InvalidError("不合法地址");

        Assert.Equal(TuiErrorCodes.InvalidRemote, error.Code);
        Assert.Contains(TuiRemoteAddress.Requirement, error.Description, StringComparison.Ordinal);
    }

    /// <summary>交互端口替身：按队列给出目录与单行回答，其余读入不使用。</summary>
    private sealed class InteractionStub : IInteractionPort
    {
        public Queue<string> Answers { get; } = new();

        public Queue<string> Directories { get; } = new();

        public List<string> Asked { get; } = [];

        public List<string> DirectoryTitles { get; } = [];

        public string? Ask(string label)
        {
            Asked.Add(label);

            return Answers.TryDequeue(out string? answer) ? answer : null;
        }

        public string? AskOptional(string label) => Ask(label);

        public string? AskSecret(string label) => Ask(label);

        public string? AskMultiline(string label, string? initial = null) => null;

        public IReadOnlyList<string>? AskFields(string title, IReadOnlyList<FormField> fields) => null;

        public IReadOnlyList<string>? AskChecked(string title, string hint, CheckTree tree) => null;

        public string? AskOpenFile(string title) => null;

        public string? AskSaveFile(string title) => null;

        public string? AskOpenDirectory(string title)
        {
            DirectoryTitles.Add(title);

            return Directories.TryDequeue(out string? path) ? path : null;
        }

        public MenuChoice<T> Choose<T>(string title, IReadOnlyList<T> choices, Func<T, string> label, T cancel)
            where T : notnull => new(cancel, Canceled: true);

        public bool Confirm(string title, string confirmLabel, string keepLabel) => false;
    }
}
