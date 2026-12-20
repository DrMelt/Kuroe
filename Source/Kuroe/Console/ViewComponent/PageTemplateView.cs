using System.Collections.ObjectModel;
using Terminal.Gui.App;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;
using Kuroe.Console.Navigation;
using Kuroe.Console.PortContract;
using Kuroe.Console.Presentation;
using Kuroe.Console.ViewModel;

namespace Kuroe.Console.ViewComponent;

/// <summary>页面模板：上方页面路径、中间页面正文、底部操作提示，正文的滚动方式由块组成决定。
/// 右侧上下文操作列属于中段，宽度不足时收起为覆盖层。助手页把对话工作区作为正文形态。
/// 没有操作提示时页脚不占行，正文补满剩余高度；通知区显示时正文让出通知行数。</summary>
internal sealed class PageTemplateView : View
{
    /// <summary>页面路径占用的行数。</summary>
    public const int PathRows = 1;

    /// <summary>操作提示占用的行数。</summary>
    public const int HintRows = 1;

    private readonly PagePathView _path;
    private readonly PageRegionHost _body;
    private readonly AssistantWorkspaceView _chat;
    private readonly FrameView _operationsFrame;
    private readonly ListView _operations;
    private readonly PageHintBarView _hint;
    private IReadOnlyList<PageMenuItem> _menu = [];
    private bool _operationsExpanded;
    private bool _operationsApplicable;
    private string? _selectedOperation;
    private int _noticeRows;

