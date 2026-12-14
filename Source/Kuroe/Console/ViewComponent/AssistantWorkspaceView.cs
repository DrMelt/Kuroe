using System.Collections.ObjectModel;
using Terminal.Gui.App;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;
using Kuroe.Console.Navigation;
using Kuroe.Console.PortContract;
using Kuroe.Console.Presentation;

namespace Kuroe.Console.ViewComponent;

/// <summary>助手页的工作区：左侧会话栏与页面操作，右侧会话信息、消息流与输入栏。
/// 会话项和操作项的动作交给页面控制器，输入提交交给输入事件，渲染不调用端口。</summary>
internal sealed class AssistantWorkspaceView : View
{
    private readonly FrameView _sessionsFrame;
    private readonly ListView _sessions;
    private readonly FrameView _operationsFrame;
    private readonly ListView _operations;
    private readonly FrameView _mainFrame;
    private readonly ToneLinesView _header;
    private readonly ChatTranscriptView _transcript;
    private readonly FrameView _composerFrame;
    private readonly ChatInputView _composer;
    private readonly ToneLinesView _hint;
    private readonly ChatSendView _send;
    private IReadOnlyList<PageEntry> _entries = [];
    private IReadOnlyList<PageMenuItem> _menu = [];
    private string _shownKey = string.Empty;
    private AssistantPageViewModel? _viewModel;

    public AssistantWorkspaceView(IApplication? application = null)
    {
        _sessions = new ListView
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill(),
            Height = Dim.Fill(),
        };
        _sessions.ViewportSettings |= ViewportSettingsFlags.HasVerticalScrollBar;
        _sessions.Accepted += (_, _) => ActivateEntry();
        _sessionsFrame = new FrameView
        {
            Title = PageLabels.SessionSection,
            X = 0,
            Y = 0,
            Width = PageLabels.ChatSidebarWidth,
            Height = Dim.Fill(),
        };
        _sessionsFrame.Add(_sessions);

