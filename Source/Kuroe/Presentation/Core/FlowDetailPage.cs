using ErrorOr;
using Kuroe.Transport.Client.Contract;
using Kuroe.Application.Model;
using Kuroe.Presentation.Contract;

namespace Kuroe.Presentation;

/// <summary>流程详情页的构建器：只负责这一页的段落、页名与命令上下文。字段与开始端口进字段段，
/// 容器与执行节点进节点树段，流程的事实属性得到表现段并接在其后，只读呈现；流程名与实现对不上时给未接入提示。</summary>
/// <param name="flows">流程模板目录的只读入口。</param>
public sealed class FlowDetailPage(IClientFlows flows)
{
    /// <summary>按流程名与实现标识取一页流程详情。</summary>
    /// <param name="name">流程名。</param>
    /// <param name="implementation">实现标识，没有时为空串。</param>
    /// <param name="cancellationToken">取消标记。</param>
    public async Task<PageDocument> ReadAsync(
        string name,
        string implementation,
        CancellationToken cancellationToken = default)
    {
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

        List<PageSegment> segments =
        [
            new PageSegment.Fields(FlowLines.DetailFields(template)) { Title = "流程" },
            new PageSegment.Tree(FlowLines.Tree(template)),
            .. PageSegments.Of(FlowSections.Of(template)),
        ];

        return new PageDocument(new PageContent.BlockPage(segments))
        {
            Name = FlowLines.Label(template),
        };
    }
}
