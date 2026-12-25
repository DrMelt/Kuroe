using ErrorOr;
using Kuroe.Transport.Client.Contract;
using Kuroe.Application.Model;
using Kuroe.Presentation.Contract;

namespace Kuroe.Presentation;

/// <summary>提交任务的页面构建：流程选择页与开始输入页。只负责这一层级的段、命令、下级页与表单。</summary>
/// <param name="flows">流程模板与流程库端口。</param>
public sealed class SubmitPage(IClientFlows flows)
{
    /// <summary>按页面路径取提交层级的一页。</summary>
    /// <param name="keys">页面路径的层级键。</param>
    /// <param name="cancellationToken">取消标记。</param>
    public async Task<PageDocument> ReadAsync(
        IReadOnlyList<string> keys,
        CancellationToken cancellationToken = default) =>
        keys.Count switch
        {
            3 => await FlowSelectionAsync(cancellationToken).ConfigureAwait(false),
            4 => await FormAsync(keys[3], cancellationToken).ConfigureAwait(false),
            _ => PageFallbacks.Missing(),
        };

    private async Task<PageDocument> FlowSelectionAsync(CancellationToken cancellationToken)
    {
        ErrorOr<Success> reloaded = await flows.ReloadAsync(cancellationToken).ConfigureAwait(false);
        List<PageSegment> segments = [];
        if (reloaded.IsError)
        {
            segments.Add(new PageSegment.Text(
                [.. reloaded.ErrorsOrEmptyList.Select(error => PageLine.Error(error.Description))]));
        }

        ErrorOr<IReadOnlyList<FlowTemplateView>> read = await flows.AllAsync(cancellationToken).ConfigureAwait(false);
        if (read.IsError)
        {
            segments.Add(new PageSegment.Text(
                [.. read.ErrorsOrEmptyList.Select(error => PageLine.Error(error.Description))]));

            return new PageDocument(new PageContent.BlockPage(segments)) { Name = PageNames.SubmitTask };
        }

        IReadOnlyList<FlowTemplateView> templates = read.Value;
        if (templates.Count == 0)
        {
            segments.Add(new PageSegment.Text([PageLine.Hint(SubmitGuides.NoFlow)]));

            return new PageDocument(new PageContent.BlockPage(segments)) { Name = PageNames.SubmitTask };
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

        return new PageDocument(new PageContent.BlockPage(segments))
        {
            Children = children,
            Name = PageNames.SubmitTask,
        };
    }

    private async Task<PageDocument> FormAsync(string key, CancellationToken cancellationToken)
    {
        if (!PageKeys.TryFlow(key, out string name, out string implementation))
        {
            return PageFallbacks.Missing();
        }

        ErrorOr<IReadOnlyList<FlowTemplateView>> read = await flows.AllAsync(cancellationToken).ConfigureAwait(false);
        if (read.IsError)
        {
            return PageFallbacks.Failure(read.ErrorsOrEmptyList);
        }

        FlowTemplateView? template = read.Value.FirstOrDefault(candidate =>
            string.Equals(candidate.Name, name, StringComparison.Ordinal)
            && string.Equals(candidate.Implementation.Value, implementation, StringComparison.Ordinal));
        if (template is null)
        {
            return PageFallbacks.Missing();
        }

        PageForm form = new(
            FormKey(key, template),
            FlowLines.Label(template),
            StartPorts.Items(template),
            PageCommand.SubmitDraft,
            SubmitLines.Hint);

        return new PageDocument(new PageContent.FormPage([], form))
        {
            Commands = [PageCommand.SubmitDraft],
            Name = CommandLabels.StartInputTitle,
        };
    }

    private static string FormKey(string key, FlowTemplateView template) =>
        $"{key}|{FlowLines.Label(template)}|{string.Join('|', template.StartPorts.Select(port =>
            $"{port.Name}:{port.Default}:{port.Value}:{port.InputKind}:{port.HostInput}"))}";
}
