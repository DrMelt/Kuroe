using ErrorOr;
using Kuroe.Console.PortContract;
using Kuroe.Kernel.Presentation.Contract;

namespace Kuroe.Console.Presentation;

/// <summary>页面形态的注册表：按形态登记页面构造，按流程给出的形态取构造得到页面 ViewModel。
/// 内置块形态与对话形态各登记一种构造，同一形态重复登记或取不到构造都返回错误并落到错误页，不退化为块页面；
/// 启动期按流程模板用到的形态一次校验，缺形态即拒绝启动。形态只表达组织方式，不表达布局与命令。</summary>
internal sealed class PageShapeRegistry
{
    private readonly Dictionary<FlowPageShape, IPageShapeConstructor> _byShape = [];

    /// <summary>登记了内置块形态与对话形态各一种页面构造的注册表。</summary>
    public static ErrorOr<PageShapeRegistry> WithBuiltInShapes()
    {
        PageShapeRegistry registry = new();
        IPageShapeConstructor[] builtIn = [new BlockPageShape(), new ChatPageShape()];

        foreach (IPageShapeConstructor constructor in builtIn)
        {
            ErrorOr<Success> registered = registry.Register(constructor);
            if (registered.IsError)
            {
                return registered.ErrorsOrEmptyList;
            }
        }

        return registry;
    }

    /// <summary>登记一种页面构造。形态已登记时拒绝并返回错误，不覆盖先登记的一位。</summary>
    /// <param name="constructor">页面构造。</param>
    public ErrorOr<Success> Register(IPageShapeConstructor constructor)
    {
        if (_byShape.ContainsKey(constructor.Shape))
        {
            return Error.Validation(
                TuiErrorCodes.PageShape,
                $"页面形态 {constructor.Shape} 已登记页面构造。");
        }

        _byShape[constructor.Shape] = constructor;

        return Result.Success;
    }

    /// <summary>按页面形态取构造并给出页面 ViewModel。形态没有登记时返回错误，不退化到块页面。</summary>
    /// <param name="shape">流程给出的页面形态。</param>
    /// <param name="segments">已备好的内容段。</param>
    /// <param name="chat">对话工作区，没有工作区时为空。</param>
    public ErrorOr<PageViewModel> Of(
        FlowPageShape shape,
        IReadOnlyList<PageSegment> segments,
        PageChat? chat = null) =>
        _byShape.TryGetValue(shape, out IPageShapeConstructor? constructor)
            ? constructor.Construct(segments, chat)
            : Error.Validation(TuiErrorCodes.PageShape, $"页面形态 {shape} 没有页面构造。");

    /// <summary>启动期校验：每一个需要的页面形态都有构造，缺少时一次给出全部缺失形态。</summary>
    /// <param name="required">流程模板用到的页面形态。</param>
    public ErrorOr<Success> Verify(IEnumerable<FlowPageShape> required)
    {
        FlowPageShape[] missing =
        [
            .. required
                .Distinct()
                .Where(shape => !_byShape.ContainsKey(shape)),
        ];

        return missing.Length == 0
            ? Result.Success
            : Error.Validation(
                TuiErrorCodes.PageShape,
                $"页面形态 {string.Join('、', missing.Select(shape => shape.Value))} 没有页面构造。");
    }
}

/// <summary>一种页面形态的页面构造：按已备好的内容段与对话工作区给出页面 ViewModel。</summary>
internal interface IPageShapeConstructor
{
    /// <summary>本构造承担的页面形态。</summary>
    FlowPageShape Shape { get; }

    /// <summary>按内容段与对话工作区组织页面。缺少该形态所需的内容时返回错误。</summary>
    /// <param name="segments">已备好的内容段。</param>
    /// <param name="chat">对话工作区，没有工作区时为空。</param>
    ErrorOr<PageViewModel> Construct(IReadOnlyList<PageSegment> segments, PageChat? chat);
}

/// <summary>块形态的构造：把已备好的段按段序组织成块页面，不使用对话工作区。</summary>
internal sealed class BlockPageShape : IPageShapeConstructor
{
    /// <inheritdoc/>
    public FlowPageShape Shape => FlowPageShapes.Block;

    /// <inheritdoc/>
    public ErrorOr<PageViewModel> Construct(IReadOnlyList<PageSegment> segments, PageChat? chat) =>
        new PageViewModel.BlockPage(segments);
}

/// <summary>对话形态的构造：把对话工作区组织成对话页面。缺少工作区时返回错误，不退化为块页面。</summary>
internal sealed class ChatPageShape : IPageShapeConstructor
{
    /// <inheritdoc/>
    public FlowPageShape Shape => FlowPageShapes.Chat;

    /// <inheritdoc/>
    public ErrorOr<PageViewModel> Construct(IReadOnlyList<PageSegment> segments, PageChat? chat) =>
        chat is null
            ? Error.Validation(TuiErrorCodes.PageShape, "对话页面形态缺少对话工作区。")
            : new PageViewModel.ChatPage(chat);
}