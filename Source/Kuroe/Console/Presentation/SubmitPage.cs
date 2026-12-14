using ErrorOr;
using Kuroe.Console.Navigation;
using Kuroe.Console.PortContract;
using Kuroe.Kernel.Presentation.Contract;

namespace Kuroe.Console.Presentation;

/// <summary>提交任务的页面构建：流程选择页与开始输入页。只负责这一层级的段、命令、下级页与表单。</summary>
/// <param name="flows">流程模板目录的只读入口。</param>
/// <param name="library">流程库的维护入口，进入选择页时重新读取文件。</param>
internal sealed class SubmitPage(IFlowTemplates flows, IFlowLibraryPort library)
{
    /// <summary>按页面路径取提交层级的一页。</summary>
    /// <param name="keys">页面路径的层级键。</param>
    public PageDocument Read(IReadOnlyList<string> keys) =>
        keys.Count switch
        {
            3 => FlowSelection(),
            4 => Form(keys[3]),
            _ => PageFallbacks.Missing(),
        };

    /// <summary>提交任务的流程选择页：重新读取流程库，流程进表格，行打开该流程的开始输入页；流程库为空时只给导入指引。</summary>
    private PageDocument FlowSelection()
    {
        ErrorOr<Success> reloaded = library.Reload();
        List<PageSegment> segments = [];
        if (reloaded.IsError)
        {
            segments.Add(new PageSegment.Text(
                [.. reloaded.ErrorsOrEmptyList.Select(error => PageLine.Error(error.Description))]));
        }

        IReadOnlyList<FlowTemplateView> templates = flows.All();
        if (templates.Count == 0)
        {
            segments.Add(new PageSegment.Text([PageLine.Hint(SubmitGuides.NoFlow)]));

            return new PageDocument(new PageViewModel.BlockPage(segments)) { Name = PageNames.SubmitTask };
        }

        List<PageDescriptor> children =
        [
            .. templates.Select(template => new PageDescriptor(
                PageKeys.Flow(template.Name, template.Implementation.Value),
                CommandLabels.StartInputTitle,
                [])),
        ];
        PageTableRow[] rows =
        [
            .. templates.Select((template, index) => new PageTableRow(
                SubmitLines.Cells(template),
                PageRowAction.Open(children[index]))),
        ];

        segments.Add(new PageSegment.Table(new PageTable(SubmitLines.Columns, rows)));

        return new PageDocument(new PageViewModel.BlockPage(segments))
        {
            Children = children,
            Name = PageNames.SubmitTask,
        };
    }

    /// <summary>开始输入页：按路径末级的流程标识给出表单，内容端口可填，固定值、宿主绑定与自动放行为只读项。</summary>
    private PageDocument Form(string key)
    {
        if (!PageKeys.TryFlow(key, out string name, out string implementation))
        {
            return PageFallbacks.Missing();
        }

        FlowTemplateView? template = flows.All().FirstOrDefault(candidate =>
            string.Equals(candidate.Name, name, StringComparison.Ordinal)
            && string.Equals(candidate.Implementation.Value, implementation, StringComparison.Ordinal));
        if (template is null)
        {
            return PageFallbacks.Missing();
        }

        PageForm form = new(
            FormKey(key, template),
            template.Label,
            StartPorts.Items(template),
            PageCommand.SubmitDraft,
            SubmitLines.Hint);

        return new PageDocument(new PageViewModel.FormPage([], form))
        {
            Commands = [PageCommand.SubmitDraft],
            Name = CommandLabels.StartInputTitle,
        };
    }

    /// <summary>开始输入表单的稳定标识：流程标识与开始端口的名称、默认值、固定值、来源与宿主绑定。
    /// 同一流程的刷新沿用输入，端口或取值变化时重建。</summary>
    /// <param name="key">流程标识。</param>
    /// <param name="template">流程模板。</param>
    private static string FormKey(string key, FlowTemplateView template) =>
        $"{key}|{template.Label}|{string.Join('|', template.StartPorts.Select(port =>
            $"{port.Name}:{port.Default}:{port.Value}:{port.InputKind}:{port.HostInput}"))}";
}