    public PageTemplateView(IApplication? application = null)
    {
        CanFocus = true;
        TabStop = TabBehavior.NoStop;

        _path = new PagePathView
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill(),
            Height = PathRows,
        };
        _body = new PageRegionHost
        {
            X = 0,
            Y = PathRows,
            Width = Dim.Fill(),
            Height = Dim.Fill(),
        };
        _body.ActionInvoked += action => ActionInvoked?.Invoke(action);
        _body.FormSubmitted += () => FormSubmitted?.Invoke();
        _chat = new AssistantWorkspaceView(application)
        {
            X = 0,
            Y = PathRows,
            Width = Dim.Fill(),
            Height = Dim.Fill(),
            Visible = false,
        };
        _chat.ActionInvoked += action => ActionInvoked?.Invoke(action);
        _chat.CommandInvoked += item => ChatCommandInvoked?.Invoke(item);
        _chat.Submitted += text => ChatSubmitted?.Invoke(text);
        _operations = new ListView
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill(),
            Height = Dim.Fill(),
        };
        _operations.ViewportSettings |= ViewportSettingsFlags.HasVerticalScrollBar;
        _operations.Accepted += (_, _) => ActivateOperation();
        _operationsFrame = new FrameView
        {
            Title = PageLabels.OperationSection,
            X = 0,
            Y = PathRows,
            Width = OperationsLayout.PreferredWidth,
            Height = Dim.Fill(),
            Visible = false,
            TabStop = TabBehavior.NoStop,
        };
        _operationsFrame.Add(_operations);
        _hint = new PageHintBarView
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill(),
            Height = 0,
            Visible = false,
        };

        Add(_path, _body, _chat, _operationsFrame, _hint);
    }

    /// <summary>页面块携带的动作被请求，界面据此交给页面控制器。</summary>
    public event Action<PageRowAction>? ActionInvoked;

    /// <summary>页面表单请求提交，界面据此读取表单值并交给页面控制器。</summary>
    public event Action? FormSubmitted;

    /// <summary>上下文操作被请求，界面据此交给页面控制器。</summary>
    public event Action<PageMenuItem>? OperationInvoked;

    /// <summary>助手页左栏操作被请求，界面据此交给页面控制器。</summary>
    public event Action<PageMenuItem>? ChatCommandInvoked;

    /// <summary>助手输入栏提交了一条消息，界面据此交给页面控制器。</summary>
    public event Action<string>? ChatSubmitted;

    /// <summary>是否存在可显示的底部操作提示。</summary>
    public bool HasHints => _hint.HasHints;

    /// <summary>页脚当前占用的行数，没有提示时为零。</summary>
    internal int FooterRows => _hint.Visible ? HintRows : 0;

    /// <summary>页面正文区域，供布局用例断言。</summary>
    internal PageRegionHost Body => _body;

    /// <summary>当前页的表单，正文里没有表单时为空。</summary>
    public PageForm? Form => _body.Form;

    /// <summary>当前页表单的可编辑字段取值，没有表单时为空。</summary>
    public IReadOnlyList<string>? FormValues => _body.FormValues;

    /// <summary>换一条页面路径并重绘。</summary>
    /// <param name="path">页面路径。</param>
    public void ShowPath(PagePath path) => _path.Show(path.Title);

    /// <summary>把块页面或表单页面的正文交给正文区；进入新页时回到内容开头。</summary>
    /// <param name="page">块页面或表单页面。</param>
    /// <param name="resetScroll">是否回到内容开头。</param>
    public void ShowPage(PageContent page, bool resetScroll)
    {
        (IReadOnlyList<PageSegment> segments, PageForm? form) = page switch
        {
            PageContent.BlockPage block => (block.Segments, (PageForm?)null),
            PageContent.FormPage withForm => (withForm.Segments, withForm.Value),
            _ => ([], null),
        };

        _operationsApplicable = true;
        _chat.Visible = false;
        _body.Visible = true;
        _body.Show(segments, form, resetScroll);
        ApplyRegionLayout();
        SetNeedsLayout();
        SetNeedsDraw();
    }

    /// <summary>把对话工作区绑定到长期持有的会话 ViewModel，上下文操作列让位。</summary>
    /// <param name="viewModel">会话页 ViewModel。</param>
    public void AttachWorkspace(ConversationViewModel viewModel) => _chat.Attach(viewModel);

    /// <summary>把对话工作区交给正文，上下文操作列让位。</summary>
    /// <param name="chat">对话工作区。</param>
    /// <param name="menu">左栏底部的页面操作。</param>
    public void ShowWorkspace(PageChat chat, IReadOnlyList<PageMenuItem> menu)
    {
        _operationsApplicable = false;
        _operationsExpanded = false;
        if (!_chat.Visible)
        {
            _body.Visible = false;
            _body.Show([], null, resetScroll: true);
            _chat.Visible = true;
        }

        _chat.Show(chat, menu);
        ApplyRegionLayout();
        SetNeedsLayout();
        SetNeedsDraw();
    }

    /// <summary>换一列上下文操作，按原文案复原选中项。</summary>
    /// <param name="menu">页面操作。</param>
    public void ShowOperations(IReadOnlyList<PageMenuItem> menu)
    {
        _menu = menu;
        IReadOnlyList<string> labels = [.. menu.Select(item => item.Label)];
        int restored = PageSelection.Restore(labels, _selectedOperation);
        _selectedOperation = restored >= 0 ? labels[restored] : null;
        _operations.SetSource(new ObservableCollection<string>(labels));
        if (restored >= 0)
        {
            _operations.SelectedItem = restored;
        }

        ApplyRegionLayout();
        SetNeedsLayout();
        SetNeedsDraw();
    }

    /// <summary>换一行底部操作提示，提示为空时页脚收起且不占行。</summary>
    /// <param name="hints">操作提示。</param>
    public void ShowHints(IReadOnlyList<PageHint> hints)
    {
        _hint.Show(hints);
        _hint.Visible = hints.Count > 0;
        ApplyRegionLayout();
        SetNeedsLayout();
        SetNeedsDraw();
    }

    /// <summary>页面正文为通知区让出的行数，通知隐藏时为零。</summary>
    /// <param name="rows">通知区占用的行数。</param>
    public void ShowNoticeRows(int rows)
    {
        _noticeRows = Math.Max(0, rows);
        ApplyRegionLayout();
        SetNeedsLayout();
        SetNeedsDraw();
    }

    /// <summary>会话 ViewModel 内容变化后重绘助手工作区。</summary>
    public void RefreshWorkspace()
    {
        if (_chat.Visible)
        {
            SetNeedsDraw();
        }
    }

    /// <summary>结束助手页的流式消息，工作区隐藏时也收口流式状态。</summary>
    public void EndAssistantStream()
    {
        _chat.EndStream();
        if (_chat.Visible)
        {
            SetNeedsDraw();
        }
    }

    /// <summary>清空助手输入栏。</summary>
    public void ClearAssistantComposer()
    {
        if (_chat.Visible)
        {
            _chat.ClearComposer();
        }
    }

    /// <summary>把焦点交给正文；正文没有内容时退到上下文操作。</summary>
    public void FocusPrimary()
    {
        if (_chat.Visible)
        {
            _chat.FocusPrimary();

            return;
        }

        if (_body.HasFocusable)
        {
            _body.FocusRegion();

            return;
        }

        if (_operationsFrame.Visible)
        {
            _operations.SetFocus();
        }
    }

    /// <summary>上下文操作列在展开与收起之间切换，宽度不足时以覆盖层出现在正文之上。</summary>
    public void ToggleOperations()
    {
        _operationsExpanded = !_operationsExpanded;
        ApplyRegionLayout();
        SetNeedsLayout();
        SetNeedsDraw();
    }

    /// <inheritdoc/>
    protected override void OnSubViewLayout(LayoutEventArgs args)
    {
        base.OnSubViewLayout(args);
        ApplyRegionLayout();
    }

    /// <summary>按实际可用宽度与页脚行数定出正文、操作列与提示的落位。</summary>
    private void ApplyRegionLayout()
    {
        int footerRows = _hint.Visible ? HintRows : 0;
        Dim bodyHeight = Dim.Fill(_noticeRows + footerRows);
        _body.Y = PathRows;
        _body.Height = bodyHeight;
        _chat.Y = PathRows;
        _chat.Height = bodyHeight;
        _hint.Y = Pos.AnchorEnd(footerRows);
        _hint.Height = footerRows;

        OperationsColumn column = OperationsLayout.Of(Math.Max(0, Viewport.Width));
        bool docked = _operationsApplicable && !column.Collapsed;
        bool overlay = _operationsApplicable && column.Collapsed && _operationsExpanded;
        int operationsWidth = docked ? column.Width : OperationsLayout.PreferredWidth;
        _operationsFrame.Visible = _operationsApplicable && (docked || overlay);
        _operationsFrame.Width = operationsWidth;
        _operationsFrame.X = Pos.AnchorEnd(operationsWidth);
        _operationsFrame.Y = PathRows;
        _operationsFrame.Height = bodyHeight;
        Dim regionWidth = Dim.Fill(docked ? operationsWidth : 0);
        _body.Width = regionWidth;
        _chat.Width = regionWidth;
    }

    /// <summary>选中操作后按原文案复原，收起覆盖层并交给页面控制器。</summary>
    private void ActivateOperation()
    {
        if (_operations.SelectedItem is not { } index || index < 0 || index >= _menu.Count)
        {
            return;
        }

        _selectedOperation = _menu[index].Label;
        CollapseOperations();
        OperationInvoked?.Invoke(_menu[index]);
    }

    private void CollapseOperations()
    {
        if (!_operationsExpanded)
        {
            return;
        }

        _operationsExpanded = false;
        ApplyRegionLayout();
        SetNeedsLayout();
        SetNeedsDraw();
    }
}