        _operations = new ListView
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill(),
            Height = Dim.Fill(),
        };
        _operations.ViewportSettings |= ViewportSettingsFlags.HasVerticalScrollBar;
        _operations.Accepted += (_, _) => ActivateMenu();
        _operationsFrame = new FrameView
        {
            Title = PageLabels.OperationSection,
            X = 0,
            Width = PageLabels.ChatSidebarWidth,
            Height = PageLabels.ChatOperationRows(0),
        };
        _operationsFrame.Add(_operations);

        _header = new ToneLinesView
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill(),
            Height = 1,
        };
        _transcript = new ChatTranscriptView(application)
        {
            X = 0,
            Y = 1,
            Width = Dim.Fill(),
            Height = Dim.Fill(PageLabels.ChatComposerRows),
        };
        _composer = new ChatInputView
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill(),
            Height = Dim.Fill(1),
        };
        _composer.Submitted += text => Submitted?.Invoke(text);
        _hint = new ToneLinesView
        {
            X = 0,
            Y = Pos.AnchorEnd(1),
            Width = Dim.Fill(PageLabels.ChatSendWidth),
            Height = 1,
        };
        _send = new ChatSendView
        {
            X = Pos.AnchorEnd(PageLabels.ChatSendWidth),
            Y = Pos.AnchorEnd(1),
        };
        _send.Pressed += () => _composer.Submit();
        _composerFrame = new FrameView
        {
            X = 0,
            Y = Pos.AnchorEnd(PageLabels.ChatComposerRows),
            Width = Dim.Fill(),
            Height = PageLabels.ChatComposerRows,
        };
        _composerFrame.Add(_composer, _hint, _send);

        _mainFrame = new FrameView
        {
            X = PageLabels.ChatSidebarWidth,
            Y = 0,
            Width = Dim.Fill(),
            Height = Dim.Fill(),
        };
        _mainFrame.Add(_header, _transcript, _composerFrame);

        CanFocus = true;
        TabStop = TabBehavior.NoStop;
        Add(_sessionsFrame, _operationsFrame, _mainFrame);
    }

    /// <summary>会话项或新建会话项被请求，界面据此交给页面控制器。</summary>
    public event Action<PageRowAction>? ActionInvoked;

    /// <summary>左栏操作项被请求，界面据此交给页面控制器。</summary>
    public event Action<PageMenuItem>? CommandInvoked;

    /// <summary>输入栏提交了一条消息，界面据此交给页面控制器。</summary>
    public event Action<string>? Submitted;

    /// <summary>换一组会话、消息与操作并重绘，同一会话保留输入中的草稿。</summary>
    /// <param name="chat">对话工作区。</param>
    /// <param name="menu">左栏底部的页面操作。</param>
    public void Show(PageChat chat, IReadOnlyList<PageMenuItem> menu)
    {
        bool sameConversation = string.Equals(_shownKey, chat.Key, StringComparison.Ordinal);
        _shownKey = chat.Key;

        _header.Show(chat.Header);
        _header.Height = Math.Max(1, chat.Header.Count);
        _transcript.Y = Pos.Bottom(_header);
        if (!ReferenceEquals(_viewModel, chat.ViewModel) || !sameConversation)
        {
            DetachViewModel();
            _viewModel = chat.ViewModel;
            AttachViewModel();
            _transcript.Show(chat.Messages);
        }

        _mainFrame.Title = chat.Title;

        _composerFrame.Title = chat.Composer.Title;
        _composer.ReadOnly = false;
        _composer.CanFocus = true;
        _composer.CanSubmit = chat.Composer.Enabled;
        _send.Enabled = true;
        _hint.Show(
        [
            new PageLine(
                chat.Composer.Enabled ? chat.Composer.Hint : chat.Composer.DisabledHint,
                chat.Composer.Enabled ? Tone.Hint : Tone.Warning),
        ]);
        if (!sameConversation)
        {
            _composer.Text = string.Empty;
        }

        _entries = chat.Sessions;
        _sessions.SetSource(new ObservableCollection<string>([.. _entries.Select(entry => entry.Text)]));
        // 当前会话项由对话工作区给出的会话标识判定，与独立会话列表页共用同一批条目。
        int current = PageSelection.Restore(_entries, chat.Key, -1);
        if (current >= 0)
        {
            _sessions.SelectedItem = current;
        }

        _menu = menu;
        _operations.SetSource(new ObservableCollection<string>([.. menu.Select(item => item.Label)]));
        if (menu.Count > 0)
        {
            _operations.SelectedItem = 0;
        }

        int operationRows = PageLabels.ChatOperationRows(menu.Count);
        _operationsFrame.Height = operationRows;
        _operationsFrame.Y = Pos.AnchorEnd(operationRows);
        _sessionsFrame.Height = Dim.Fill(operationRows);
        SetNeedsDraw();
    }

    /// <summary>把焦点交给输入栏，输入栏不可用时交给会话栏。</summary>
    public void FocusPrimary()
    {
        if (_composer.CanFocus)
        {
            _composer.SetFocus();
        }
        else
        {
            _sessions.SetFocus();
        }
    }

    /// <summary>把焦点交给输入栏。</summary>
    public void FocusComposer() => FocusPrimary();

    /// <summary>结束当前流式消息。</summary>
    public void EndStream()
    {
        _viewModel?.EndStream();
        _transcript.EndStream();
    }

    /// <summary>清空输入栏。</summary>
    public void ClearComposer() => _composer.Text = string.Empty;

    private void AttachViewModel()
    {
        if (_viewModel is not { } viewModel)
        {
            return;
        }

        viewModel.StreamStarted += OnStreamStarted;
        viewModel.StreamAppended += OnStreamAppended;
        viewModel.StreamEnded += OnStreamEnded;
    }

    private void DetachViewModel()
    {
        if (_viewModel is not { } viewModel)
        {
            return;
        }

        viewModel.StreamStarted -= OnStreamStarted;
        viewModel.StreamAppended -= OnStreamAppended;
        viewModel.StreamEnded -= OnStreamEnded;
    }

    private void OnStreamStarted(ChatMessage message) => _transcript.BeginStream(message);

    private void OnStreamAppended(string delta) => _transcript.AppendStream(delta);

    private void OnStreamEnded() => _transcript.EndStream();

    private void ActivateEntry()
    {
        if (_sessions.SelectedItem is not { } index
            || index < 0
            || index >= _entries.Count
            || _entries[index].Action is not { } action)
        {
            return;
        }

        ActionInvoked?.Invoke(action);
    }

    private void ActivateMenu()
    {
        if (_operations.SelectedItem is not { } index || index < 0 || index >= _menu.Count)
        {
            return;
        }

        CommandInvoked?.Invoke(_menu[index]);
    }
}