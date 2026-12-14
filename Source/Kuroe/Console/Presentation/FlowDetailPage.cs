using ErrorOr;
using Kuroe.Console.PortContract;
using Kuroe.Kernel.Presentation.Contract;

namespace Kuroe.Console.Presentation;

/// <summary>流程详情页的构建器：只负责这一页的段落、页名与命令上下文。字段与开始端口进字段段，
/// 容器与执行节点进节点树段，流程给出的表现段接在其后，只读呈现；流程名与实现对不上时给未接入提示。
/// 流程详情是结构页，固定块页面形态；对话页面形态只用于运行中的对话工作区。</summary>
/// <param name="flows">流程模板目录的只读入口。</param>
/// <param name="shapes">页面形态注册表。</param>
internal sealed class FlowDetailPage(IFlowTemplates flows, PageShapeRegistry shapes)
{
    /// <summary>按流程名与实现标识取一页流程详情。</summary>
    /// <param name="name">流程名。</param>
    /// <param name="implementation">实现标识，没有时为空串。</param>
    public PageDocument Read(string name, string implementation)
    {
        FlowTemplateView? template = flows.All().FirstOrDefault(candidate =>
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
            .. PageSegments.Of(template.Sections),
        ];

        ErrorOr<PageViewModel> view = shapes.Of(FlowPageShapes.Block, segments);

        return view.IsError
            ? PageFallbacks.Failure(view.ErrorsOrEmptyList)
            : new PageDocument(view.Value)
            {
                Name = template.Label,
            };
    }
}